// ============================================================================
// BRAKEMAN: Son Sefer · BotController.cs
// Mekanik: Boş rolü dolduran bot: trende görev yerine yürür, durumu okuyup karar verir (ör.
//          Makinist istasyonda tam platformda durur).
// Neden:   Takım eksik olsa bile oyunun dengede kalması için.
// ============================================================================

using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Boş rolü dolduran bot. Sunucuda çalışır, trende yürüyerek görev yerine gider
/// ve durumu okuyarak karar verir:
///  - Makinist: istasyona yaklaşınca fren mesafesini hesaplayıp tam platformda durur,
///    herkes binene kadar bekler, korna çalıp kalkar; basınca göre gaz ayarlar, gerekirse buhar tahliye eder.
///  - Ateşçi: kademeye göre gereken ateşi hesaplar, kömürü taşır, ocağı fazla doldurmaz,
///    korna duyunca kalkış için önceden ateşi artırır.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class BotController : NetworkBehaviour
{
    public readonly NetworkVariable<PlayerRole> Role = new NetworkVariable<PlayerRole>();
    public readonly NetworkVariable<bool> Carrying = new NetworkVariable<bool>();
    /// <summary>Elinde servis tabağı (Aşçı botu).</summary>
    public readonly NetworkVariable<byte> CarryDish = new NetworkVariable<byte>();
    /// <summary>Animasyon için: bir işle uğraşıyor (sunucu yazar).</summary>
    public readonly NetworkVariable<bool> Working = new NetworkVariable<bool>();
    /// <summary>Animasyon için: her atışta artar (sunucu yazar).</summary>
    public readonly NetworkVariable<int> ShootCount = new NetworkVariable<int>();
    /// <summary>Animasyon için: yakın dövüş vuruşunda artar (sunucu yazar).</summary>
    public readonly NetworkVariable<int> PunchCount = new NetworkVariable<int>();
    /// <summary>Merdivende (tırmanma pozu için).</summary>
    public readonly NetworkVariable<bool> IsClimbing = new NetworkVariable<bool>();
    /// <summary>Yağma noktasındaki görevi (haritada görünür): -1 yok, -2 treni koru, 0.. bölge.</summary>
    public readonly NetworkVariable<int> Assign = new NetworkVariable<int>(LootAssign.None);
    public static readonly System.Collections.Generic.List<BotController> All = new System.Collections.Generic.List<BotController>();
    float workUntil;           // gerçekten bir işle uğraşıyor (tamir, yağma, enkaz, kürek)
    void Work(float seconds) { workUntil = Mathf.Max(workUntil, Time.time + seconds); }

    /// <summary>Sunucu, Spawn'dan önce ayarlar (NetworkVariable'a doğuştan önce yazılmasın diye).</summary>
    [System.NonSerialized] public PlayerRole pendingRole = PlayerRole.None;

    [Header("Görsel")]
    public TextMesh label;
    public GameObject coalLoad;

    [Header("Davranış")]
    public float moveSpeed = 2.6f;
    [Tooltip("İstasyonda en az bekleme (sn).")]
    public float minDwell = 12f;
    [Tooltip("Herkes binmese bile en fazla bekleme (sn).")]
    public float maxDwell = 60f;
    [Tooltip("Nişancı botun nişan sapması (küçük = isabetli).")]
    public float aimError = 0.03f;

    CharacterController cc;
    float vy;
    float curSpeed;            // yumuşak hızlanma / yavaşlama
    bool arrived;              // varış histerezisi (hedefin dibinde titremesin)
    Vector3 arrivedAt;
    bool climbing;             // merdivende tırmanıyor / iniyor
    Vector3 climbFrom, climbTo;
    int climbPhase;
    float think;
    float cooldown;
    float stuckTimer;
    Vector3 stuckRef;

    // Makinist hafızası
    Station served;
    bool dwelling;
    float dwellTime;
    bool hornDone;
    float departAt;
    bool debrisMode, afterDebris;
    float afterDebrisTime;

    // Makasçı / Nişancı hafızası
    int repairingWagon = -1;
    float repairTick;
    CreatureController target;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
    }

    public override void OnNetworkSpawn()
    {
        CharacterCollision.Register(GetComponent<CharacterController>());
        All.Add(this);
        if (IsServer && pendingRole != PlayerRole.None) Role.Value = pendingRole;
        Carrying.OnValueChanged += OnCarryingChanged;
        Role.OnValueChanged += OnRoleChanged;
        if (coalLoad != null) coalLoad.SetActive(Carrying.Value);
        RefreshLabel();
    }

    public override void OnNetworkDespawn()
    {
        All.Remove(this);
        Carrying.OnValueChanged -= OnCarryingChanged;
        Role.OnValueChanged -= OnRoleChanged;
    }

    void OnCarryingChanged(bool _, bool now)
    {
        if (coalLoad != null) coalLoad.SetActive(now);
    }

    void OnRoleChanged(PlayerRole _, PlayerRole __) => RefreshLabel();

    void RefreshLabel()
    {
        if (label != null) label.text = RoleInfo.Name(Role.Value).ToUpper(new System.Globalization.CultureInfo("tr-TR")) + " · BOT";
    }

    void LateUpdate()
    {
        if (label == null) return;
        var local = PlayerController.Local;
        Camera cam = local != null && local.playerCamera != null ? local.playerCamera : Camera.main;
        if (cam == null) return;
        Vector3 dir = label.transform.position - cam.transform.position;
        if (dir.sqrMagnitude > 0.001f) label.transform.rotation = Quaternion.LookRotation(dir);
        // Küçük, tek satır isim etiketi: çok yakında gizle (yüzüne yapışmasın), uzakta okunur kalsın
        float dist = dir.magnitude;
        var mr = label.GetComponent<MeshRenderer>();
        if (mr != null) mr.enabled = dist > 2.2f && dist < 45f;
        float s = Mathf.Clamp(dist * 0.11f, 0.3f, 4f); // ekranda hep aynı küçük boyda
        label.transform.localScale = new Vector3(s, s, s);
        var c = label.color;
        label.color = new Color(c.r, c.g, c.b, Mathf.Clamp01((dist - 2.2f) / 2f) * 0.85f);
    }

    // =====================================================================
    void Update()
    {
        if (!IsServer || !IsSpawned) return;
        float dt = Time.deltaTime;
        if (cooldown > 0f) cooldown -= dt;

        // Trendeyse tren onu taşır (merdivende tırmanırken de)
        float carry = TrainBody.DeltaZ;
        if (carry != 0f && (climbing || TrainBody.IsInTrainVolume(transform.position)))
        {
            if (climbing) { transform.position += new Vector3(0f, 0f, carry); climbFrom.z += carry; climbTo.z += carry; }
            else if (cc.enabled) { cc.enabled = false; transform.position += new Vector3(0f, 0f, carry); cc.enabled = true; } // çarpışmasız: pervaza takılmasın
            else transform.position += new Vector3(0f, 0f, carry);
            stuckRef.z += carry;
            engagePos.z += carry;
            arrivedAt.z += carry;
        }

        if (!RoleManager.IsPlaying)
        {
            Gravity(dt);
            return;
        }

        if (climbing) { ClimbStep(dt); return; }

        // Trenden düştüyse görev yerine geri dön
        var tb = TrainBody.Instance;
        Vector3 me = transform.position;
        float lz = tb != null ? me.z - tb.transform.position.z : me.z; // trenin ekseninde
        var tcNow = TrainController.Instance;
        bool onPlatform = tb != null && tcNow != null && tcNow.IsAtStation(out _) && me.y > 0.8f && Mathf.Abs(me.x) < 22f
                          && lz > tb.rearZ - 15f && lz < tb.frontZ + 15f;
        var lootSt = LootAssign.CurrentLootStation; // yağma yerleşiminde gezebilir
        if (lootSt != null && me.y > 0.8f && me.x > -3f && me.x < 130f && Mathf.Abs(me.z - lootSt.transform.position.z) < 110f)   // dağınık yerleşim
            onPlatform = true;
        // Rayda enkaz varken temizlemeye inen bot yerde (trenin önünde / yanında) durabilir
        var evBlock = EventDirector.Instance;
        if (evBlock != null && evBlock.IsBlocked && tb != null && Mathf.Abs(me.x) < 6f && lz > tb.rearZ - 10f && lz < tb.frontZ + 45f)
            onPlatform = true;
        if (tb != null && !onPlatform && (me.y < 0.6f || Mathf.Abs(me.x) > 2.5f || lz < tb.rearZ - 3f || lz > tb.frontZ + 3f))
        {
            TrainPosts.Get(Role.Value, out var back, out _);
            Teleport(back);
        }

        switch (Role.Value)
        {
            case PlayerRole.Makinist: MakinistBrain(dt); break;
            case PlayerRole.Atesci: AtesciBrain(dt); break;
            case PlayerRole.Makasci: MakasciBrain(dt); break;
            case PlayerRole.Nisanci: NisanciBrain(dt); break;
            case PlayerRole.Asci: AsciBrain(dt); break;
            default: IdleBrain(dt); break;
        }

        // Yağma noktasında haritada görünen görev
        int want = LootAssign.None;
        if (LootAssign.CurrentLootStation != null)
        {
            if (Role.Value == PlayerRole.Nisanci) want = LootAssign.Guard;
            else if (Role.Value == PlayerRole.Makasci && lootTarget != null)
            {
                var z = lootTarget.GetComponentInParent<LootZone>();
                if (z != null) want = z.index;
            }
        }
        if (Assign.Value != want) Assign.Value = want;

        bool w = Time.time < workUntil && curSpeed < 0.3f && !climbing;
        if (Working.Value != w) Working.Value = w;
    }

    // ---------------- TARET (Makasçı botu) ----------------
    int turretBusy = -1, turretMode;
    float turretTick;

    bool TurretWork(float dt)
    {
        var ts = TurretSystem.Instance;
        var td = TrainDamage.Instance;
        if (ts == null) return false;
        bool Alive(int i) => td == null || td.IsAlive(i);

        // devam eden iş bitti mi?
        if (turretBusy >= 0)
        {
            var cur = ts.Get(turretBusy);
            bool done = !Alive(turretBusy)
                     || (turretMode == 3 && (cur.level == 0 || cur.hp >= TurretSystem.MaxHp))
                     || (turretMode == 1 && (cur.level != 0 || ts.Kits.Value <= 0))
                     || (turretMode == 2 && (cur.level == 0 || cur.level >= TurretSystem.MaxLevel || ts.UpgradeKits.Value <= 0));
            if (done) turretBusy = -1;
        }
        if (turretBusy < 0)
        {
            for (int i = 0; i < ts.Turrets.Count && turretBusy < 0; i++)
                if (Alive(i) && ts.Get(i).level > 0 && ts.Get(i).hp < 40f) { turretBusy = i; turretMode = 3; }
            if (turretBusy < 0 && ts.Kits.Value > 0)
                for (int i = ts.Turrets.Count - 1; i >= 0 && turretBusy < 0; i--)
                    if (Alive(i) && ts.Get(i).level == 0 && TurretMount.ForWagon(i) != null) { turretBusy = i; turretMode = 1; }
            if (turretBusy < 0 && ts.UpgradeKits.Value > 0)
            {
                int best = -1, bestLv = 99;
                for (int i = 0; i < ts.Turrets.Count; i++)
                {
                    var t = ts.Get(i);
                    if (Alive(i) && t.level > 0 && t.level < TurretSystem.MaxLevel && t.level < bestLv) { bestLv = t.level; best = i; }
                }
                if (best >= 0) { turretBusy = best; turretMode = 2; }
            }
            turretTick = turretMode == 3 ? 0.25f : 2.5f;
        }
        if (turretBusy < 0) return false;

        var m = TurretMount.ForWagon(turretBusy);
        if (m == null) { turretBusy = -1; return false; }
        if (!GoTo(m.StandPoint, dt)) return true;
        Vector3 look = m.transform.position - transform.position; look.y = 0f;
        if (look.sqrMagnitude > 0.01f) FaceRotation(Quaternion.LookRotation(look), dt);
        workUntil = Time.time + 0.5f;
        turretTick -= dt;
        if (turretTick <= 0f)
        {
            switch (turretMode)
            {
                case 1: ts.Install(turretBusy); turretBusy = -1; break;
                case 2: ts.Upgrade(turretBusy); turretBusy = -1; break;
                default: ts.Repair(turretBusy, 0.25f); turretTick = 0.25f; break;
            }
        }
        return true;
    }

    // ---------------- AŞÇI ----------------
    // Pişirmeyi Kitchen kendisi yapar (bot aşçıyken tezgaha "İyi" tabak çıkar); bot tabağı alıp yolcuya götürür.
    void AsciBrain(float dt)
    {
        var k = Kitchen.Instance;
        var dc = DiningCar.Instance;
        if (k == null || dc == null) { IdleBrain(dt); return; }
        Vector3 passPos = dc.passStand != null ? dc.passStand.position : dc.pass.position;

        if (CarryDish.Value != 0)
        {
            int who = k.OrderFor(Kitchen.DishOf(CarryDish.Value));
            var po = who >= 0 ? SecretMission.VipObject(who) : null;
            if (po == null)
            {
                // isteyen kalmadı: tezgaha geri bırak
                if (GoTo(new Vector3(passPos.x, transform.position.y, passPos.z), dt)) k.BotReturn(this);
                return;
            }
            Vector3 pp = po.transform.position;
            Vector3 aisle = new Vector3(Mathf.Sign(pp.x) * 0.35f, transform.position.y, pp.z);
            if (!GoTo(aisle, dt)) return;
            Vector3 look = pp - transform.position; look.y = 0f;
            if (look.sqrMagnitude > 0.01f) FaceRotation(Quaternion.LookRotation(look), dt);
            if (cooldown <= 0f) { k.BotServe(this, who); cooldown = 0.8f; }
            return;
        }

        int slot = k.BotPickSlot();
        if (slot >= 0)
        {
            if (!GoTo(new Vector3(passPos.x, transform.position.y, passPos.z), dt)) return;
            if (dc.passStand != null) FaceRotation(dc.passStand.rotation, dt);
            if (cooldown <= 0f) { k.BotTake(this, slot); cooldown = 0.6f; }
            return;
        }

        // boşta: ocağın başında pişiriyor
        Vector3 cs = dc.cookStand != null ? dc.cookStand.position : dc.stove.position;
        if (GoTo(new Vector3(cs.x, transform.position.y, cs.z), dt))
        {
            if (dc.cookStand != null) FaceRotation(dc.cookStand.rotation, dt);
            if (k.Orders.Count > 0) workUntil = Time.time + 0.5f;
        }
    }

    // ---------------- MAKİNİST ----------------
    void MakinistBrain(float dt)
    {
        TrainPosts.Get(PlayerRole.Makinist, out var post, out var postRot);
        if (!GoTo(post, dt)) return;
        FaceRotation(postRot, dt);

        think -= dt;
        if (think > 0f) return;
        think = 0.25f;

        var tc = TrainController.Instance;
        var boiler = Boiler.Instance;
        var ws = WorldScroller.Instance;
        if (tc == null) return;

        if (boiler != null && boiler.Pressure.Value > 106f) boiler.Vent();

        float d = TrainController.CurrentDistance;
        float v = tc.Speed.Value;
        float tol = tc.stationTolerance * 0.6f;

        // İstasyonda bekleme
        if (dwelling)
        {
            dwellTime += 0.25f;
            tc.SetNotch(0);
            if (IsLastStation(ws, served)) return; // son durak: bekle

            var fog = FogSystem.Instance;
            float fogSec = fog != null ? fog.SecondsIfStopped : 999f;
            bool aboard = RoleManager.EveryoneAboard();

            // Güvenli bölge: süre yok; herkes "hazır" deyip bininceye kadar bekle
            if (served != null && served.safeZone)
            {
                int ready = RoleManager.ReadyCount(out int humans);
                bool go = aboard && (humans == 0 ? dwellTime >= minDwell : ready >= humans);
                if (!hornDone && go)
                {
                    tc.Horn();
                    hornDone = true;
                    departAt = dwellTime + 4f;
                }
                if (hornDone && dwellTime >= departAt && aboard)
                {
                    dwelling = false;
                    tc.SetNotch(CruiseNotch(boiler));
                }
                if (hornDone && !go) hornDone = false; // biri hazırı geri aldı
                return;
            }

            // Herkes bindiyse ya da sis yaklaştıysa korna çal.
            // Yağmada insan oyuncu varsa süre sınırı yok: onlar dönene kadar (ya da sis gelene kadar) bekle.
            RoleManager.ReadyCount(out int humansHere);
            bool timeUp = humansHere == 0 && dwellTime >= maxDwell;
            if (!hornDone && ((dwellTime >= minDwell && aboard) || timeUp || fogSec < 18f))
            {
                tc.Horn();
                hornDone = true;
                departAt = dwellTime + 4f;
            }
            // Korna + 4 sn; binmeyen varsa sis çok yaklaşana kadar bekle
            if (hornDone && dwellTime >= departAt && (aboard || fogSec < 8f || (humansHere == 0 && dwellTime >= maxDwell + 15f)))
            {
                dwelling = false;
                tc.SetNotch(CruiseNotch(boiler));
            }
            return;
        }

        // Rayda enkaz: farlar görünce (130 m) dur, temizlenene kadar bekle
        var ev = EventDirector.Instance;
        if (ev != null && ev.BlockDistance(out float blockAt))
        {
            float r2 = blockAt - 3f - d;
            if (r2 < 130f)
            {
                debrisMode = true;
                float stopD = v * v / (2f * tc.EffectiveBrake);
                if (v < 0.1f && r2 < 8f) { tc.SetNotch(0); return; }        // bekle
                if (r2 <= stopD + 2f + v * 0.5f) { tc.SetNotch(0); return; } // fren
                if (v < 0.5f) { tc.SetNotch(1); return; }                   // yanaş
                tc.SetNotch(r2 < 60f ? 1 : CruiseNotch(boiler));
                return;
            }
        }
        if (debrisMode)
        {
            // Enkaz az önce temizlendi: herkesin binmesini bekle, korna çal
            debrisMode = false;
            afterDebris = true;
            afterDebrisTime = 0f;
            tc.Horn();
        }
        if (afterDebris)
        {
            afterDebrisTime += 0.25f;
            var fog2 = FogSystem.Instance;
            float fogSec2 = fog2 != null ? fog2.SecondsIfStopped : 999f;
            if (RoleManager.EveryoneAboard() || fogSec2 < 8f || afterDebrisTime > 40f) afterDebris = false;
            else { tc.SetNotch(0); return; }
        }

        Station next = NextUnserved(ws, d, tol);
        if (next != null)
        {
            float r = next.distance - d;
            float stopDist = v * v / (2f * tc.EffectiveBrake);

            if (v < 0.1f && Mathf.Abs(r) < tol)
            {
                served = next;
                dwelling = true;
                dwellTime = 0f;
                hornDone = false;
                tc.SetNotch(0);
                return;
            }
            if (r < -tol)
            {
                served = next; // kaçırdık, bir sonrakine
                return;
            }
            if (r <= stopDist + 2f + v * 0.5f)
            {
                // Sis çok yakınsa (ve son durak değilse) durmadan geç
                var fog = FogSystem.Instance;
                if (fog != null && !next.safeZone && !IsLastStation(ws, next) && fog.SecondsIfStopped < 22f)
                {
                    served = next;
                    RoleManager.Instance?.Announce($"Makinist: sis çok yakın, {next.stationName} durmadan geçiliyor!");
                    tc.SetNotch(CruiseNotch(boiler));
                    return;
                }
                tc.SetNotch(0); // fren
                return;
            }
            if (v < 0.5f && r < 60f)
            {
                tc.SetNotch(1); // yavaşça yaklaş
                return;
            }
        }

        tc.SetNotch(CruiseNotch(boiler));
    }

    static int CruiseNotch(Boiler b)
    {
        if (b == null) return TrainController.MaxNotch;
        float p = b.Pressure.Value;
        if (p < 35f) return 1;
        if (p < 55f) return 2;
        return 3;
    }

    Station NextUnserved(WorldScroller ws, float d, float tol)
    {
        if (ws == null || ws.stations == null) return null;
        Station best = null;
        foreach (var s in ws.stations)
        {
            if (s == null || !s.Active || s == served || s.distance + tol < d) continue;
            if (best == null || s.distance < best.distance) best = s;
        }
        return best;
    }

    static bool IsLastStation(WorldScroller ws, Station s)
    {
        if (ws == null || s == null || ws.stations == null) return false;
        foreach (var o in ws.stations)
            if (o != null && o.distance > s.distance) return false;
        return true;
    }

    // ---------------- ATEŞÇİ ----------------
    void AtesciBrain(float dt)
    {
        var boiler = Boiler.Instance;
        var tc = TrainController.Instance;
        if (boiler == null || tc == null)
        {
            Gravity(dt);
            return;
        }

        if (Carrying.Value)
        {
            TrainPosts.GetFirebox(out var firePos, out var fireRot);
            if (!GoTo(firePos, dt)) return;
            FaceRotation(fireRot, dt);
            if (cooldown > 0f) return;

            // Korna çaldıysa kalkış yakın: tam yol için ateşi önceden hazırla
            int plannedNotch = Time.time - tc.LastHornTime < 10f ? TrainController.MaxNotch : tc.Notch.Value;
            float desired = boiler.Pressure.Value > 100f ? 0f : Boiler.FuelForNotch(plannedNotch);

            if (boiler.CanShovel && boiler.Fuel.Value + Boiler.ShovelAmount <= desired + 8f)
            {
                if (boiler.Shovel())
                {
                    Work(0.6f);
                    Carrying.Value = false;
                    cooldown = 0.6f;
                }
            }
        }
        else
        {
            TrainPosts.Get(PlayerRole.Atesci, out var coalPos, out var coalRot);
            if (!GoTo(coalPos, dt)) return;
            FaceRotation(coalRot, dt);
            if (cooldown > 0f) return;
            if (boiler.TakeCoal())
            {
                Carrying.Value = true;
                cooldown = 0.5f;
            }
        }
    }

    // ---------------- MAKASÇI ----------------
    void MakasciBrain(float dt)
    {
        var ss = SwitchSystem.Instance;
        var td = TrainDamage.Instance;
        float d = TrainController.CurrentDistance;

        // 0a) Dev yaratık vagona tutunduysa pencereden levye ile vur
        if (HelpWithGiant(dt)) return;

        // 0b) Tren enkazın önünde durduysa in ve temizle
        if (HelpClearDebris(dt)) return;

        // 1) Yaklaşan makas yanlış ayarlıysa koş ve düzelt (bot haritayı okur)
        var lever = SwitchLever.Instance;
        float jd = 0f;
        Branch good = Branch.Sol;
        int jIdx = -1;
        bool hasNext = ss != null && ss.HasNext(out jd, out good, out jIdx) && jd - d < 280f;
        if (hasNext && ss.IsChoice(jIdx)) good = ChoiceDecision(jIdx); // kavşak: ihtiyaca göre yağmaya sap
        if (hasNext && lever != null && ss.Setting.Value != good)
        {
            Vector3 lp = lever.botStand != null ? lever.botStand.position : lever.transform.position;
            if (!GoTo(lp, dt)) return;
            if (lever.botStand != null) FaceRotation(lever.botStand.rotation, dt);
            if (cooldown <= 0f)
            {
                ss.SetBranch(good);
                cooldown = 0.8f;
            }
            return;
        }

        // 1b) Taretler: bozulanı tamir et, kit varsa kur / geliştir
        if (TurretWork(dt)) return;

        // 2) Hasarlı vagonu tamir et (75'in altına düşeni seç, 100'e kadar onar)
        if (td != null && td.CanRepair)
        {
            if (repairingWagon < 0 || !td.IsAlive(repairingWagon) || td.HpOf(repairingWagon) >= TrainDamage.MaxHp)
                repairingWagon = td.MostDamaged(90f);

            var panel = repairingWagon >= 0 ? RepairPanel.ForWagon(repairingWagon) : null;
            if (panel != null)
            {
                Vector3 pp = panel.botStand != null ? panel.botStand.position : panel.transform.position;
                if (!GoTo(pp, dt)) return;
                if (panel.botStand != null) FaceRotation(panel.botStand.rotation, dt);
                repairTick -= dt;
                if (repairTick <= 0f)
                {
                    repairTick = 0.25f;
                    td.Repair(repairingWagon, 2.5f);
                    Work(0.4f);
                }
                return;
            }
        }
        else repairingWagon = -1;

        // 3) İstasyonda boştaysa ganimet topla (sis uzaktaysa ve korna çalmadıysa)
        var tc = TrainController.Instance;
        var fog = FogSystem.Instance;
        var sup = Supplies.Instance;
        if (tc != null && sup != null && tc.IsAtStation(out var st)
            && (fog == null || fog.SecondsIfStopped > 25f) && Time.time - tc.LastHornTime > 12f)
        {
            if (lootTarget == null || lootTarget.IsLooted || lootTarget.Station != st)
            {
                lootTarget = PickLoot(st);
                lootTimer = 0f;
            }
            if (lootTarget != null)
            {
                if (!GoTo(lootTarget.StandPoint, dt)) return;
                Vector3 look = lootTarget.transform.position - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) FaceRotation(Quaternion.LookRotation(look), dt);
                lootTimer += dt;
                Work(0.3f);
                if (lootTimer >= lootTarget.openTime)
                {
                    if (!sup.IsLooted(lootTarget.Id)) RunStats.Add(PlayerRole.Makasci, RunStats.Stat.Loot);
                    sup.Loot(lootTarget.Id, lootTarget.Kind, "Makasçı bot");
                    lootTarget = null;
                }
                return;
            }
        }
        lootTarget = null;

        IdleBrain(dt);
    }

    LootCrate lootTarget;
    float lootTimer;
    int decidedJunction = -1;
    Branch decidedBranch;

    /// <summary>Yağmada en çok ihtiyaç olan türden, oyuncuların almadığı bölgedeki en yakın sandık.</summary>
    LootCrate PickLoot(Station st)
    {
        var td = TrainDamage.Instance;
        var b = Boiler.Instance;
        var a = Armory.Instance;
        LootCrate best = null;
        float bestScore = float.MinValue;
        foreach (var c in LootCrate.All)
        {
            if (c == null || c.Station != st || c.IsLooted) continue;
            float dist = Vector3.Distance(c.transform.position, transform.position);
            if (dist > 150f) continue;
            var z = c.GetComponentInParent<LootZone>();
            if (CreatureController.LurkerIn(z)) continue;   // içeride zombi var: bot girmez (oyuncular temizlesin)
            bool humanThere = false;
            if (z != null)
                foreach (var p in PlayerController.All)
                    if (p != null && p.Assign.Value == z.index) humanThere = true;
            float need;
            switch (c.Kind)
            {
                case LootKind.Komur: need = b != null && b.CoalStock.Value < 25 ? 3f : 1f; break;
                case LootKind.Hurda: need = td != null && td.Scrap.Value < 8 ? 3f : 1.5f; break;
                case LootKind.Mermi: need = a != null && a.Reserve.Value < 15 ? 2.5f : 1f; break;
                case LootKind.Nadir: need = 2f; break;
                default: need = 1.5f; break;
            }
            float score = need * 10f - dist * 0.3f - (humanThere ? 12f : 0f);
            if (score > bestScore) { bestScore = score; best = c; }
        }
        return best;
    }

    /// <summary>Kavşakta bot Makasçı: kaynak azsa ve sis uzaksa yağmaya sapar.</summary>
    Branch ChoiceDecision(int junction)
    {
        if (decidedJunction == junction) return decidedBranch;
        var td = TrainDamage.Instance;
        var b = Boiler.Instance;
        var a = Armory.Instance;
        var fog = FogSystem.Instance;
        bool need = (td != null && td.Scrap.Value < 8) || (b != null && b.CoalStock.Value < 25)
                    || (a != null && a.Reserve.Value < 15) || (Supplies.Instance != null && Supplies.Instance.RareParts.Value < 1);
        bool fogOk = fog == null || fog.Gap > 170f;
        decidedJunction = junction;
        decidedBranch = need && fogOk ? Branch.Sol : Branch.Sag;
        var target = SwitchSystem.Instance != null ? SwitchSystem.Instance.ChoiceTarget(junction) : null;
        if (target != null)
            RoleManager.Instance?.Announce(decidedBranch == Branch.Sol
                ? $"Makasçı bot: {target.stationName} yerleşimine sapıyoruz, yağma var!"
                : $"Makasçı bot: {target.stationName} atlanıyor, {(fogOk ? "kaynak yeterli" : "sis çok yakın")}.");
        return decidedBranch;
    }

    // ---------------- NİŞANCI ----------------
    void NisanciBrain(float dt)
    {
        var a = Armory.Instance;
        if (a == null)
        {
            Gravity(dt);
            return;
        }

        bool threatOnTrain = false;
        foreach (var c in CreatureController.All)
            if (c != null && c.IsAlive && c.IsAttached.Value) threatOnTrain = true;

        // Mermi azaldıysa ve trende yaratık yoksa sandığa git
        var crate = AmmoCrate.Instance;
        if (crate != null && crate.botStand != null && a.Reserve.Value < 6 && a.Mag.Value <= 2 && !threatOnTrain)
        {
            var w = crate.GetComponentInParent<Wagon>();
            var td = TrainDamage.Instance;
            if (w == null || td == null || td.IsAlive(w.index))
            {
                if (!GoTo(crate.botStand.position, dt)) return;
                FaceRotation(crate.botStand.rotation, dt);
                if (cooldown <= 0f)
                {
                    a.TakeAmmo();
                    cooldown = 0.5f;
                }
                return;
            }
        }

        think -= dt;
        if (think <= 0f)
        {
            think = 0.15f;
            target = PickTarget(a, out engagePos, out hasEngagePos);
        }

        // Çok yaratık yaklaşıyorsa fişek at
        if (a.Flares.Value > 0 && cooldown <= 0f)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var c in CreatureController.All)
            {
                if (c == null || !c.IsAlive || c.IsAttached.Value || c.IsGiant.Value) continue;
                if (Vector3.Distance(c.transform.position, transform.position) > 45f) continue;
                sum += c.transform.position;
                n++;
            }
            if (n >= 3)
            {
                Vector3 center = sum / n;
                Vector3 eyeF = Eye();
                if (!Armory.UnderRoof(eyeF) && a.FireFlare(eyeF, (center - eyeF).normalized)) cooldown = 2f;   // fişek sadece açıkta
            }
        }

        if (target == null || !target.IsAlive || !target.IsSpawned)
        {
            target = null;
            if (HelpClearDebris(dt)) return; // boştaysa enkaza yardım et
            TrainPosts.Get(PlayerRole.Nisanci, out var post, out _);
            if (!GoTo(post, dt)) return;
            FaceRotation(Quaternion.LookRotation(Vector3.back), dt); // sisi izle
            if (!a.Reloading && a.Mag.Value < a.MagSize && a.Reserve.Value > 0) a.StartReload();
            return;
        }

        Vector3 eye = Eye();
        Vector3 aim = TargetPoint(target);

        // Buradan görünmüyorsa görebileceği yere git (gerekirse merdivenden in, vagona gir)
        if (!HasLineOfSight(eye, target))
        {
            if (hasEngagePos) GoTo(engagePos, dt);
            else Gravity(dt);
            return;
        }

        Vector3 to = aim - eye;
        Vector3 flat = new Vector3(to.x, 0f, to.z);
        if (flat.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat), 360f * dt);
        Gravity(dt);

        if (Vector3.Angle(transform.forward, flat) < 8f && a.CanFire)
        {
            Vector3 dir = (to.normalized + Random.insideUnitSphere * aimError).normalized;
            a.Shoot(eye, dir);
            ShootCount.Value++;
        }
    }

    Vector3 engagePos;
    bool hasEngagePos;

    Vector3 Eye() => transform.position + Vector3.up * 1.6f;
    static Vector3 TargetPoint(CreatureController c) => c.transform.position + Vector3.up * 0.5f;

    static bool HasLineOfSight(Vector3 eye, CreatureController c)
    {
        Vector3 cp = TargetPoint(c);
        if (Physics.Linecast(eye, cp, out var hit, ~0, QueryTriggerInteraction.Ignore))
            return hit.collider.GetComponentInParent<CreatureController>() == c;
        return true;
    }

    /// <summary>
    /// Öncelik: içerideki > vagona tutunmuş > canı az vagonu hedefleyen > en yakın.
    /// Görüş yoksa, görebileceği bir duruş noktası da hesaplar.
    /// </summary>
    CreatureController PickTarget(Armory a, out Vector3 engage, out bool hasEngage)
    {
        engage = Vector3.zero;
        hasEngage = false;
        Vector3 eye = Eye();
        var td = TrainDamage.Instance;
        CreatureController best = null;
        float bestScore = float.MaxValue;
        Vector3 bestEngage = Vector3.zero;
        bool bestHasEngage = false;

        foreach (var c in CreatureController.All)
        {
            if (c == null || !c.IsAlive) continue;
            Vector3 cp = TargetPoint(c);
            float dist = Vector3.Distance(eye, cp);
            if (dist > a.Range) continue;

            bool los = HasLineOfSight(eye, c);
            Vector3 eng = Vector3.zero;
            bool hasEng = false;
            if (!los)
            {
                hasEng = FindEngagePosition(c, out eng);
                if (!hasEng) continue; // ulaşamıyor
            }

            float score = dist;
            if (c.IsInside.Value) score -= 200f;
            else if (c.IsGiant.Value && c.IsAttached.Value) score -= 150f;
            else if (c.IsAttached.Value) score -= 100f;
            if (!los) score += 25f; // yürümesi gerekiyor
            if (td != null) score += td.HpOf(c.TargetWagon) * 0.3f;

            if (score < bestScore)
            {
                bestScore = score;
                best = c;
                bestEngage = eng;
                bestHasEngage = hasEng;
            }
        }
        engage = bestEngage;
        hasEngage = bestHasEngage;
        return best;
    }

    /// <summary>Vagonun içinde, yaratığı görebileceği koridor noktası.</summary>
    bool FindEngagePosition(CreatureController c, out Vector3 pos)
    {
        pos = Vector3.zero;
        var tb = TrainBody.Instance;
        if (tb == null || tb.wagons == null || c.TargetWagon < 0 || c.TargetWagon >= tb.wagons.Length) return false;
        float wagonZ = tb.wagons[c.TargetWagon].transform.position.z;
        float cz = c.transform.position.z;

        if (c.IsInside.Value)
        {
            // Aynı vagonda, 2.5 m uzaktan
            float dz = transform.position.z >= cz ? 2.5f : -2.5f;
            float z = Mathf.Clamp(cz + dz, wagonZ - 5.2f, wagonZ + 5.2f);
            if (Mathf.Abs(z - cz) < 1.2f) z = Mathf.Clamp(cz - dz, wagonZ - 5.2f, wagonZ + 5.2f);
            pos = new Vector3(0f, 1.22f, z);
            return true;
        }

        // Dışarıda tutunmuş / yaklaşıyor: koridordan pencereye bakan nokta ara
        float[] offsets = { 0f, 0.7f, -0.7f, 1.4f, -1.4f, 2.1f, -2.1f };
        foreach (float o in offsets)
        {
            float z = Mathf.Clamp(cz + o, wagonZ - 5.2f, wagonZ + 5.2f);
            Vector3 eye = new Vector3(0f, 1.22f + 1.6f, z);
            if (HasLineOfSight(eye, c))
            {
                pos = new Vector3(0f, 1.22f, z);
                return true;
            }
        }
        // Ortadaki yan kapıdan
        pos = new Vector3(0f, 1.22f, wagonZ);
        return true;
    }

    // ---------------- Ortak yardımlar ----------------

    /// <summary>Tren enkaz yüzünden durduysa enkazın yanına git ve temizle.</summary>
    bool HelpClearDebris(float dt)
    {
        var ev = EventDirector.Instance;
        if (ev == null || !ev.IsBlocked || !ev.NextDebris(out float D, out _)) return false;
        Vector3 pile = ev.DebrisWorldPos(D);
        float side = Role.Value == PlayerRole.Makasci ? 1f : -1f; // iki bot iki yandan
        Vector3 stand = new Vector3(side * 2.2f, 0.02f, pile.z + 0.6f);
        if (!GoTo(stand, dt)) return true;
        Vector3 look = pile - transform.position;
        look.y = 0f;
        if (look.sqrMagnitude > 0.01f) FaceRotation(Quaternion.LookRotation(look), dt);
        clearTick -= dt;
        if (clearTick <= 0f)
        {
            clearTick = 0.25f;
            ev.AddClear(0.25f / ev.debrisClearSeconds);
            Work(0.4f);
        }
        return true;
    }

    /// <summary>Dev yaratık bir vagona tutunduysa vagonun içinden, pencereden vur.</summary>
    bool HelpWithGiant(float dt)
    {
        CreatureController giant = null;
        foreach (var c in CreatureController.All)
            if (c != null && c.IsAlive && c.IsGiant.Value && c.IsAttached.Value) giant = c;
        var tb = TrainBody.Instance;
        if (giant == null || tb == null || tb.wagons == null || giant.TargetWagon < 0) return false;

        float wagonZ = tb.wagons[giant.TargetWagon].transform.position.z;
        float z = Mathf.Clamp(giant.transform.position.z, wagonZ - 5f, wagonZ + 5f);
        Vector3 stand = new Vector3(Mathf.Sign(giant.transform.position.x) * 0.3f, 1.22f, z);
        if (!GoTo(stand, dt)) return true;

        Vector3 to = giant.transform.position + Vector3.up * 1.5f - Eye();
        Vector3 flat = new Vector3(to.x, 0f, to.z);
        if (flat.sqrMagnitude > 0.01f) FaceRotation(Quaternion.LookRotation(flat), dt);
        if (cooldown <= 0f && flat.magnitude < 3.2f)
        {
            giant.TakeDamage(MeleeStats.Of(MeleeStats.ForRole(Role.Value)).damage, Role.Value); // pencereden rolün aleti
            PunchCount.Value++;
            cooldown = 0.6f;
        }
        return true;
    }

    float clearTick;

    // ---------------- Bekleme ----------------
    void IdleBrain(float dt)
    {
        TrainPosts.Get(Role.Value, out var post, out var rot);
        if (GoTo(post, dt)) FaceRotation(rot, dt);
    }

    // =====================================================================
    // Hareket: tren düz bir hat; önce koridora (x=0), sonra boyuna, sonra hedefe.
    // =====================================================================
    bool GoTo(Vector3 target, float dt)
    {
        Vector3 p = transform.position;
        Vector3 flat = target - p;
        flat.y = 0f;

        // Farklı kattaysa (zemin ↔ çatı): en yakın merdivene yürü, tırman / in
        if (Mathf.Abs(target.y - p.y) > 1.5f && cc.isGrounded)
        {
            if (FindLadder(p, target, out var from, out var to))
            {
                Vector3 f = from - p;
                f.y = 0f;
                if (f.magnitude > 0.2f)
                {
                    target = from; // önce merdivenin dibine / tepesine
                    flat = f;
                }
                else
                {
                    StartClimb(from, to); // merdivenden gerçekten tırman / in
                    return false;
                }
            }
            else
            {
                Teleport(target);
                return false;
            }
        }

        // Varış: hedefe 0.12 m girince dur; hedef 0.45 m'den fazla kaymadıkça yeniden yürüme
        float fm = flat.magnitude;
        if (arrived && (target - arrivedAt).sqrMagnitude < 0.2f && fm < 0.45f) fm = 0f;
        if (fm < 0.12f)
        {
            if (!arrived) { arrived = true; arrivedAt = target; }
            curSpeed = 0f;
            Gravity(dt);
            stuckTimer = 0f;
            stuckRef = p;
            return true;
        }
        arrived = false;

        Vector3 way = Waypoint(p, target);

        Vector3 dir = way - p;
        dir.y = 0f;
        float dist = dir.magnitude;
        if (dist > 0.0001f) dir /= dist;

        // yumuşak hızlan, hedefe yaklaşınca yavaşla; keskin dönüşte biraz yavaşla
        float turn = Vector3.Angle(transform.forward, dir);
        float want = Mathf.Min(moveSpeed, 0.6f + flat.magnitude * 2.5f) * (turn > 70f ? 0.45f : 1f);
        curSpeed = Mathf.MoveTowards(curSpeed, want, 7f * dt);
        float step = Mathf.Min(curSpeed * dt, dist);

        // Önündeki karaktere girme: yana hafifçe kayarak geç (çarpışma kapalı, iç içe geçmesinler)
        Vector3 side = Vector3.zero;
        foreach (var other in CharacterCollision.All)
        {
            if (other == null || other == cc) continue;
            Vector3 off = p - other.transform.position;
            off.y = 0f;
            float d = off.magnitude;
            if (d < 0.75f && d > 0.001f && Mathf.Abs(other.transform.position.y - p.y) < 1f)
            {
                Vector3 lat = off - Vector3.Project(off, dir);
                if (lat.sqrMagnitude < 0.0004f) lat = Vector3.Cross(Vector3.up, dir) * 0.05f; // tam arkasındaysa sağdan geç
                side += lat.normalized * (0.75f - d) * 1.6f;
            }
        }
        if (side.sqrMagnitude > 0.0001f && Mathf.Abs(p.x) < 1.45f) side.x = Mathf.Clamp(side.x, -0.6f - p.x, 0.6f - p.x); // koridorda kal

        vy = cc.isGrounded ? -2f : vy + Physics.gravity.y * dt;
        cc.Move(dir * step + side * dt + Vector3.up * (vy * dt));

        if (dir.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 420f * dt);

        // Takıldıysa hedefe ışınlan
        stuckTimer += dt;
        if (stuckTimer > 1.5f)
        {
            if ((transform.position - stuckRef).sqrMagnitude < 0.04f) Teleport(target);
            stuckRef = transform.position;
            stuckTimer = 0f;
        }
        return false;
    }

    /// <summary>
    /// Trenin içi dar bir koridor: içerideyken önce ortaya (x=0), sonra boyuna yürür.
    /// İçeriden dışarı (istasyon platformu) ya da dışarıdan içeri en yakın yan kapıdan geçer.
    /// </summary>
    static Vector3 Waypoint(Vector3 p, Vector3 target)
    {
        bool pIn = Mathf.Abs(p.x) < 1.45f && p.y > 1.1f && p.y < 3f;
        bool tIn = Mathf.Abs(target.x) < 1.45f;

        if (pIn && !tIn)
        {
            float doorZ = NearestDoorZ(target.z);
            if (Mathf.Abs(p.z - doorZ) > 0.25f) return AisleWay(p, new Vector3(0f, p.y, doorZ));
            return new Vector3(Mathf.Sign(target.x) * 2.3f, p.y, doorZ);
        }
        if (!pIn && tIn && p.y < 3f)
        {
            float doorZ = NearestDoorZ(p.z);
            var outside = new Vector3(Mathf.Sign(p.x) * 2.3f, p.y, doorZ);
            if (new Vector2(p.x - outside.x, p.z - outside.z).magnitude > 0.3f) return outside;
            return new Vector3(0f, p.y, doorZ);
        }
        if (pIn && tIn) return AisleWay(p, target);

        // Yerleşim binaları: duvarın içinden geçme, kapıdan gir / çık
        var zp = LootZone.EnclosedAt(p);
        var zt = LootZone.EnclosedAt(target);
        if (zp != zt)
        {
            if (zp != null)
            {
                Vector3 lp = zp.transform.InverseTransformPoint(p);
                Vector3 d = Mathf.Abs(lp.z) > 0.45f && lp.x > -zp.size.x * 0.5f + 0.5f ? zp.DoorInside : zp.DoorOutside;
                return new Vector3(d.x, p.y, d.z);
            }
            if (zt != null)
            {
                Vector3 lp = zt.transform.InverseTransformPoint(p);
                Vector3 d = Mathf.Abs(lp.z) > 0.45f || lp.x < -zt.size.x * 0.5f - 1.3f ? zt.DoorOutside : zt.DoorInside;
                return new Vector3(d.x, p.y, d.z);
            }
        }
        return target;
    }

    static Vector3 AisleWay(Vector3 p, Vector3 target)
    {
        float dz = target.z - p.z;
        if (Mathf.Abs(dz) <= 0.6f) return target;
        // koridorun ortasına çapraz, yumuşak geçiş (eskiden 25 cm'lik zikzak adımlarla gidiyordu)
        return Mathf.Abs(p.x) > 0.2f
            ? new Vector3(0f, p.y, p.z + Mathf.Sign(dz) * Mathf.Min(Mathf.Abs(dz), 1.2f))
            : new Vector3(0f, p.y, target.z);
    }

    /// <summary>Kopmamış vagonların orta (yan kapı) z'lerinden en yakını.</summary>
    static float NearestDoorZ(float z)
    {
        var tb = TrainBody.Instance;
        var td = TrainDamage.Instance;
        float best = z, bestD = float.MaxValue;
        if (tb == null || tb.wagons == null) return z;
        foreach (var w in tb.wagons)
        {
            if (w == null || (td != null && td.Hp.Count > w.index && !td.IsAttached(w.index))) continue;
            float wz = w.transform.position.z;
            float d = Mathf.Abs(wz - z);
            if (d < bestD) { bestD = d; best = wz; }
        }
        return best;
    }

    static Ladder[] ladders;

    /// <summary>
    /// Kat değiştirmek için merdiven: çatıdaysa üstünde durduğu vagonun merdiveni,
    /// zemindeyse hedef çatının merdiveni. from = yaklaşma noktası, to = merdivenin öbür ucu.
    /// </summary>
    static bool FindLadder(Vector3 p, Vector3 target, out Vector3 from, out Vector3 to)
    {
        from = to = Vector3.zero;
        if (ladders == null || ladders.Length == 0 || ladders[0] == null)
            ladders = FindObjectsByType<Ladder>();

        bool onRoof = p.y > 2.5f;
        float refZ = onRoof ? p.z : target.z;   // hangi vagonun çatısı
        Ladder best = null;
        float bestDz = float.MaxValue;
        foreach (var l in ladders)
        {
            if (l == null || !l.gameObject.activeInHierarchy) continue;
            var col = l.GetComponent<Collider>();
            if (col != null && !col.enabled) continue; // kopmuş vagon
            float dz = refZ - l.transform.position.z;  // merdiven vagonun arka duvarında → çatı önünde
            if (dz < 0f || dz > 14.5f) continue;
            if (dz < bestDz) { bestDz = dz; best = l; }
        }
        if (best == null) return false;

        Vector3 lp = best.transform.position;
        Vector3 top = new Vector3(lp.x, TrainPosts.RoofTop + 0.05f, lp.z + 0.45f);
        Vector3 bottom = new Vector3(lp.x, 1.22f, lp.z - 0.45f);
        from = onRoof ? top : bottom;
        to = onRoof ? bottom : top;
        return true;
    }

    void StartClimb(Vector3 from, Vector3 to)
    {
        climbing = true;
        IsClimbing.Value = true;
        climbFrom = from;
        climbTo = to;
        climbPhase = 0;
        cc.enabled = false;
        curSpeed = 0f;
    }

    /// <summary>Merdiven: yukarı çıkarken önce dikey tırman sonra çatıya adım at; inerken tersi.</summary>
    void ClimbStep(float dt)
    {
        bool up = climbTo.y > climbFrom.y;
        // ara nokta: merdivenin önünde, hedef yükseklikte (çıkış) ya da başlangıç yüksekliğinde (iniş)
        Vector3 mid = up ? new Vector3(climbFrom.x, climbTo.y + 0.05f, climbFrom.z)
                         : new Vector3(climbTo.x, climbFrom.y, climbTo.z);
        Vector3 goal = climbPhase == 0 ? (up ? mid : mid) : climbTo;
        float spd = (climbPhase == 0) == up ? 2.2f : 1.8f; // dikey kısım 2.2 m/sn
        transform.position = Vector3.MoveTowards(transform.position, goal, spd * dt);
        Vector3 face = new Vector3(0f, 0f, up ? 1f : -1f);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), 420f * dt);
        if ((transform.position - goal).sqrMagnitude < 0.0004f)
        {
            if (climbPhase == 0) climbPhase = 1;
            else
            {
                climbing = false;
                IsClimbing.Value = false;
                cc.enabled = true;
                vy = -2f;
                stuckTimer = 0f;
                stuckRef = transform.position;
            }
        }
    }

    void Gravity(float dt)
    {
        vy = cc.isGrounded ? -2f : vy + Physics.gravity.y * dt;
        cc.Move(Vector3.up * (vy * dt));
    }

    void FaceRotation(Quaternion rot, float dt)
    {
        Vector3 f = rot * Vector3.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(f), 8f * dt);
    }

    void Teleport(Vector3 pos)
    {
        cc.enabled = false;
        transform.position = pos + Vector3.up * 0.05f;
        cc.enabled = true;
        vy = 0f;
    }
}
