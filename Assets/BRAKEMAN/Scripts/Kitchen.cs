// ============================================================================
// BRAKEMAN: Son Sefer · Kitchen.cs
// Mekanik: Yemekli vagon: yolcular sipariş verir, Aşçı mini oyunlarla pişirir, herkes servis eder →
//          takıma para.
// Neden:   5. rol (Aşçı) ve trenin içinde bir ekonomi döngüsü için.
// ============================================================================

using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

public enum Dish : byte { Yok, Cay, Sandvic, Menemen, Kofte }
public enum Ingredient : byte { Cay, Ekmek, Peynir, Yumurta, Sebze, Et }
public enum DishQuality : byte { Yanik, Iyi, Mukemmel }

/// <summary>Bir yolcunun siparişi (yolcu = vagon*100 + sıra).</summary>
public struct FoodOrder : INetworkSerializable, IEquatable<FoodOrder>
{
    public int passenger;
    public byte dish;
    public float deadline;   // sunucu zamanı
    public float total;      // toplam bekleme süresi

    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
    {
        s.SerializeValue(ref passenger); s.SerializeValue(ref dish);
        s.SerializeValue(ref deadline); s.SerializeValue(ref total);
    }

    public bool Equals(FoodOrder o) => passenger == o.passenger && dish == o.dish && deadline == o.deadline && total == o.total;
}

/// <summary>
/// Yemekli vagon: yolcular sipariş verir, Aşçı mini oyunlarla pişirir, tabaklar servis tezgahına çıkar,
/// herkes tabağı alıp yolcuya götürebilir → takıma para. Erzak (malzeme) tüccardan alınır.
///  Çay: semaver (Çay×1) · Sandviç: tahta (Ekmek+Peynir) · Menemen: ocak E (Yumurta×2+Sebze) · Köfte: ocak Q (Et+Ekmek)
/// TrainNet prefabında durur (sunucu yönetir). Görüntü (tezgahtaki tabaklar, yolcunun başında dönen
/// sipariş, elde taşınan tabak) her bilgisayarda yerel.
/// </summary>
[GenerateSerializationForType(typeof(FoodOrder))]
public class Kitchen : NetworkBehaviour
{
    public static Kitchen Instance { get; private set; }

    [Header("Yemek modelleri (Blender: kitchen.py)")]
    public GameObject cayModel, sandvicModel, menemenModel, kofteModel;

    [Header("Siparişler")]
    public Vector2 orderEvery = new Vector2(18f, 30f);
    public float patience = 110f;
    public int maxOrders = 4;
    [Tooltip("Aşçı bot ise bu kadar saniyede bir yemek çıkarır.")]
    public float botCookSeconds = 16f;

    public const int PassSlots = 6;
    static readonly int[] startStock = { 6, 4, 3, 4, 3, 2 };

    public NetworkList<int> Pantry = new NetworkList<int>();
    public NetworkList<byte> Pass = new NetworkList<byte>();
    public NetworkList<FoodOrder> Orders = new NetworkList<FoodOrder>();
    public readonly NetworkVariable<int> Served = new NetworkVariable<int>();

