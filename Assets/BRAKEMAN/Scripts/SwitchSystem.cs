// ============================================================================
// BRAKEMAN: Son Sefer · SwitchSystem.cs
// Mekanik: Makaslar: tehlikeli makasta hattın bir kolu kırıktır ve sadece Makasçı'nın haritası
//          hangisi olduğunu gösterir; yanlış ayarda acil fren ve hasar.
// Neden:   Makasçı rolüne bilgi sorumluluğu vermek; doğru iletişimi zorunlu kılmak için.
// ============================================================================

using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public enum Branch : byte
{
    Sol,
    Sag
}

/// <summary>
/// Makaslar iki çeşit:
///  - Tehlikeli makas: hat ikiye ayrılır, biri kırıktır. Hangisinin kırık olduğunu sadece
///    Makasçı'nın haritası gösterir. Yanlış ayarlıyken geçilirse acil fren + bütün vagonlara hasar.
///  - Kavşak (rota seçimi): SOL kol yan hattaki yağma yerleşimine gider, SAĞ ana hatta devam eder.
///    İkisi de güvenli; geçerken hangi kol seçiliyse o olur.
/// </summary>
public class SwitchSystem : NetworkBehaviour
{
    public static SwitchSystem Instance { get; private set; }

    [Header("Makas dizilimi")]
    public float firstJunction = 250f;
    public float minGap = 280f;
    public float maxGap = 420f;
    public float stationClearance = 90f;
    public float endDistance = 2700f;
    [Tooltip("Kavşak, yan koldaki yerleşimden bu kadar metre önce.")]
    public float choiceLead = 300f;

    [Header("Ceza")]
    public float derailDamage = 15f;

    public readonly NetworkVariable<int> Seed = new NetworkVariable<int>();
    public readonly NetworkVariable<Branch> Setting = new NetworkVariable<Branch>(Branch.Sol);
    public readonly NetworkVariable<int> NextIndex = new NetworkVariable<int>();
    /// <summary>Kavşakta yağma koluna sapılan istasyonlar (bit = istasyon sırası).</summary>
    public readonly NetworkVariable<int> LootMask = new NetworkVariable<int>();

    /// <summary>Kavşaksa yan koldaki istasyonun sırası, tehlikeli makassa -1.</summary>
    public readonly List<int> ChoiceStation = new List<int>();

    public bool IsChoice(int i) => i >= 0 && i < ChoiceStation.Count && ChoiceStation[i] >= 0;

    public static bool IsLootChosen(int stationIndex)
    {
        var s = Instance;
        return s != null && s.IsSpawned && (s.LootMask.Value & (1 << stationIndex)) != 0;
    }

    /// <summary>Kavşağın gittiği yerleşim (yoksa null).</summary>
    public Station ChoiceTarget(int i)
    {
        var ws = WorldScroller.Instance;
        if (!IsChoice(i) || ws == null || ws.stations == null || ChoiceStation[i] >= ws.stations.Length) return null;
        return ws.stations[ChoiceStation[i]];
    }

    public readonly List<float> Distances = new List<float>();
    public readonly List<Branch> Correct = new List<Branch>();

    // Görsel (her bilgisayarda yerel)
    readonly List<Transform> signals = new List<Transform>();
    readonly List<Renderer[]> signalLamps = new List<Renderer[]>();
    GameObject visualRoot;
    Material lampOn, lampOff, postMat;

