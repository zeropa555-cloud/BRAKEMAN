// ============================================================================
// BRAKEMAN: Son Sefer · CreatureDirector.cs
// Mekanik: Yaratıkları sisten gönderir; yolculuk ilerledikçe sıklaşır, istasyonda seyrekleşir; en
//          arkadaki vagona saldırırlar.
// Neden:   Zorluğu yolculuğa göre ayarlamak ve Nişancı'ya sürekli iş vermek için.
// ============================================================================

using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Yaratıkları sisten (trenin arkasından) gönderir. Yolculuk ilerledikçe sıklaşır;
/// istasyonda dururken biraz seyrekleşir. Hep en arkadaki vagona saldırırlar (dolarsa bir öndekine).
/// </summary>
public class CreatureDirector : NetworkBehaviour
{
    public static CreatureDirector Instance { get; private set; }

    public GameObject creaturePrefab;

    [Header("Dev yaratık")]
    public float firstGiantDistance = 700f;
    public float giantEvery = 800f;

    public int maxAlive = 5;
    public float startDelay = 25f;
    public float intervalStart = 16f;
    public float intervalEnd = 7f;
    public float finalDistance = 2800f;

    float timer;
    float pauseUntil;
    float nextGiant;
    bool wasSafe;

    public override void OnNetworkSpawn()
    {
        Instance = this;
        timer = startDelay;
        nextGiant = firstGiantDistance;
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Fişek: bir süre yeni yaratık gelmesin.</summary>
    public void Pause(float seconds)
    {
        pauseUntil = Mathf.Max(pauseUntil, Time.time + seconds);
    }

    void Update()
    {
        if (!IsServer || !IsSpawned || !RoleManager.IsPlaying) return;
        if (DevMode.Has(DevMode.NoCreatures)) return;   // sunum modu: yaratık gelmesin

        // Güvenli bölge: yeni yaratık yok, var olanlar sise kaçar
        if (TrainController.AtSafeZone)
        {
            if (!wasSafe)
            {
                wasSafe = true;
                foreach (var c in CreatureController.All) if (c != null && c.IsAlive) c.Flee();
            }
            return;
        }
        wasSafe = false;

        // Dev yaratık: belli mesafelerde bir tane (aynı anda en fazla bir)
        if (TrainController.CurrentDistance >= nextGiant)
        {
            nextGiant += giantEvery;
            bool giantAlive = false;
            foreach (var c in CreatureController.All) if (c != null && c.IsAlive && c.IsGiant.Value) giantAlive = true;
            if (!giantAlive) SpawnGiant();
        }

        // Yağma yerleşimine varınca binalardaki pusu noktalarına zombiler yerleşir
        var loot = LootAssign.CurrentLootStation;
        if (lurkStation != null && TrainController.CurrentDistance < lurkStation.distance - 200f) lurkStation = null;   // yeni sefer
        if (loot != null && loot != lurkStation) { lurkStation = loot; SpawnLurkers(loot); }

        if (Time.time < pauseUntil) return;

        // Yağma noktasında tren saldırıya açık: biri korumazsa vagonlar dağılır
        float rate = LootAssign.CurrentLootStation != null ? 1.15f : TrainController.CurrentSpeed < 0.5f ? 0.6f : 1f;
        timer -= Time.deltaTime * rate;
        if (timer > 0f) return;

        float progress = Mathf.Clamp01(TrainController.CurrentDistance / finalDistance);
        timer = Mathf.Lerp(intervalStart, intervalEnd, progress) * Random.Range(0.8f, 1.2f) * RoleManager.DiffMul(1.5f, 0.7f);
        if (Supplies.Has(UpgradeType.Projektor)) timer *= 1.3f;

        int alive = 0;
        foreach (var c in CreatureController.All) if (c != null && c.IsAlive && !c.IsLurker) alive++;
        if (alive >= maxAlive + (RoleManager.Diff == 0 ? -2 : RoleManager.Diff == 2 ? 2 : 0)) return;

        Spawn();
    }

    void Spawn()
    {
        var td = TrainDamage.Instance;
        var tb = TrainBody.Instance;
        if (creaturePrefab == null || td == null || tb == null) return;

        int wagon = PickWagon(td);
        if (wagon < 0) return;

        float side = Random.value < 0.5f ? -1f : 1f;
        var pos = new Vector3(side * Random.Range(8f, 16f), 0f, tb.RearWorldZ - Random.Range(15f, 30f));
        var go = Instantiate(creaturePrefab, pos, Quaternion.identity);
        var cc = go.GetComponent<CreatureController>();
        cc.Init(wagon, side);
        // Yolculuk ilerledikçe zombiler çoğalır (%30 → %55)
        float progress = Mathf.Clamp01(TrainController.CurrentDistance / finalDistance);
        bool zombie = Random.value < Mathf.Lerp(0.3f, 0.55f, progress);
        if (zombie) cc.MakeZombie();
        go.GetComponent<NetworkObject>().Spawn(true);

        // Gözcü vagonu sağlamsa önceden haber verir
        if (Supplies.BonusActive(WagonType.Gozcu))
            RoleManager.Instance?.Announce($"Gözcü: {(side < 0 ? "sol" : "sağ")} arkadan {(zombie ? "zombi" : "kurt")} geliyor → {wagon + 1}. vagon!");
    }

    Station lurkStation;

    /// <summary>Binaların içindeki pusu noktalarına (LurkerSpot) zombi koy. Sefer ilerledikçe daha çok nokta dolar.</summary>
    void SpawnLurkers(Station st)
    {
        if (creaturePrefab == null || st == null) return;
        float progress = Mathf.Clamp01(TrainController.CurrentDistance / finalDistance);
        int n = 0;
        foreach (var spot in st.GetComponentsInChildren<LurkerSpot>())
        {
            if (Random.value > Mathf.Clamp01(spot.chance + progress * 0.25f)) continue;
            var go = Instantiate(creaturePrefab, spot.transform.position, spot.transform.rotation);
            go.GetComponent<CreatureController>().MakeLurker();
            go.GetComponent<NetworkObject>().Spawn(true);
            n++;
        }
        if (n > 0) RoleManager.Instance?.Announce($"{st.stationName}: binalardan hırıltılar geliyor... içeri dikkatli girin.");
    }

    /// <summary>Tünel: tavandan doğrudan vagonlara atlayan yaratıklar.</summary>
    public void SpawnFromAbove(int count)
    {
        var td = TrainDamage.Instance;
        var tb = TrainBody.Instance;
        if (!IsServer || creaturePrefab == null || td == null || tb == null || tb.wagons == null) return;
        for (int i = 0; i < count; i++)
        {
            int wagon = PickWagon(td);
            if (wagon < 0) return;
            float side = Random.value < 0.5f ? -1f : 1f;
            float z = tb.wagons[wagon].transform.position.z + Random.Range(-4f, 4f);
            var go = Instantiate(creaturePrefab, new Vector3(side * 1.2f, 7.2f, z), Quaternion.identity);
            go.GetComponent<CreatureController>().InitFromAbove(wagon, side);
            go.GetComponent<NetworkObject>().Spawn(true);
        }
    }

    /// <summary>Sunum modu: tren ışınlandı — aradaki dev yaratık mesafeleri atlanır.</summary>
    public void DevSkipTo(float d)
    {
        while (nextGiant <= d) nextGiant += giantEvery;
    }

    /// <summary>Sunum modu: hemen bir dev yaratık gönder.</summary>
    public void DevGiant()
    {
        if (IsServer) SpawnGiant();
    }

    void SpawnGiant()
    {
        var td = TrainDamage.Instance;
        var tb = TrainBody.Instance;
        if (creaturePrefab == null || td == null || tb == null) return;
        int wagon = PickWagon(td);
        if (wagon < 0) return;
        float side = Random.value < 0.5f ? -1f : 1f;
        var pos = new Vector3(side * 14f, 0f, tb.RearWorldZ - 35f);
        var go = Instantiate(creaturePrefab, pos, Quaternion.identity);
        var c = go.GetComponent<CreatureController>();
        wagon = RearWagon(td);
        c.MakeGiant();
        c.Init(wagon, side);
        go.GetComponent<NetworkObject>().Spawn(true);
        RoleManager.Instance?.Announce($"DEV YARATIK GELİYOR! {wagon + 1}. vagona gidiyor — herkes oraya, içeriden vurun!");
    }

    /// <summary>Bir vagona aynı anda en fazla bu kadar yaratık; fazlası bir öndeki vagona taşar.</summary>
    public const int PerWagonCap = 3;

    /// <summary>
    /// Saldırı hep arkadan gelir: en arkadaki sağlam vagon. O vagon dolmuşsa (3 yaratık) bir öndekine
    /// taşar — yani yaratıklar arkadan öne doğru ilerler, ortadan ya da baştan saldırı olmaz.
    /// </summary>
    public static int PickWagon(TrainDamage td, CreatureController ignore = null)
    {
        if (td == null) return -1;
        int rearmost = -1;
        for (int i = td.Hp.Count - 1; i >= 0; i--)
        {
            if (!td.IsAlive(i)) continue;
            if (rearmost < 0) rearmost = i;
            int n = 0;
            foreach (var c in CreatureController.All)
                if (c != null && c != ignore && c.IsAlive && c.TargetWagon == i) n++;
            if (n < PerWagonCap) return i;
        }
        return rearmost;
    }

    /// <summary>En arkadaki sağlam vagon (dev yaratık hep oraya).</summary>
    public static int RearWagon(TrainDamage td)
    {
        if (td == null) return -1;
        for (int i = td.Hp.Count - 1; i >= 0; i--) if (td.IsAlive(i)) return i;
        return -1;
    }
}
