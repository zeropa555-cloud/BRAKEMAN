using System;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// FPS oyuncu. Trenin üstünde/içinde dururken tren sabit olduğu için normal yürür.
/// Trenden düşüp yere (veya istasyon platformuna) basarsa dünya ile birlikte geriye sürüklenir
/// = geride kalır.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : NetworkBehaviour
{
    public static PlayerController Local { get; private set; }
    public static readonly List<PlayerController> All = new List<PlayerController>();
    public static event Action<PlayerController> LocalSpawned;
    public static event Action<PlayerController> LocalDespawned;

    [Header("Referanslar")]
    public Transform cameraRoot;
    public Camera playerCamera;
    [Tooltip("Nişancı'nın elindeki tüfek modeli (Art/Models/Weapons/Rifle). Boşsa basit kutu tüfek.")]
    public GameObject rifleModel;
    [Tooltip("Taşınan kömür kovası modeli (Art/Models/Coal/CoalBucket). Boşsa siyah kutu.")]
    public GameObject coalModel;
    [Tooltip("Birinci şahıs tüfeğin kameraya göre yeri / dönüşü (elle ayarlanabilir).")]
    public Vector3 rifleViewPos = new Vector3(0.16f, -0.16f, 0.3f);
    public Vector3 rifleViewEuler = new Vector3(0f, -2f, 0f);
    public AudioListener audioListener;
    public Light flashlight;
    public Renderer[] bodyRenderers;

    [Header("Hareket")]
    public float walkSpeed = 4.5f;
    public float sprintSpeed = 7f;
    public float jumpHeight = 1.1f;
    public float gravity = -22f;
    public float climbSpeed = 3.2f;

    [Header("Bakış")]
    public float mouseSensitivity = 0.1f;

    [Header("Etkileşim")]
    public float interactRange = 3f;

    [Header("Geride kalma")]
    [Tooltip("Trenin arka ucundan bu kadar geride kalırsan kaybolursun.")]
    public float leftBehindDistance = 60f;

    static readonly Color[] PlayerColors =
    {
        new Color(0.85f, 0.30f, 0.25f),
        new Color(0.30f, 0.60f, 0.90f),
        new Color(0.95f, 0.80f, 0.30f),
        new Color(0.40f, 0.85f, 0.45f)
    };

    CharacterController cc;
    TrainRelativeSync netSync;
    float pitch;
    float verticalVelocity;
    bool lastGroundWasTrain = true;
    bool pendingSpawn;
    string notice;
    float noticeUntil;

    /// <summary>Ateşçi: elinde kürek dolusu kömür var mı (sunucu yazar).</summary>
    public readonly NetworkVariable<bool> CarryingCoal = new NetworkVariable<bool>();
    GameObject coalVisual;
    GameObject gunVisual;
    int seenMatchId;
    float recoil;
    float gunKick, gunBob, zoomT;
    /// <summary>Dürbünle nişan alıyor (görüş açısını GameSettings ezmesin).</summary>
    public bool Zooming { get; private set; }
    static readonly Vector3 AimPos = new Vector3(0f, -0.108f, 0.07f); // göz dürbünün arkasında

    /// <summary>Sisin içinde kaldı / geride kaldı ve Doktor yok: bir süre ölü.</summary>
    public readonly NetworkVariable<bool> IsDead = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    /// <summary>Animasyon için: E basılı tutup bir şeyle uğraşıyor.</summary>
    public readonly NetworkVariable<bool> IsWorking = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    /// <summary>Animasyon için: her yakın dövüş vuruşunda artar.</summary>
    public readonly NetworkVariable<int> PunchCount = new NetworkVariable<int>(0,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    /// <summary>Animasyon için: her atışta artar.</summary>
    public readonly NetworkVariable<int> ShootCount = new NetworkVariable<int>(0,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    /// <summary>Güvenli bölgede "hazırım" (H). Bot Makinist herkes hazır olunca kalkar.</summary>
    public readonly NetworkVariable<bool> IsReady = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    /// <summary>Yağma noktasında haritadan seçilen görev: -1 yok, -2 treni koru, 0.. bölge.</summary>
    public readonly NetworkVariable<int> Assign = new NetworkVariable<int>(LootAssign.None,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    /// <summary>Haritadan çağrılır: aynı yere tekrar basınca bırakır.</summary>
    public void SetAssign(int slot)
    {
        if (!IsOwner || LootAssign.CurrentLootStation == null) return;
        Assign.Value = Assign.Value == slot ? LootAssign.None : slot;
    }
    public float deadSeconds = 20f;
    float deadUntil;
    public float DeadSecondsLeft => IsDead.Value ? Mathf.Max(0f, deadUntil - Time.time) : 0f;

    public string InteractPrompt { get; private set; }
    public string CurrentNotice => Time.time < noticeUntil ? notice : "";
    public bool OnTrain => lastGroundWasTrain;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        netSync = GetComponent<TrainRelativeSync>();
    }

    public override void OnNetworkSpawn()
    {
        CharacterCollision.Register(GetComponent<CharacterController>());
        All.Add(this);

        var color = PlayerColors[(int)(OwnerClientId % (ulong)PlayerColors.Length)];
        foreach (var r in bodyRenderers)
            if (r != null && !(r is SkinnedMeshRenderer)) r.material.SetColor("_BaseColor", color);

        bool own = IsOwner;
        CreateCoalVisual(own);
        CarryingCoal.OnValueChanged += OnCarryingChanged;
        IsDead.OnValueChanged += OnDeadChanged;
        if (playerCamera != null) playerCamera.enabled = own;
        if (audioListener != null) audioListener.enabled = own;
        if (flashlight != null) flashlight.enabled = false;
        if (!own) return;

        Local = this;
        // Kendi gövdeni (vizör dahil) görme, sadece gölgen kalsın
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (coalVisual == null || r.gameObject != coalVisual)
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;

        if (playerCamera != null)
        {
            playerCamera.clearFlags = CameraClearFlags.SolidColor;
            playerCamera.backgroundColor = RenderSettings.fogColor;
        }

        pendingSpawn = true;
        LocalSpawned?.Invoke(this);
    }

    public override void OnNetworkDespawn()
    {
        CarryingCoal.OnValueChanged -= OnCarryingChanged;
        IsDead.OnValueChanged -= OnDeadChanged;
        All.Remove(this);
        if (Local == this)
        {
            Local = null;
            LocalDespawned?.Invoke(this);
        }
    }

    public override void OnDestroy()
    {
        All.Remove(this);
        base.OnDestroy();
    }

    void Update()
    {
        if (!IsSpawned || !IsOwner) return;

        if (pendingSpawn)
        {
            pendingSpawn = false;
            RespawnOnTrain();
        }

        CheckNewMatch();

        if (IsDead.Value)
        {
            UpdateDead();
            return;
        }

        bool blocked = GameUI.InputBlocked;
        UpdateReady(blocked);
        Look(blocked);
        Move(blocked);
        Interact(blocked);
        Flashlight(blocked);
        Gunner(blocked);
        CheckLeftBehind();
    }

    // ---------------- Bakış ----------------
    void Look(bool blocked)
    {
        if (blocked) return;
        var mouse = Mouse.current;
        if (mouse == null) return;
        Vector2 d = mouse.delta.ReadValue() * mouseSensitivity;
        transform.Rotate(0f, d.x, 0f);
        pitch = Mathf.Clamp(pitch - d.y, -85f, 85f);
        if (cameraRoot != null) cameraRoot.localEulerAngles = new Vector3(pitch, 0f, 0f);
    }

    // ---------------- Hareket ----------------
    void Move(bool blocked)
    {
        float dt = Time.deltaTime;
        Vector2 input = Vector2.zero;
        bool sprint = false, jump = false;

        var kb = Keyboard.current;
        if (!blocked && kb != null)
        {
            if (kb.wKey.isPressed) input.y += 1f;
            if (kb.sKey.isPressed) input.y -= 1f;
            if (kb.dKey.isPressed) input.x += 1f;
            if (kb.aKey.isPressed) input.x -= 1f;
            sprint = kb.leftShiftKey.isPressed;
            jump = kb.spaceKey.wasPressedThisFrame;
        }
        input = Vector2.ClampMagnitude(input, 1f);

        float speed = sprint ? sprintSpeed : walkSpeed;
        Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;
        bool grounded = cc.isGrounded;
        bool ladder = IsOnLadder();

        if (ladder && !(grounded && input.y <= 0f))
        {
            // Merdiven: W yukarı, S aşağı
            verticalVelocity = input.y * climbSpeed;
            move *= 0.5f;
            lastGroundWasTrain = true;
        }
        else
        {
            if (grounded)
            {
                if (verticalVelocity < 0f) verticalVelocity = -2f;
                UpdateGroundCarry();
                if (jump) verticalVelocity = Mathf.Sqrt(2f * jumpHeight * -gravity);
            }
            verticalVelocity += gravity * dt;
        }

        Vector3 velocity = move + Vector3.up * verticalVelocity;
        // Trendeysen (ya da trenden zıpladıysan / merdivendeysen) tren seni taşır; yerdeysen dünya sabit
        Vector3 carry = lastGroundWasTrain ? new Vector3(0f, 0f, TrainBody.DeltaZ) : Vector3.zero;
        if (carry.z != 0f)
        {
            // Trenin taşıması çarpışmasız uygulanır: tren ve her şey zaten aynı miktar ilerledi.
            // Eskiden cc.Move ile itiliyordu; hızlıyken (karede ~30 cm) kapı pervazına, duvar köşesine,
            // vagon arası geçişe sürtüp takılıyordun.
            cc.enabled = false;
            transform.position += carry;
            cc.enabled = true;
        }
        cc.Move(velocity * dt);
    }

    /// <summary>Trende değilsen dünya seni geriye sürükler.</summary>
    void UpdateGroundCarry()
    {
        Vector3 origin = transform.position + Vector3.up * (cc.radius + 0.1f);
        if (Physics.SphereCast(origin, cc.radius * 0.9f, Vector3.down, out var hit, 0.45f, ~0, QueryTriggerInteraction.Ignore))
        {
            // Başka bir oyuncunun üstündeysen önceki durumu koru
            if (hit.collider.GetComponentInParent<PlayerController>() == null)
                lastGroundWasTrain = TrainBody.IsTrainCollider(hit.collider);
        }
    }

    bool IsOnLadder()
    {
        Vector3 p = transform.position;
        var hits = Physics.OverlapCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.5f, cc.radius, ~0, QueryTriggerInteraction.Collide);
        foreach (var h in hits)
            if (h.isTrigger && h.GetComponent<Ladder>() != null) return true;
        return false;
    }

    // ---------------- Etkileşim ----------------
    void Interact(bool blocked)
    {
        InteractPrompt = null;
        bool working = false;
        try
        {
        if (blocked || playerCamera == null) return;

        var kb = Keyboard.current;
        var it = FindInteractTarget(kb != null && kb.eKey.isPressed);
        stickyTarget = it;
        if (it != null)
        {
            InteractPrompt = it.GetPrompt(this);
            if (kb != null && kb.eKey.wasPressedThisFrame) it.Interact(this);
            if (kb != null && kb.qKey.wasPressedThisFrame) it.InteractSecondary(this);
            if (kb != null && kb.eKey.isPressed) { it.InteractHold(this); working = true; }
        }
        }
        finally
        {
            if (IsSpawned && IsOwner && IsWorking.Value != working) IsWorking.Value = working;
        }
    }

    Interactable stickyTarget;
    static readonly Collider[] nearBuf = new Collider[48];

    /// <summary>
    /// Bakılan etkileşim nesnesi. Önce tam nişangahın altındakine bakar; tutturamazsa
    /// nişangaha yakın açıdaki (görüş hattı açık) en yakın nesneyi seçer (nişan yardımı).
    /// E basılı tutulurken hedef kolay kolay kaçmaz (sandık açma / tamir).
    /// </summary>
    Interactable FindInteractTarget(bool holding)
    {
        var cam = playerCamera.transform;
        Vector3 origin = cam.position, fwd = cam.forward;

        // 1) Tam nişan
        var hits = Physics.RaycastAll(new Ray(origin, fwd), interactRange, ~0, QueryTriggerInteraction.Collide);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            if (hit.collider.GetComponent<Ladder>() != null) continue;
            var direct = hit.collider.GetComponentInParent<Interactable>();
            if (direct != null && direct.enabled) return direct;
            if (!hit.collider.isTrigger && !HiddenBlocker(hit.collider)) break; // ilk (görünen) katı nesnede dur
        }

        // 2) Basılı tutarken hedefe yapış
        if (holding && stickyTarget != null && stickyTarget.enabled && InCone(stickyTarget, origin, fwd, 40f, interactRange + 0.8f))
            return stickyTarget;

        // 2b) Yakınlık: kömürlük / ocak gibi büyük şeylerin yanındayken ona bakıyorsan, her yerinden seçilir
        Interactable near = null;
        float nearScore = float.MaxValue;
        foreach (var px in Interactable.Proximity)
        {
            if (px == null || !px.enabled) continue;
            var col = px.GetComponent<Collider>();
            Vector3 closest = col != null ? col.ClosestPoint(origin) : px.transform.position;
            Vector3 center = col != null ? col.bounds.center : px.transform.position;
            Vector3 flat = closest - origin; flat.y = 0f;
            if (flat.magnitude > px.ProximityRadius) continue;
            // bakış yönü nesnenin herhangi bir yerine (en yakın nokta ya da merkez) yakın mı
            float ang = Mathf.Min(Vector3.Angle(fwd, closest - origin), Vector3.Angle(fwd, center - origin));
            if (ang > 55f) continue;
            if (ang < nearScore) { nearScore = ang; near = px; }
        }

        // 3) Nişan yardımı: yakındaki nesnelerden açıca en yakını
        Interactable best = null;
        float bestScore = float.MaxValue;
        int n = Physics.OverlapSphereNonAlloc(origin, interactRange + 0.4f, nearBuf, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var it = nearBuf[i].GetComponentInParent<Interactable>();
            if (it == null || !it.enabled || it == best) continue;
            Vector3 c = nearBuf[i].bounds.center;
            Vector3 to = c - origin;
            float dist = to.magnitude;
            if (dist < 0.05f) continue;
            float ang = Vector3.Angle(fwd, to);
            float limit = Mathf.Max(Mathf.Lerp(26f, 13f, Mathf.Clamp01(dist / interactRange)), it.AssistAngle);
            if (ang > limit) continue;
            // arada duvar var mı?
            if (Physics.Raycast(origin, to / dist, out var block, dist, ~0, QueryTriggerInteraction.Ignore)
                && block.distance < dist - 0.25f && block.collider.GetComponentInParent<Interactable>() != it
                && !HiddenBlocker(block.collider))
                continue;
            float score = ang + dist * 2f;
            if (score < bestScore) { bestScore = score; best = it; }
        }
        // Nişan yardımı bir şey bulduysa ve yakınlık hedefinden daha iyi hizadaysa onu, yoksa yakınlık hedefini seç
        if (best != null && (near == null || bestScore < nearScore)) return best;
        return near != null ? near : best;
    }

    /// <summary>
    /// Görüntüsü modele devredilmiş eski kutu (renderer kapalı, çarpışması duruyor): nişanı engellemesin.
    /// Lokomotif modeli gelince kazan gövdesinin görünmez çarpışması kömür kutusunu kapatıyordu.
    /// </summary>
    static bool HiddenBlocker(Collider c)
    {
        var r = c.GetComponent<Renderer>();
        return r != null && !r.enabled;
    }

    bool InCone(Interactable it, Vector3 origin, Vector3 fwd, float maxAngle, float maxDist)
    {
        var col = it.GetComponentInChildren<Collider>();
        Vector3 c = col != null ? col.bounds.center : it.transform.position;
        Vector3 to = c - origin;
        return to.magnitude < maxDist && Vector3.Angle(fwd, to) < maxAngle;
    }

    void UpdateReady(bool blocked)
    {
        // Yağma noktasından ayrılınca görev sıfırlanır
        if (Assign.Value != LootAssign.None && LootAssign.CurrentLootStation == null) Assign.Value = LootAssign.None;

        bool safe = TrainController.AtSafeZone;
        if (!safe) { if (IsReady.Value) IsReady.Value = false; return; }
        var kb = Keyboard.current;
        if (!blocked && kb != null && kb.hKey.wasPressedThisFrame) IsReady.Value = !IsReady.Value;
    }

    void Flashlight(bool blocked)
    {
        if (blocked || flashlight == null) return;
        var kb = Keyboard.current;
        if (kb != null && kb.fKey.wasPressedThisFrame) flashlight.enabled = !flashlight.enabled;
    }

    // ---------------- Geride kalma / yeniden doğma ----------------
    void CheckLeftBehind()
    {
        var tb = TrainBody.Instance;
        if (tb == null) return;
        Vector3 p = transform.position;
        bool lost = p.y < -15f
                    || p.z - tb.transform.position.z < tb.rearZ - leftBehindDistance
                    || p.z - tb.transform.position.z > tb.frontZ + 300f
                    || Mathf.Abs(p.x) > 200f;
        bool inFog = false;
        var fog = FogSystem.Instance;
        if (!lost && fog != null && RoleManager.IsPlaying && !RoleManager.IsAboard(p) && p.z < fog.WorldZ)
            inFog = true;

        if (lost || inFog)
        {
            if (Supplies.BonusActive(WagonType.Doktor))
            {
                RespawnOnTrain();
                ShowNotice(inFog ? "Sis seni yuttu... Doktor vagonu seni kurtardı!" : "Geride kaldın! Doktor vagonu seni geri getirdi.");
            }
            else Die(inFog ? "Sisin içinde kaldın." : "Geride kaldın.");
        }
    }

    // ---------------- Ölüm (Doktor vagonu yoksa) ----------------
    void Die(string reason)
    {
        IsDead.Value = true;
        deadUntil = Time.time + deadSeconds;
        ShowNotice(reason + $" Doktor yok — {deadSeconds:0} sn sonra trende doğacaksın.", 5f);

        // Seyirci kamerası: trenin arkasından yukarıdan bak
        var tb = TrainBody.Instance;
        Vector3 spot = new Vector3(9f, 14f, tb != null ? tb.RearWorldZ - 18f : -60f);
        cc.enabled = false;
        transform.SetPositionAndRotation(spot, Quaternion.LookRotation(new Vector3(-0.3f, 0f, 1f)));
        if (netSync != null) netSync.Teleport(spot, transform.rotation);
        pitch = 30f;
        if (cameraRoot != null) cameraRoot.localEulerAngles = new Vector3(pitch, 0f, 0f);
        verticalVelocity = 0f;
        InteractPrompt = null;
    }

    void UpdateDead()
    {
        InteractPrompt = null;
        // seyirci kamerası trenle birlikte gider
        transform.position += new Vector3(0f, 0f, TrainBody.DeltaZ);
        if (Time.time >= deadUntil || (RoleManager.Instance != null && !RoleManager.IsPlaying))
        {
            RespawnOnTrain();
            ShowNotice("Trende yeniden doğdun.");
        }
    }

    void OnDeadChanged(bool _, bool dead)
    {
        foreach (var r in bodyRenderers)
            if (r != null) r.enabled = !dead;
    }

    public void RespawnOnTrain()
    {
        Vector3 pos;
        Quaternion rot;
        var tb = TrainBody.Instance;
        if (tb != null) pos = tb.GetSpawn((int)OwnerClientId, out rot);
        else { pos = new Vector3(0f, 2f, 0f); rot = Quaternion.identity; }

        if (IsOwner && IsDead.Value) IsDead.Value = false;
        cc.enabled = false;
        transform.SetPositionAndRotation(pos, rot);
        if (netSync != null) netSync.Teleport(pos, rot);
        cc.enabled = true;

        verticalVelocity = 0f;
        lastGroundWasTrain = true;
        pitch = 0f;
    }

    // ---------------- Nişancı ----------------
    void Gunner(bool blocked)
    {
        bool isGunner = RoleManager.IsPlaying && RoleManager.LocalRole == PlayerRole.Nisanci;
        if (isGunner && gunVisual == null) CreateGunVisual();
        if (gunVisual != null && gunVisual.activeSelf != isGunner) gunVisual.SetActive(isGunner);

        // Dürbün: sağ tık basılıyken yakınlaş (sadece Dürbün geliştirmesi varsa)
        var mouseZ = Mouse.current;
        bool wantZoom = isGunner && !blocked && !IsDead.Value && Supplies.Has(UpgradeType.Durbun)
                        && mouseZ != null && mouseZ.rightButton.isPressed;
        zoomT = Mathf.MoveTowards(zoomT, wantZoom ? 1f : 0f, Time.deltaTime * 6f);
        Zooming = zoomT > 0.001f;
        if (Zooming && playerCamera != null)
            playerCamera.fieldOfView = Mathf.Lerp(GameSettings.Fov, 26f, zoomT * zoomT * (3f - 2f * zoomT));

        // Tüfek: atışta geri teper, yürürken hafif sallanır
        if (gunVisual != null && gunVisual.activeSelf)
        {
            gunKick = Mathf.MoveTowards(gunKick, 0f, Time.deltaTime * 6f);
            float k = gunKick * gunKick;
            float speed = cc != null ? new Vector2(cc.velocity.x, cc.velocity.z - (lastGroundWasTrain ? TrainController.CurrentSpeed : 0f)).magnitude : 0f; // trenin hızı sayılmaz
            gunBob += Time.deltaTime * Mathf.Clamp(speed, 0f, 8f) * 1.6f;
            float bobAmt = Mathf.Clamp01(speed / 5f);
            Vector3 bob = new Vector3(Mathf.Sin(gunBob) * 0.008f, Mathf.Abs(Mathf.Cos(gunBob)) * 0.01f, 0f) * bobAmt;
            gunVisual.transform.localPosition = Vector3.Lerp(rifleViewPos, AimPos, zoomT) + bob * (1f - zoomT) + new Vector3(0f, 0.012f, -0.075f) * k;
            gunVisual.transform.localRotation = Quaternion.Euler(rifleViewEuler + new Vector3(-10f * k, 0f, 2f * k));
        }

        if (recoil > 0f)
        {
            float r = Mathf.Min(recoil, 12f * Time.deltaTime);
            recoil -= r;
            pitch = Mathf.Clamp(pitch + r * 0.5f, -85f, 85f); // geri toparlan
            if (cameraRoot != null) cameraRoot.localEulerAngles = new Vector3(pitch, 0f, 0f);
        }

        if (blocked || playerCamera == null || !RoleManager.IsPlaying) return;
        var a = Armory.Instance;
        if (a == null) return;

        var mouse = Mouse.current;
        var kb = Keyboard.current;

        if (!isGunner)
        {
            // Herkes: yakın dövüş (kürek / levye)
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                var ct = playerCamera.transform;
                a.MeleeRpc(TrainBody.ToLocal(ct.position), ct.forward);
                PunchCount.Value++;
                pitch = Mathf.Clamp(pitch + 2f, -85f, 85f);
                if (cameraRoot != null) cameraRoot.localEulerAngles = new Vector3(pitch, 0f, 0f);
            }
            return;
        }

        if (kb != null && kb.gKey.wasPressedThisFrame && a.Flares.Value > 0)
        {
            var ct = playerCamera.transform;
            a.FlareRpc(TrainBody.ToLocal(ct.position), ct.forward);
        }
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && a.Mag.Value > 0 && !a.Reloading)
        {
            var t = playerCamera.transform;
            a.FireRpc(TrainBody.ToLocal(t.position), t.forward);
            ShootCount.Value++;
            bool brake = Supplies.Has(UpgradeType.NamluFreni); // namlu freni: az teper
            gunKick = brake ? 0.6f : 1f;
            pitch = Mathf.Clamp(pitch - (brake ? 0.8f : 1.5f), -85f, 85f);
            recoil += brake ? 0.8f : 1.5f;
            if (cameraRoot != null) cameraRoot.localEulerAngles = new Vector3(pitch, 0f, 0f);
        }
        if (kb != null && kb.rKey.wasPressedThisFrame) a.ReloadRpc();
    }

    void CreateGunVisual()
    {
        if (rifleModel != null)
        {
            gunVisual = Instantiate(rifleModel, playerCamera.transform, false);
            gunVisual.name = "Rifle_View";
            if (gunVisual.GetComponent<RifleParts>() == null) gunVisual.AddComponent<RifleParts>();
            gunVisual.transform.localPosition = rifleViewPos;
            gunVisual.transform.localRotation = Quaternion.Euler(rifleViewEuler);
            foreach (var c in gunVisual.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in gunVisual.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            if (playerCamera.nearClipPlane > 0.03f) playerCamera.nearClipPlane = 0.03f;
            return;
        }
        gunVisual = new GameObject("Rifle");
        gunVisual.transform.SetParent(playerCamera.transform, false);
        gunVisual.transform.localPosition = new Vector3(0.22f, -0.22f, 0.45f);
        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(gunVisual.transform, false);
        body.transform.localScale = new Vector3(0.07f, 0.09f, 0.45f);
        body.GetComponent<Renderer>().material.SetColor("_BaseColor", new Color(0.25f, 0.17f, 0.1f));
        var barrel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(barrel.GetComponent<Collider>());
        barrel.transform.SetParent(gunVisual.transform, false);
        barrel.transform.localPosition = new Vector3(0f, 0.03f, 0.38f);
        barrel.transform.localScale = new Vector3(0.035f, 0.035f, 0.4f);
        barrel.GetComponent<Renderer>().material.SetColor("_BaseColor", new Color(0.1f, 0.1f, 0.11f));
        foreach (var r in gunVisual.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
    }

    /// <summary>Host maçı yeniden başlattıysa trene geri dön.</summary>
    void CheckNewMatch()
    {
        var rm = RoleManager.Instance;
        if (rm == null || RoleManager.MatchNumber == seenMatchId) return;
        bool restarted = seenMatchId != 0;
        seenMatchId = RoleManager.MatchNumber;
        if (restarted) RespawnOnTrain();
    }

    /// <summary>Sunucuda: istemci kimliğinden oyuncuyu bul.</summary>
    public static PlayerController FindByClient(ulong clientId)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsServer) return null;
        if (!nm.ConnectedClients.TryGetValue(clientId, out var client) || client.PlayerObject == null) return null;
        return client.PlayerObject.GetComponent<PlayerController>();
    }

    void CreateCoalVisual(bool own)
    {
        if (coalModel != null)
        {
            if (own && playerCamera != null)
            {
                // birinci şahısta sağ altta kova
                coalVisual = Instantiate(coalModel, playerCamera.transform, false);
                coalVisual.transform.localPosition = new Vector3(0.24f, -0.36f, 0.55f);
                coalVisual.transform.localRotation = Quaternion.Euler(8f, -25f, 0f);
                foreach (var rr in coalVisual.GetComponentsInChildren<Renderer>(true)) rr.shadowCastingMode = ShadowCastingMode.Off;
            }
            else
            {
                // başkaları: iki elin arasında, animasyonla birlikte
                coalVisual = Instantiate(coalModel, transform, false);
                coalVisual.transform.localPosition = new Vector3(0f, 1.0f, 0.42f);
                coalVisual.AddComponent<CarryAnchor>();
            }
            coalVisual.name = "CoalLoad";
            foreach (var c in coalVisual.GetComponentsInChildren<Collider>(true)) Destroy(c);
            coalVisual.SetActive(CarryingCoal.Value);
            return;
        }
        coalVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        coalVisual.name = "CoalLoad";
        Destroy(coalVisual.GetComponent<Collider>());
        var r = coalVisual.GetComponent<Renderer>();
        r.material.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f));
        if (own && playerCamera != null)
        {
            // birinci şahısta sağ altta görünür
            coalVisual.transform.SetParent(playerCamera.transform, false);
            coalVisual.transform.localPosition = new Vector3(0.28f, -0.32f, 0.55f);
            coalVisual.transform.localScale = new Vector3(0.25f, 0.1f, 0.35f);
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
        else
        {
            coalVisual.transform.SetParent(transform, false);
            coalVisual.transform.localPosition = new Vector3(0.3f, 1.1f, 0.35f);
            coalVisual.transform.localScale = new Vector3(0.25f, 0.1f, 0.35f);
        }
        coalVisual.SetActive(CarryingCoal.Value);
    }

    void OnCarryingChanged(bool _, bool now)
    {
        if (coalVisual != null) coalVisual.SetActive(now);
    }

    public void ShowNotice(string text, float seconds = 3.5f)
    {
        notice = text;
        noticeUntil = Time.time + seconds;
    }
}