    public static string BranchName(Branch b) => b == Branch.Sol ? "SOL" : "SAĞ";

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer)
        {
            Seed.Value = Random.Range(1, int.MaxValue);
            LootMask.Value = 0;
        }
        Seed.OnValueChanged += OnSeedChanged;
        Generate(Seed.Value);
    }

    public override void OnNetworkDespawn()
    {
        Seed.OnValueChanged -= OnSeedChanged;
        if (visualRoot != null) Destroy(visualRoot);
        if (Instance == this) Instance = null;
    }

    void OnSeedChanged(int _, int now) => Generate(now);

    void Generate(int seed)
    {
        Distances.Clear();
        Correct.Clear();
        ChoiceStation.Clear();
        var rng = new System.Random(seed);
        var ws = WorldScroller.Instance;
        var all = new List<(float d, Branch good, int st)>();

        // Kavşaklar: her yan kol yerleşiminin önünde
        var choices = new List<float>();
        if (ws != null && ws.stations != null)
            for (int k = 0; k < ws.stations.Length; k++)
            {
                var s = ws.stations[k];
                if (s == null || !s.optional) continue;
                float cd = s.distance - choiceLead;
                choices.Add(cd);
                all.Add((cd, Branch.Sol, k));
            }

        // Tehlikeli makaslar: istasyonlardan ve kavşaklardan uzakta
        float d = firstJunction;
        while (d < endDistance)
        {
            Branch good = rng.Next(2) == 0 ? Branch.Sol : Branch.Sag;
            bool blocked = false;
            if (ws != null && ws.stations != null)
                foreach (var s in ws.stations)
                    if (s != null && Mathf.Abs(s.distance - d) < stationClearance) blocked = true;
            foreach (float cd in choices)
                if (Mathf.Abs(cd - d) < 140f) blocked = true;
            if (!blocked) all.Add((d, good, -1));
            d += minGap + (float)rng.NextDouble() * (maxGap - minGap);
        }

        all.Sort((a, b) => a.d.CompareTo(b.d));
        foreach (var j in all)
        {
            Distances.Add(j.d);
            Correct.Add(j.good);
            ChoiceStation.Add(j.st);
        }
        BuildVisuals();
    }

    /// <summary>Sıradaki makas (geçilmemiş).</summary>
    public bool HasNext(out float distance, out Branch good, out int index)
    {
        index = NextIndex.Value;
        if (index < Distances.Count)
        {
            distance = Distances[index];
            good = Correct[index];
            return true;
        }
        distance = 0f;
        good = Branch.Sol;
        return false;
    }

    void Update()
    {
        UpdateVisuals();

        if (!IsServer || !IsSpawned || !RoleManager.IsPlaying) return;
        int i = NextIndex.Value;
        if (i >= Distances.Count) return;
        if (TrainController.CurrentDistance < Distances[i]) return;

        if (IsChoice(i))
        {
            var target = ChoiceTarget(i);
            string nm = target != null ? target.stationName : "yerleşim";
            if (Setting.Value == Branch.Sol)
            {
                LootMask.Value |= 1 << ChoiceStation[i];
                RoleManager.Instance?.Announce($"Kavşak: yan kola sapıldı → {nm} (yağma noktası). Makinist, yavaşla!");
            }
            else RoleManager.Instance?.Announce($"Kavşak: ana hatta devam — {nm} atlandı.");
        }
        else if (Setting.Value != Correct[i]) Derail();
        NextIndex.Value = i + 1;
    }

    void Derail()
    {
        TrainController.Instance?.EmergencyStop();
        TrainDamage.Instance?.DamageAll(derailDamage);
        RoleManager.Instance?.Announce("YANLIŞ MAKAS! Tren kırık hatta girdi — acil fren, bütün vagonlar hasar aldı!");
    }

    // ---------------- Sunucu işlemleri ----------------

    /// <summary>Sunum modu: tren bu mesafeye ışınlandı — geride kalan makaslar geçilmiş sayılır.</summary>
    public void DevSkipTo(float d, int lootStation)
    {
        if (!IsServer) return;
        int i = 0;
        while (i < Distances.Count && Distances[i] <= d) i++;
        NextIndex.Value = i;
        if (lootStation >= 0 && lootStation < 31) LootMask.Value |= 1 << lootStation;
    }

    public void SetBranch(Branch b)
    {
        if (IsServer && Setting.Value != b) Setting.Value = b;
    }

    [Rpc(SendTo.Server)]
    public void ToggleRpc(RpcParams rpcParams = default)
    {
        if (!RoleManager.CanAct(rpcParams.Receive.SenderClientId, PlayerRole.Makasci)) return;
        SetBranch(Setting.Value == Branch.Sol ? Branch.Sag : Branch.Sol);
    }

    // ---------------- Görsel: makas sinyal direkleri + ayrılan hat ----------------

    void BuildVisuals()
    {
        if (visualRoot != null) Destroy(visualRoot);
        signals.Clear();
        signalLamps.Clear();
        visualRoot = new GameObject("Junctions");
        EnsureMaterials();

        for (int i = 0; i < Distances.Count; i++)
        {
            var root = new GameObject("Junction_" + (i + 1)).transform;
            root.SetParent(visualRoot.transform, false);

            Prim(PrimitiveType.Cylinder, root, new Vector3(-2.6f, 2f, 0f), Quaternion.identity, new Vector3(0.15f, 2f, 0.15f), postMat);
            Prim(PrimitiveType.Cube, root, new Vector3(-2.6f, 4.1f, 0f), Quaternion.identity, new Vector3(0.9f, 0.45f, 0.2f), postMat);
            var left = Prim(PrimitiveType.Sphere, root, new Vector3(-2.85f, 4.1f, -0.12f), Quaternion.identity, Vector3.one * 0.22f, lampOff);
            var right = Prim(PrimitiveType.Sphere, root, new Vector3(-2.35f, 4.1f, -0.12f), Quaternion.identity, Vector3.one * 0.22f, lampOff);

            // Ayrılan hatlar (biri sola, biri sağa)
            foreach (float s in new[] { -1f, 1f })
            {
                var rot = Quaternion.Euler(0f, s * 7f, 0f);
                var center = new Vector3(0f, 0.25f, 0f) + rot * new Vector3(0f, 0f, 22f);
                Prim(PrimitiveType.Cube, root, center + rot * new Vector3(-0.72f, 0f, 0f), rot, new Vector3(0.08f, 0.15f, 44f), postMat);
                Prim(PrimitiveType.Cube, root, center + rot * new Vector3(0.72f, 0f, 0f), rot, new Vector3(0.08f, 0.15f, 44f), postMat);
            }

            // Kavşak tabelası: hangi kol nereye
            if (IsChoice(i))
            {
                var target = ChoiceTarget(i);
                var sg = new GameObject("ChoiceSign");
                sg.transform.SetParent(root, false);
                sg.transform.localPosition = new Vector3(-2.6f, 5.1f, -0.15f);
                sg.transform.localRotation = Quaternion.identity; // gelen trene dönük
                var tm = sg.AddComponent<TextMesh>();
                tm.text = $"< SOL: {(target != null ? target.stationName : "YERLEŞİM")} (YAĞMA)\nSAĞ: ANA HAT >";
                tm.anchor = TextAnchor.LowerCenter;
                tm.alignment = TextAlignment.Center;
                tm.fontSize = 64;
                tm.characterSize = 0.045f;
                tm.color = new Color(1f, 0.75f, 0.35f);
                var font = Resources.Load<Font>("Fonts/BebasNeue-Regular");
                if (font != null) { tm.font = font; sg.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
            }

            signals.Add(root);
            signalLamps.Add(new[] { left.GetComponent<Renderer>(), right.GetComponent<Renderer>() });
        }
    }

    void UpdateVisuals()
    {
        float d = TrainController.CurrentDistance;
        int next = NextIndex.Value;
        for (int i = 0; i < signals.Count; i++)
        {
            float z = Distances[i] - d;
            bool show = z > -120f && z < 450f;
            if (signals[i].gameObject.activeSelf != show) signals[i].gameObject.SetActive(show);
            if (!show) continue;
            signals[i].position = new Vector3(0f, 0f, Distances[i]); // dünya sabit
            var lamps = signalLamps[i];
            bool isNext = i == next;
            lamps[0].sharedMaterial = isNext && Setting.Value == Branch.Sol ? lampOn : lampOff;
            lamps[1].sharedMaterial = isNext && Setting.Value == Branch.Sag ? lampOn : lampOff;
        }
    }

    void EnsureMaterials()
    {
        if (postMat != null) return;
        Material src = null;
        var tb = TrainBody.Instance;
        if (tb != null)
        {
            var r = tb.GetComponentInChildren<Renderer>();
            if (r != null) src = r.sharedMaterial;
        }
        if (src == null) src = new Material(Shader.Find("Universal Render Pipeline/Lit"));

        postMat = new Material(src);
        postMat.SetColor("_BaseColor", new Color(0.25f, 0.25f, 0.27f));
        lampOff = new Material(src);
        lampOff.SetColor("_BaseColor", new Color(0.12f, 0.12f, 0.12f));
        lampOn = new Material(src);
        lampOn.SetColor("_BaseColor", Color.white);
        lampOn.EnableKeyword("_EMISSION");
        lampOn.SetColor("_EmissionColor", new Color(3f, 3f, 2.6f));
    }

    static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }
}
