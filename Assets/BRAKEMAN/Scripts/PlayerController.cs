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
    [Tooltip("Birinci şahıs eller (merdivende görünür). Builder doldurur (Art/Models/Weapons/FP_Hand).")]
    public GameObject handModel;
    [Tooltip("Yakın dövüş aletleri (Art/Models/Weapons/Melee_*). Builder doldurur.")]
    public GameObject shovelModel, wrenchModel, crowbarModel, bayonetModel;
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
    /// <summary>X: aleti kılıfına koydu (yumrukla vurur).</summary>
    public readonly NetworkVariable<bool> Holstered = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    /// <summary>Nişancı: elindeki silah (1 tüfek, 2 bıçak/süngü).</summary>
    public readonly NetworkVariable<bool> KnifeOut = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    /// <summary>Nişancı: süngü tüfeğe takılı (B).</summary>
    public readonly NetworkVariable<bool> BayonetOn = new NetworkVariable<bool>(false,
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
        if (handL != null) Destroy(handL);   // eller sahnede (kameraya bağlı değil)
        if (handR != null) Destroy(handR);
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
        MeleeUpdate(blocked);
        UpdateStamina();
        CheckLeftBehind();
    }

    // ---------------- Yakındaki karakterin içinden bakma ----------------
    // Oyuncu/botlar birbirinin içinden geçebiliyor (dar koridorda takılmasın diye); kamera birinin
    // kafasının içine girince ekran turuncu üçgenlerle doluyordu. Kameraya çok yakın karakter gizlenir.
    readonly Dictionary<CharacterController, Renderer[]> nearRends = new Dictionary<CharacterController, Renderer[]>();
    readonly HashSet<CharacterController> hiddenNear = new HashSet<CharacterController>();

    void LateUpdate()
    {
        if (!IsSpawned || !IsOwner || playerCamera == null) return;
        UpdateHands();   // tren hareketinden sonra: eller basamakta titremesin
        Vector3 cam = playerCamera.transform.position;
        foreach (var other in CharacterCollision.All)
        {
            if (other == null || other == cc) continue;
            Vector3 o = other.transform.position;
            Vector2 flat = new Vector2(cam.x - o.x, cam.z - o.z);
            bool inside = flat.magnitude < other.radius + 0.32f && cam.y > o.y - 0.2f && cam.y < o.y + other.height + 0.5f;
            bool was = hiddenNear.Contains(other);
            if (inside == was) continue;
            if (!nearRends.TryGetValue(other, out var rs) || rs == null)
                nearRends[other] = rs = other.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rs) if (r != null) r.forceRenderingOff = inside;
            if (inside) hiddenNear.Add(other); else hiddenNear.Remove(other);
        }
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
            sprint = kb.leftShiftKey.isPressed && !exhausted && stamina > 1f;
            jump = kb.spaceKey.wasPressedThisFrame;
        }
        input = Vector2.ClampMagnitude(input, 1f);
        sprinting = sprint && input.sqrMagnitude > 0.01f;

        float speed = sprint ? sprintSpeed : walkSpeed;
        Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;
        bool grounded = cc.isGrounded;

        // Merdivenin tepesinde çatıya çıkış / çatıdan merdivene iniş: kısa, çarpışmasız geçiş
        if (mantleT < 1f)
        {
            mantleT = Mathf.Min(1f, mantleT + dt / 0.45f);
            mantleFrom.z += TrainBody.DeltaZ; mantleTo.z += TrainBody.DeltaZ;
            float e = mantleT * mantleT * (3f - 2f * mantleT);
            Vector3 mp = Vector3.Lerp(mantleFrom, mantleTo, e);
            mp.y = Mathf.Lerp(mantleFrom.y, mantleTo.y, Mathf.Clamp01(e * 1.6f)) + Mathf.Sin(e * Mathf.PI) * 0.12f;
            cc.enabled = false;
            transform.position = mp;
            cc.enabled = true;
            verticalVelocity = 0f;
            lastGroundWasTrain = true;
            climbingNow = mantleUp;
            SetClimbing(climbingNow);
            return;
        }

        var lad = Time.time < ladderIgnoreUntil ? null : LadderAt();   // çatıya yeni çıktıysan bir an merdiveni yok say
        bool ladder = lad != null;
        if (lad != null) currentLadder = lad;
        climbingNow = false;
        if (ladder)
        {
            Vector3 lp = lad.transform.position;
            Vector3 exit = lad.TopExit;
            float top = exit.y - 0.05f;          // bu merdivenin çatısı (kabin çatısı daha yüksek)
            Vector3 p0 = transform.position;
            // çatıdan merdivene doğru yürüyorsa aşağı in
            if (grounded && p0.y > top - 0.3f && Vector3.Dot(move, Vector3.back) > 0.5f)
            {
                StartMantle(new Vector3(lp.x, top - 0.75f, lp.z - 0.45f), false);
                ladderIgnoreUntil = 0f;
                return;
            }
            if (!(grounded && input.y <= 0f) && p0.y < top + 0.2f)
            {
                // Merdiven: W yukarı, S aşağı. Merdivenin önünde dur (çatı saçağına takılma)
                climbingNow = true;
                verticalVelocity = input.y * climbSpeed;
                Vector3 hold = new Vector3(lp.x, p0.y, lp.z - 0.45f);
                move = Vector3.ClampMagnitude((hold - p0) * 8f, 2.5f);
                lastGroundWasTrain = true;
                // tepeye geldin: çatıya çık
                if (input.y > 0f && p0.y > top - 0.35f)
                {
                    StartMantle(exit, true);
                    ladderIgnoreUntil = Time.time + 1.2f;
                    return;
                }
            }
        }
        SetClimbing(climbingNow);

        if (!climbingNow)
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

    Ladder LadderAt()
    {
        Vector3 p = transform.position;
        var hits = Physics.OverlapCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.5f, cc.radius, ~0, QueryTriggerInteraction.Collide);
        foreach (var h in hits)
            if (h.isTrigger) { var l = h.GetComponent<Ladder>(); if (l != null) return l; }
        return null;
    }

    // ---------------- Merdiven: tırmanma durumu + çatıya çıkış ----------------
    /// <summary>Merdivende tırmanıyor (animasyon + eller için, herkes görür).</summary>
    public readonly NetworkVariable<bool> Climbing = new NetworkVariable<bool>(false,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    public bool ClimbingLocal => climbingNow;
    bool climbingNow, mantleUp;
    float ladderIgnoreUntil;
    float mantleT = 1f;
    Vector3 mantleFrom, mantleTo;

    GameObject handL, handR;
    bool handsFresh;
    Ladder currentLadder;

    /// <summary>
    /// Birinci şahısta merdivene tutunan iki el. Eller havada sallanmaz: merdivenin basamaklarını
    /// tutar (dünyada sabit). Tırmandıkça sırayla bir üst basamağa geçer; çatıya çıkarken çatı kenarına
    /// bastırır, çıkınca kaybolur ve silah geri gelir.
    /// </summary>
    void UpdateHands()
    {
        if (handModel == null) return;
        bool mantling = mantleT < 1f;
        bool on = (climbingNow || mantling) && currentLadder != null && !IsDead.Value;
        if (handL == null && on)
        {
            handL = Instantiate(handModel); handL.name = "Hand_L";
            handR = Instantiate(handModel); handR.name = "Hand_R";
            handL.transform.localScale = new Vector3(-1f, 1f, 1f);       // sol el = aynalanmış sağ el
            foreach (var g in new[] { handL, handR })
            {
                foreach (var c in g.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            handsFresh = true;
        }
        if (handL == null) return;
        if (handL.activeSelf != on) { handL.SetActive(on); handR.SetActive(on); handsFresh = true; }
        if (!on) return;

        var lt = currentLadder.transform;
        Vector3 fwd = lt.forward, up = Vector3.up;
        Quaternion grip = Quaternion.LookRotation(fwd, up) * Quaternion.Euler(-20f, 0f, 0f);  // parmaklar basamağa doğru
        Vector3 tL, tR;
        Quaternion rL = grip, rR = grip;
        if (mantling && mantleUp)
        {
            // çatı kenarına bastır (çatının üstünde, merdivenin hemen önü)
            float roof = currentLadder.RoofY;
            tL = lt.TransformPoint(-0.2f, 0f, 0.05f); tL.y = roof + 0.03f;
            tR = lt.TransformPoint(0.2f, 0f, 0.05f); tR.y = roof + 0.03f;
            rL = rR = Quaternion.LookRotation(fwd, up) * Quaternion.Euler(70f, 0f, 0f); // avuç aşağı
        }
        else
        {
            // göz hizasındaki basamaklar: sol el çift, sağ el tek basamak (sırayla geçer)
            float baseY = lt.position.y + 1.5f;            // ilk basamak (merdiven modeli ile aynı)
            float eye = playerCamera.transform.position.y - 0.05f;
            int k = Mathf.Max(0, Mathf.RoundToInt((eye - baseY) / 0.35f));
            int kl = k % 2 == 0 ? k : k - 1, kr = k % 2 == 1 ? k : k + 1;
            if (kl < 0) kl = 0;
            float roof = currentLadder.RoofY;
            float yl = Mathf.Min(baseY + kl * 0.35f, roof - 0.1f), yr = Mathf.Min(baseY + kr * 0.35f, roof - 0.1f);
            float zr = -0.12f - 0.1f;                       // basamağın önü (bilek)
            tL = lt.TransformPoint(-0.17f, 0f, zr); tL.y = yl - 0.02f;
            tR = lt.TransformPoint(0.17f, 0f, zr); tR.y = yr - 0.02f;
        }
        if (handsFresh)
        {
            handL.transform.SetPositionAndRotation(tL, rL);
            handR.transform.SetPositionAndRotation(tR, rR);
            handsFresh = false;
            return;
        }
        float sp = 5f * Time.deltaTime;                     // bir basamaktan ötekine hızlı ama süzülmeden
        Vector3 ride = new Vector3(0f, 0f, TrainBody.DeltaZ); // tren ilerledi: eller de onunla
        handL.transform.position = Vector3.MoveTowards(handL.transform.position + ride, tL, sp);
        handR.transform.position = Vector3.MoveTowards(handR.transform.position + ride, tR, sp);
        handL.transform.rotation = Quaternion.RotateTowards(handL.transform.rotation, rL, 400f * Time.deltaTime);
        handR.transform.rotation = Quaternion.RotateTowards(handR.transform.rotation, rR, 400f * Time.deltaTime);
    }

    void StartMantle(Vector3 to, bool up)
    {
        mantleFrom = transform.position;
        mantleTo = to;
        mantleT = 0f;
        mantleUp = up;
    }

    void SetClimbing(bool on)
    {
        if (IsSpawned && IsOwner && Climbing.Value != on) Climbing.Value = on;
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
        bool rifleOut = isGunner && !KnifeOut.Value && !climbingNow;   // merdivende eller boş
        if (gunVisual != null && gunVisual.activeSelf != rifleOut) gunVisual.SetActive(rifleOut);

        // Dürbün: sağ tık basılıyken yakınlaş (sadece Dürbün geliştirmesi varsa)
        var mouseZ = Mouse.current;
        bool wantZoom = rifleOut && !blocked && !IsDead.Value && Supplies.Has(UpgradeType.Durbun)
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

        if (!isGunner || KnifeOut.Value || climbingNow) return; // yakın dövüş / bıçak: MeleeUpdate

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

    // ---------------- Dayanıklılık (stamina) + yakın dövüş ----------------
    float stamina = -1f, staminaRegenAt, nextSwing, swingT = 1f, swingDur = 0.3f, swingPower = 1f, bayonetBusy;
    bool exhausted, sprinting;
    MeleeKind swingKind;
    GameObject meleeView, knifeView, gunBayonet;
    MeleeKind meleeViewKind = (MeleeKind)255;

    public float StaminaMax => MeleeStats.MaxStamina(RoleManager.IsPlaying ? RoleManager.LocalRole : PlayerRole.None);
    public float Stamina01 => stamina < 0f ? 1f : Mathf.Clamp01(stamina / StaminaMax);
    public bool Exhausted => exhausted;
    public MeleeKind CurrentMelee { get; private set; }
    /// <summary>Ekranda gösterilecek alet adı + tuşu.</summary>
    public string MeleeLabel
    {
        get
        {
            bool g = RoleManager.IsPlaying && RoleManager.LocalRole == PlayerRole.Nisanci;
            if (!g) return MeleeStats.Of(CurrentMelee).name + "  ·  SOL TIK";
            if (KnifeOut.Value) return "Bıçak (süngü)  ·  SOL TIK  ·  1 tüfek";
            return (BayonetOn.Value ? "Tüfekte süngü  ·  V" : "Dipçik  ·  V  ·  B süngü tak") + "  ·  2 bıçak";
        }
    }

    void UpdateStamina()
    {
        float max = StaminaMax, dt = Time.deltaTime;
        if (stamina < 0f) stamina = max;
        stamina = Mathf.Min(stamina, max);
        if (sprinting)
        {
            stamina -= 14f * dt;
            staminaRegenAt = Time.time + 0.6f;
            if (stamina <= 0f) { stamina = 0f; exhausted = true; }
        }
        else if (Time.time >= staminaRegenAt)
            stamina = Mathf.Min(max, stamina + (exhausted ? 15f : 24f) * dt);
        if (exhausted && stamina >= max * 0.3f) exhausted = false;
    }

    void MeleeUpdate(bool blocked)
    {
        var role = RoleManager.IsPlaying ? RoleManager.LocalRole : PlayerRole.None;
        bool gunner = role == PlayerRole.Nisanci;
        var kb = Keyboard.current;
        var mouse = Mouse.current;

        if (!blocked && kb != null && RoleManager.IsPlaying)
        {
            if (!gunner && kb.xKey.wasPressedThisFrame)
            {
                Holstered.Value = !Holstered.Value;
                ShowNotice(Holstered.Value ? "Aleti kılıfına koydun — yumrukla vurursun (X)" : MeleeStats.Of(MeleeStats.ForRole(role)).name + " elinde (X)", 1.8f);
            }
            if (gunner && kb.digit1Key.wasPressedThisFrame && KnifeOut.Value) KnifeOut.Value = false;
            if (gunner && kb.digit2Key.wasPressedThisFrame && !KnifeOut.Value)
            {
                KnifeOut.Value = true;
                if (BayonetOn.Value) { BayonetOn.Value = false; ShowNotice("Süngüyü tüfekten söktün — bıçak elinde (sol tık)", 1.8f); }
            }
            if (gunner && kb.bKey.wasPressedThisFrame && Time.time > bayonetBusy)
            {
                BayonetOn.Value = !BayonetOn.Value;
                if (BayonetOn.Value) KnifeOut.Value = false;   // süngü tek: takınca elden gider
                bayonetBusy = Time.time + 0.8f;
                ShowNotice(BayonetOn.Value ? "Süngü tüfeğe takıldı — V ile dürt" : "Süngü çıkarıldı — 2 ile bıçak olarak kullan", 1.8f);
            }
        }

        MeleeKind kind = gunner ? (KnifeOut.Value ? MeleeKind.Sungu : BayonetOn.Value ? MeleeKind.SunguTufek : MeleeKind.Yumruk)
                       : (Holstered.Value || CarryingCoal.Value) ? MeleeKind.Yumruk : MeleeStats.ForRole(role);
        CurrentMelee = kind;
        UpdateMeleeView(kind, gunner);

        if (blocked || playerCamera == null || IsDead.Value || !RoleManager.IsPlaying || climbingNow) return;
        var a = Armory.Instance;
        if (a == null) return;
        // Nişancı: tüfek elindeyken V (süngü takılıysa dürt, değilse dipçik); bıçak elindeyken sol tık
        bool attack = gunner && !KnifeOut.Value ? kb != null && kb.vKey.wasPressedThisFrame
                                                : mouse != null && mouse.leftButton.wasPressedThisFrame;
        if (!attack || Time.time < nextSwing) return;

        var st = MeleeStats.Of(kind);
        float power = MeleeStats.Power(stamina, StaminaMax, st.staminaCost);
        stamina = Mathf.Max(0f, stamina - st.staminaCost);
        staminaRegenAt = Time.time + 0.9f;
        if (stamina <= 0.01f) exhausted = true;
        nextSwing = Time.time + st.cooldown * (power < 0.99f ? 1.4f : 1f);   // yorgunken yavaş

        var ct = playerCamera.transform;
        a.MeleeRpc(TrainBody.ToLocal(ct.position), ct.forward, (byte)kind, power);
        PunchCount.Value++;
        swingT = 0f;
        swingKind = kind;
        swingPower = power;
        swingDur = Mathf.Clamp(st.cooldown * 0.55f, 0.22f, 0.5f) / Mathf.Lerp(0.75f, 1f, power);
        float kick = (kind == MeleeKind.Anahtar || kind == MeleeKind.Kurek ? 3f : 1.8f) * power;
        pitch = Mathf.Clamp(pitch + kick, -85f, 85f);
        if (cameraRoot != null) cameraRoot.localEulerAngles = new Vector3(pitch, 0f, 0f);
    }

    GameObject MeleeModelFor(MeleeKind k)
    {
        switch (k)
        {
            case MeleeKind.Kurek: return shovelModel;
            case MeleeKind.Anahtar: return wrenchModel;
            case MeleeKind.Levye: return crowbarModel;
            default: return null;
        }
    }

    GameObject ViewInstance(GameObject model, string name)
    {
        var g = Instantiate(model, playerCamera.transform, false);
        g.name = name;
        foreach (var c in g.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
        if (playerCamera.nearClipPlane > 0.03f) playerCamera.nearClipPlane = 0.03f;
        return g;
    }

    /// <summary>Savuruş eğrisi: geri çek (eksi), vur (1), dön (0).</summary>
    static float SwingCurve(float t)
    {
        if (t >= 1f) return 0f;
        if (t < 0.25f) return -0.35f * (t / 0.25f);
        if (t < 0.5f) { float u = (t - 0.25f) / 0.25f; return Mathf.Lerp(-0.35f, 1f, u * u * (3f - 2f * u)); }
        float v = (t - 0.5f) / 0.5f; return Mathf.Lerp(1f, 0f, v * v * (3f - 2f * v));
    }

    void UpdateMeleeView(MeleeKind kind, bool gunner)
    {
        if (playerCamera == null) return;
        swingT = Mathf.Min(1f, swingT + Time.deltaTime / Mathf.Max(0.05f, swingDur));
        float s = SwingCurve(swingT);

        // --- elde alet (Nişancı olmayanlar) ---
        var model = gunner ? null : MeleeModelFor(kind);
        if (meleeViewKind != kind || (meleeView == null) != (model == null))
        {
            if (meleeView != null) Destroy(meleeView);
            meleeView = model != null ? ViewInstance(model, "Melee_View") : null;
            meleeViewKind = kind;
        }
        if (meleeView != null)
        {
            bool show = !IsDead.Value && RoleManager.IsPlaying && !climbingNow;
            if (meleeView.activeSelf != show) meleeView.SetActive(show);
            Vector3 p0, p1, e0, e1;
            switch (kind)
            {
                case MeleeKind.Kurek:   p0 = new Vector3(0.30f, -0.40f, 0.42f); e0 = new Vector3(-38f, -18f, -12f); p1 = new Vector3(0.05f, -0.30f, 0.6f);  e1 = new Vector3(35f, 30f, -55f); break;
                case MeleeKind.Anahtar: p0 = new Vector3(0.26f, -0.30f, 0.42f); e0 = new Vector3(-62f, -12f, 0f);   p1 = new Vector3(0.12f, -0.26f, 0.55f); e1 = new Vector3(30f, 8f, 0f);     break;
                default:                p0 = new Vector3(0.24f, -0.32f, 0.36f); e0 = new Vector3(-12f, -6f, 0f);    p1 = new Vector3(0.10f, -0.22f, 0.75f); e1 = new Vector3(2f, 2f, 0f);      break; // levye: dürt
            }
            float speed = cc != null ? new Vector2(cc.velocity.x, cc.velocity.z - (lastGroundWasTrain ? TrainController.CurrentSpeed : 0f)).magnitude : 0f;
            Vector3 bob = new Vector3(Mathf.Sin(Time.time * 7f) * 0.01f, Mathf.Abs(Mathf.Cos(Time.time * 7f)) * 0.012f, 0f) * Mathf.Clamp01(speed / 5f);
            meleeView.transform.localPosition = Vector3.LerpUnclamped(p0, p1, s) + bob;
            meleeView.transform.localRotation = Quaternion.SlerpUnclamped(Quaternion.Euler(e0), Quaternion.Euler(e1), s);
        }

        // --- Nişancı: tüfekteki süngü + elde süngü ---
        if (gunner && gunVisual != null && bayonetModel != null)
        {
            if (gunBayonet == null)
            {
                gunBayonet = Instantiate(bayonetModel, gunVisual.transform, false);
                gunBayonet.name = "Bayonet_View";
                gunBayonet.transform.localPosition = BayonetMount;
                foreach (var c in gunBayonet.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var r in gunBayonet.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (gunBayonet.activeSelf != BayonetOn.Value) gunBayonet.SetActive(BayonetOn.Value);
            if (knifeView == null) { knifeView = ViewInstance(bayonetModel, "Knife_View"); knifeView.SetActive(false); }

            // bıçak elde (2): sağ altta tutulur, sol tıkla ileri saplar
            bool knife = KnifeOut.Value && !IsDead.Value && RoleManager.IsPlaying && !climbingNow;
            if (knifeView.activeSelf != knife) knifeView.SetActive(knife);
            if (knife)
            {
                float spd = cc != null ? new Vector2(cc.velocity.x, cc.velocity.z - (lastGroundWasTrain ? TrainController.CurrentSpeed : 0f)).magnitude : 0f;
                Vector3 kb2 = new Vector3(Mathf.Sin(Time.time * 7f) * 0.008f, Mathf.Abs(Mathf.Cos(Time.time * 7f)) * 0.01f, 0f) * Mathf.Clamp01(spd / 5f);
                knifeView.transform.localPosition = Vector3.LerpUnclamped(new Vector3(0.19f, -0.21f, 0.34f), new Vector3(0.07f, -0.14f, 0.62f), s) + kb2;
                knifeView.transform.localRotation = Quaternion.SlerpUnclamped(Quaternion.Euler(-12f, -14f, -8f), Quaternion.Euler(4f, 6f, -25f), s);
            }
            else if (swingT < 1f && (swingKind == MeleeKind.SunguTufek || swingKind == MeleeKind.Yumruk))
            {
                // tüfekle: süngü takılıysa ileri dürt, değilse dipçikle yana vur
                if (swingKind == MeleeKind.SunguTufek) gunVisual.transform.localPosition += new Vector3(-0.03f, 0.02f, 0.24f) * s;
                else
                {
                    gunVisual.transform.localPosition += new Vector3(-0.12f, 0.04f, 0.08f) * s;
                    gunVisual.transform.localRotation *= Quaternion.Euler(0f, -35f * s, 20f * s);
                }
            }
        }
        else if (knifeView != null && knifeView.activeSelf) knifeView.SetActive(false);
    }

    /// <summary>Süngünün tüfekteki yeri (Rifle modelinde namlu ağzının altı).</summary>
    public static readonly Vector3 BayonetMount = new Vector3(0f, 0.021f, 0.718f);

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