    float nextOrderAt = -1f, botCookAt;

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer)
        {
            Pantry.Clear();
            foreach (var s in startStock) Pantry.Add(s);
            Pass.Clear();
            for (int i = 0; i < PassSlots; i++) Pass.Add(0);
            Orders.Clear();
            Served.Value = 0;
        }
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
        ClearVisuals();
    }

    // ================= Tarifler =================

    public static string DishName(Dish d)
    {
        switch (d)
        {
            case Dish.Cay: return "Çay";
            case Dish.Sandvic: return "Sandviç";
            case Dish.Menemen: return "Menemen";
            case Dish.Kofte: return "Köfte";
            default: return "-";
        }
    }

    public static string IngName(Ingredient i)
    {
        switch (i)
        {
            case Ingredient.Cay: return "Çay";
            case Ingredient.Ekmek: return "Ekmek";
            case Ingredient.Peynir: return "Peynir";
            case Ingredient.Yumurta: return "Yumurta";
            case Ingredient.Sebze: return "Sebze";
            default: return "Et";
        }
    }

    public static string QualityName(DishQuality q) => q == DishQuality.Mukemmel ? "Mükemmel" : q == DishQuality.Iyi ? "İyi" : "Yanık";

    public static int Price(Dish d)
    {
        switch (d)
        {
            case Dish.Cay: return 12;
            case Dish.Sandvic: return 20;
            case Dish.Menemen: return 28;
            case Dish.Kofte: return 35;
            default: return 0;
        }
    }

    static readonly (Ingredient i, int n)[] noNeed = new (Ingredient, int)[0];

    public static (Ingredient i, int n)[] Needs(Dish d)
    {
        switch (d)
        {
            case Dish.Cay: return new[] { (Ingredient.Cay, 1) };
            case Dish.Sandvic: return new[] { (Ingredient.Ekmek, 1), (Ingredient.Peynir, 1) };
            case Dish.Menemen: return new[] { (Ingredient.Yumurta, 2), (Ingredient.Sebze, 1) };
            case Dish.Kofte: return new[] { (Ingredient.Et, 1), (Ingredient.Ekmek, 1) };
            default: return noNeed;
        }
    }

    public int Stock(Ingredient i) => (int)i < Pantry.Count ? Pantry[(int)i] : 0;

    public bool CanCook(Dish d)
    {
        foreach (var (i, n) in Needs(d)) if (Stock(i) < n) return false;
        return true;
    }

    public string MissingText(Dish d)
    {
        string s = "";
        foreach (var (i, n) in Needs(d)) if (Stock(i) < n) s += (s == "" ? "" : ", ") + IngName(i);
        return s;
    }

    public static byte Pack(Dish d, DishQuality q) => (byte)((int)d | ((int)q << 4));
    public static Dish DishOf(byte b) => (Dish)(b & 15);
    public static DishQuality QualityOf(byte b) => (DishQuality)((b >> 4) & 3);

    /// <summary>Sunucu: erzak ekle (tüccar).</summary>
    public void AddStock(Ingredient i, int n)
    {
        if (!IsServer || (int)i >= Pantry.Count) return;
        Pantry[(int)i] += n;
    }

    float Now => NetworkManager != null ? NetworkManager.ServerTime.TimeAsFloat : Time.time;

    // ================= Sunucu =================

    void Update()
    {
        UpdateLocal();
        if (!IsServer || !IsSpawned || !RoleManager.IsPlaying || DiningCar.Instance == null) return;
        float now = Now;

        // süresi dolan / yolcusu kalmayan siparişler
        for (int i = Orders.Count - 1; i >= 0; i--)
        {
            var o = Orders[i];
            var p = SecretMission.VipObject(o.passenger);
            if (p == null || !p.activeInHierarchy) { Orders.RemoveAt(i); continue; }
            if (now > o.deadline)
            {
                Orders.RemoveAt(i);
                CookNotice($"{o.passenger / 100 + 1}. vagondaki yolcu {DishName((Dish)o.dish)} beklerken vazgeçti.");
            }
        }

        // yeni sipariş
        if (nextOrderAt < 0f) nextOrderAt = Time.time + 12f;
        int cap = Mathf.Min(maxOrders, 1 + AliveWagons() / 2 + 1);
        if (Time.time >= nextOrderAt)
        {
            nextOrderAt = Time.time + UnityEngine.Random.Range(orderEvery.x, orderEvery.y);
            if (Orders.Count < cap) NewOrder();
        }

        // Aşçı bot: kendi kendine pişirir (tezgaha "İyi" tabak çıkar)
        var rm = RoleManager.Instance;
        if (rm != null && rm.OwnerOf(PlayerRole.Asci) == RoleManager.BotOwner && Time.time >= botCookAt)
        {
            botCookAt = Time.time + botCookSeconds;
            var need = NeededDish();
            if (need != Dish.Yok && CanCook(need)) PlaceOnPass(need, DishQuality.Iyi);
        }
    }

    static int AliveWagons() => TrainDamage.Instance != null ? TrainDamage.Instance.AliveCount() : 0;

    void NewOrder()
    {
        var tb = TrainBody.Instance;
        var td = TrainDamage.Instance;
        if (tb == null || tb.wagons == null) return;
        var sm = SecretMission.Instance;
        int vip = sm != null && sm.Kind.Value == MissionKind.Koruyucu ? sm.VipId.Value : -1;
        var options = new List<int>();
        foreach (var w in tb.wagons)
        {
            if (w == null || (td != null && !td.IsAlive(w.index))) continue;
            var ps = w.Passengers;
            for (int i = 0; i < ps.Count; i++)
            {
                int id = w.index * 100 + i;
                if (ps[i] == null || !ps[i].activeInHierarchy || id == vip || HasOrder(id)) continue;
                options.Add(id);
            }
        }
        if (options.Count == 0) return;
        // yolculuk ilerledikçe pahalı yemekler daha sık
        float prog = Mathf.Clamp01(TrainController.CurrentDistance / 2800f);
        float r = UnityEngine.Random.value;
        Dish d = r < 0.32f - prog * 0.12f ? Dish.Cay : r < 0.58f ? Dish.Sandvic : r < 0.82f ? Dish.Menemen : Dish.Kofte;
        float wait = patience + (d == Dish.Cay ? -15f : d == Dish.Kofte ? 15f : 0f);
        Orders.Add(new FoodOrder { passenger = options[UnityEngine.Random.Range(0, options.Count)], dish = (byte)d, deadline = Now + wait, total = wait });
    }

    bool HasOrder(int passenger)
    {
        foreach (var o in Orders) if (o.passenger == passenger) return true;
        return false;
    }

    /// <summary>Sipariş edilip tezgahta / elde karşılığı olmayan ilk yemek.</summary>
    Dish NeededDish()
    {
        var count = new int[5];
        foreach (var o in Orders) count[o.dish]++;
        foreach (var b in Pass) if (b != 0) count[(int)DishOf(b)]--;
        foreach (var pc in PlayerController.All) if (pc != null && pc.CarryDish.Value != 0) count[(int)DishOf(pc.CarryDish.Value)]--;
        foreach (var bot in BotController.All) if (bot != null && bot.CarryDish.Value != 0) count[(int)DishOf(bot.CarryDish.Value)]--;
        foreach (var o in Orders) if (count[o.dish] > 0) return (Dish)o.dish;
        return Dish.Yok;
    }

    bool PlaceOnPass(Dish d, DishQuality q)
    {
        for (int i = 0; i < Pass.Count; i++)
        {
            if (Pass[i] != 0) continue;
            foreach (var (ing, n) in Needs(d)) Pantry[(int)ing] -= n;
            Pass[i] = Pack(d, q);
            RunStats.Add(PlayerRole.Asci, RunStats.Stat.Cook);
            return true;
        }
        return false;
    }

    void CookNotice(string msg)
    {
        var rm = RoleManager.Instance;
        if (rm == null) return;
        ulong cook = rm.OwnerOf(PlayerRole.Asci);
        if (cook == RoleManager.Empty || cook == RoleManager.BotOwner) return;
        NoticeRpc(msg, RpcTarget.Single(cook, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams)]
    void NoticeRpc(string msg, RpcParams p) => PlayerController.Local?.ShowNotice(msg, 3.5f);

    void Tell(ulong client, string msg) => NoticeRpc(msg, RpcTarget.Single(client, RpcTargetUse.Temp));

    // ---------------- istekler ----------------

    [Rpc(SendTo.Server)]
    public void CookRpc(Dish d, DishQuality q, RpcParams p = default)
    {
        ulong id = p.Receive.SenderClientId;
        if (!RoleManager.CanAct(id, PlayerRole.Asci) || d == Dish.Yok) return;
        if (!CanCook(d)) { Tell(id, $"Erzak yetmiyor: {MissingText(d)} — tüccardan al"); return; }
        if (!PlaceOnPass(d, q)) { Tell(id, "Servis tezgahı dolu — önce tabakları götürün"); return; }
        Tell(id, $"{DishName(d)} hazır ({QualityName(q)}) — tezgahta");
    }

    [Rpc(SendTo.Server)]
    public void TakeRpc(int slot, RpcParams p = default)
    {
        var pc = PlayerController.FindByClient(p.Receive.SenderClientId);
        var dc = DiningCar.Instance;
        if (pc == null || dc == null || slot < 0 || slot >= Pass.Count || Pass[slot] == 0) return;
        if (pc.CarryDish.Value != 0 || pc.CarryingCoal.Value) return;
        if ((pc.transform.position - dc.pass.position).sqrMagnitude > 16f) return;
        pc.CarryDish.Value = Pass[slot];
        Pass[slot] = 0;
    }

    [Rpc(SendTo.Server)]
    public void PutRpc(int slot, RpcParams p = default)
    {
        var pc = PlayerController.FindByClient(p.Receive.SenderClientId);
        var dc = DiningCar.Instance;
        if (pc == null || dc == null || slot < 0 || slot >= Pass.Count || Pass[slot] != 0 || pc.CarryDish.Value == 0) return;
        if ((pc.transform.position - dc.pass.position).sqrMagnitude > 16f) return;
        Pass[slot] = pc.CarryDish.Value;
        pc.CarryDish.Value = 0;
    }

    [Rpc(SendTo.Server)]
    public void ServeRpc(int passenger, RpcParams p = default)
    {
        var pc = PlayerController.FindByClient(p.Receive.SenderClientId);
        if (pc == null || pc.CarryDish.Value == 0) return;
        var po = SecretMission.VipObject(passenger);
        if (po == null || (pc.transform.position - po.transform.position).sqrMagnitude > 16f) return;
        byte carried = pc.CarryDish.Value;
        if (Serve(passenger, carried, LootAssign.PlayerName(pc).Replace(" (sen)", "")))
        {
            pc.CarryDish.Value = 0;
            RunStats.Add(RunStats.RoleOf(pc.OwnerClientId), RunStats.Stat.Serve);
        }
        else Tell(p.Receive.SenderClientId, "Bu yolcu bunu istemiyor");
    }

    /// <summary>Sunucu: tabağı yolcuya ver, parayı kasaya koy.</summary>
    bool Serve(int passenger, byte carried, string who)
    {
        Dish d = DishOf(carried);
        for (int i = 0; i < Orders.Count; i++)
        {
            var o = Orders[i];
            if (o.passenger != passenger || o.dish != (byte)d) continue;
            var q = QualityOf(carried);
            float left = Mathf.Clamp01((o.deadline - Now) / Mathf.Max(1f, o.total));
            float mul = q == DishQuality.Mukemmel ? 1.3f : q == DishQuality.Iyi ? 1f : 0.4f;
            int pay = Mathf.RoundToInt(Price(d) * mul);
            int tip = left > 0.5f && q != DishQuality.Yanik ? Mathf.RoundToInt(Price(d) * 0.25f) : 0;
            Orders.RemoveAt(i);
            Served.Value++;
            var eco = Economy.Instance;
            string tq = q == DishQuality.Yanik ? " (yanık! yarım para)" : q == DishQuality.Mukemmel ? " (mükemmel!)" : "";
            if (eco != null) eco.Earn(pay + tip, $"{who} → {DishName(d)}{tq}{(tip > 0 ? $" +{tip} bahşiş" : "")}");
            return true;
        }
        return false;
    }

    // ---------------- bot (Aşçı botu servis eder) ----------------

    /// <summary>Sunucu: botun alacağı tabak (karşılığı olan bir sipariş varsa), yoksa -1.</summary>
    public int BotPickSlot()
    {
        for (int i = 0; i < Pass.Count; i++)
        {
            if (Pass[i] == 0) continue;
            if (OrderFor(DishOf(Pass[i])) >= 0) return i;
        }
        return -1;
    }

    /// <summary>Sunucu: bu yemeği isteyen (en acil) yolcu, yoksa -1.</summary>
    public int OrderFor(Dish d)
    {
        int best = -1;
        float bestT = float.MaxValue;
        foreach (var o in Orders)
            if (o.dish == (byte)d && o.deadline < bestT) { bestT = o.deadline; best = o.passenger; }
        return best;
    }

    public bool BotTake(BotController bot, int slot)
    {
        if (!IsServer || bot == null || slot < 0 || slot >= Pass.Count || Pass[slot] == 0 || bot.CarryDish.Value != 0) return false;
        bot.CarryDish.Value = Pass[slot];
        Pass[slot] = 0;
        return true;
    }

    public bool BotServe(BotController bot, int passenger)
    {
        if (!IsServer || bot == null || bot.CarryDish.Value == 0) return false;
        if (!Serve(passenger, bot.CarryDish.Value, "Aşçı bot")) return false;
        RunStats.Add(PlayerRole.Asci, RunStats.Stat.Serve);
        bot.CarryDish.Value = 0;
        return true;
    }

    /// <summary>Sunucu: elinde tabak kalan bot, isteyen kalmadıysa tezgaha geri bırakır.</summary>
    public void BotReturn(BotController bot)
    {
        if (!IsServer || bot == null || bot.CarryDish.Value == 0) return;
        for (int i = 0; i < Pass.Count; i++)
            if (Pass[i] == 0) { Pass[i] = bot.CarryDish.Value; bot.CarryDish.Value = 0; return; }
        bot.CarryDish.Value = 0;
    }

    // ================= Yerel görüntü =================

    readonly GameObject[] passViews = new GameObject[PassSlots];
    readonly byte[] passShown = new byte[PassSlots];
    readonly Dictionary<int, GameObject> bubbles = new Dictionary<int, GameObject>();
    readonly Dictionary<int, OrderTarget> targets = new Dictionary<int, OrderTarget>();
    readonly Dictionary<NetworkBehaviour, (byte dish, GameObject view)> carried = new Dictionary<NetworkBehaviour, (byte, GameObject)>();
    PassSlot[] slots;
    readonly HashSet<int> seen = new HashSet<int>();

    public GameObject DishModel(Dish d)
    {
        switch (d)
        {
            case Dish.Cay: return cayModel;
            case Dish.Sandvic: return sandvicModel;
            case Dish.Menemen: return menemenModel;
            case Dish.Kofte: return kofteModel;
            default: return null;
        }
    }

    public GameObject MakeDishView(Dish d, Transform parent, float scale)
    {
        var m = DishModel(d);
        GameObject g;
        if (m != null) g = Instantiate(m, parent, false);
        else
        {
            g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.transform.SetParent(parent, false);
            g.transform.localScale = new Vector3(0.22f, 0.02f, 0.22f);
            g.GetComponent<Renderer>().material.SetColor("_BaseColor", d == Dish.Cay ? new Color(0.6f, 0.15f, 0.05f) : new Color(0.9f, 0.85f, 0.7f));
        }
        g.name = "Dish_" + d;
        if (m != null) g.transform.localScale = Vector3.one * scale;
        foreach (var c in g.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
        return g;
    }

    void UpdateLocal()
    {
        if (!IsSpawned) return;
        var dc = DiningCar.Instance;
        bool playing = RoleManager.IsPlaying;

        // --- servis tezgahı: tabaklar + alma yerleri ---
        if (dc != null && dc.pass != null)
        {
            if (slots == null) slots = PassSlot.Create(dc.pass, PassSlots);
            for (int i = 0; i < PassSlots && i < Pass.Count; i++)
            {
                byte b = playing ? Pass[i] : (byte)0;
                if (b != passShown[i])
                {
                    passShown[i] = b;
                    if (passViews[i] != null) Destroy(passViews[i]);
                    passViews[i] = b != 0 ? MakeDishView(DishOf(b), slots[i].transform, 1f) : null;
                }
            }
        }

        // --- siparişler: yolcunun başında dönen yemek + etkileşim ---
        seen.Clear();
        float now = Now;
        if (playing)
            foreach (var o in Orders)
            {
                var po = SecretMission.VipObject(o.passenger);
                if (po == null || !po.activeInHierarchy) continue;
                seen.Add(o.passenger);
                if (!bubbles.TryGetValue(o.passenger, out var bub) || bub == null)
                {
                    var holder = new GameObject("OrderBubble");
                    bub = holder;
                    MakeDishView((Dish)o.dish, holder.transform, 1.5f);
                    bubbles[o.passenger] = bub;
                }
                if (!targets.TryGetValue(o.passenger, out var tg) || tg == null)
                {
                    tg = po.GetComponent<OrderTarget>();
                    if (tg == null) tg = po.AddComponent<OrderTarget>();
                    targets[o.passenger] = tg;
                }
                tg.Set(o.passenger, (Dish)o.dish, Mathf.Max(0f, o.deadline - now), o.total);
                var head = tg.Head;
                Vector3 bp = (head != null ? head.position : po.transform.position + Vector3.up * 0.9f) + Vector3.up * 0.55f;
                float urgent = Mathf.Clamp01((o.deadline - now) / Mathf.Max(1f, o.total));
                float bob = Mathf.Sin(Time.time * 2.4f + o.passenger) * 0.03f;
                bub.transform.SetPositionAndRotation(bp + Vector3.up * bob, Quaternion.Euler(-15f, Time.time * 70f + o.passenger * 40f, 0f));
                float pulse = urgent < 0.25f ? 1f + Mathf.Abs(Mathf.Sin(Time.time * 7f)) * 0.3f : 1f;
                bub.transform.localScale = Vector3.one * pulse;
            }
        var drop = new List<int>();
        foreach (var kv in bubbles) if (!seen.Contains(kv.Key)) drop.Add(kv.Key);
        foreach (int k in drop)
        {
            if (bubbles[k] != null) Destroy(bubbles[k]);
            bubbles.Remove(k);
            if (targets.TryGetValue(k, out var t) && t != null) t.Clear();
            targets.Remove(k);
        }

        // --- elde taşınan tabaklar ---
        foreach (var pc in PlayerController.All) if (pc != null) UpdateCarry(pc, pc.CarryDish.Value, pc.IsOwner && pc.playerCamera != null ? pc.playerCamera.transform : null);
        foreach (var bot in BotController.All) if (bot != null) UpdateCarry(bot, bot.CarryDish.Value, null);
    }

    void UpdateCarry(NetworkBehaviour who, byte dish, Transform fpCam)
    {
        carried.TryGetValue(who, out var cur);
        if (cur.dish == dish && (dish == 0 || cur.view != null))
        {
            if (cur.view != null && fpCam != null)
                cur.view.transform.localPosition = new Vector3(0.02f, -0.27f + Mathf.Sin(Time.time * 5f) * 0.004f, 0.42f);
            return;
        }
        if (cur.view != null) Destroy(cur.view);
        GameObject v = null;
        if (dish != 0)
        {
            if (fpCam != null)
            {
                v = MakeDishView(DishOf(dish), fpCam, 1f);
                v.transform.localPosition = new Vector3(0.02f, -0.27f, 0.42f);
                v.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            }
            else
            {
                v = MakeDishView(DishOf(dish), who.transform, 1.1f);
                v.transform.localPosition = new Vector3(0f, 1.05f, 0.42f);
                v.AddComponent<CarryAnchor>();
            }
        }
        carried[who] = (dish, v);
    }

    void ClearVisuals()
    {
        foreach (var v in passViews) if (v != null) Destroy(v);
        foreach (var kv in bubbles) if (kv.Value != null) Destroy(kv.Value);
        foreach (var kv in carried) if (kv.Value.view != null) Destroy(kv.Value.view);
        bubbles.Clear();
        carried.Clear();
    }

    // ================= Arayüz =================

    /// <summary>Sipariş satırları (en acil önce).</summary>
    public List<(FoodOrder o, float left)> SortedOrders()
    {
        var list = new List<(FoodOrder, float)>();
        float now = Now;
        foreach (var o in Orders) list.Add((o, o.deadline - now));
        list.Sort((a, b) => a.Item2.CompareTo(b.Item2));
        return list;
    }

    public string PantryLine()
    {
        string s = "";
        for (int i = 0; i < Pantry.Count; i++)
        {
            int n = Pantry[i];
            string c = n == 0 ? UiKit.DangerHex : n <= 1 ? UiKit.AccentHex : "#E9E4DA";
            s += (s == "" ? "" : "  ") + $"{IngName((Ingredient)i)} <color={c}>{n}</color>";
        }
        return s;
    }

    public int ReadyCount()
    {
        int n = 0;
        foreach (var b in Pass) if (b != 0) n++;
        return n;
    }
}
