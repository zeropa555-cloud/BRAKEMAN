// ============================================================================
// BRAKEMAN: Son Sefer · DiningCar.cs
// Mekanik: Yemekli vagon: mutfak eşyalarının yerlerini tutar; yaratıklar buraya saldırmaz.
// Neden:   Mutfağı güvenli bir 'iç' alan yapmak için.
// ============================================================================

using UnityEngine;

/// <summary>
/// Yemekli vagon (lokomotifle 1. vagon arasında). Mutfak eşyalarının yerlerini tutar; sahne kurucu kurar,
/// eşyaların yerini Train prefabında elle oynatabilirsin. Yaratıklar buraya saldırmaz (vagon değil).
/// </summary>
public class DiningCar : MonoBehaviour
{
    public static DiningCar Instance { get; private set; }

    public Transform stove, board, samovar, pantry, pass;
    [Tooltip("Aşçı botunun mutfakta durduğu yer.")]
    public Transform cookStand;
    [Tooltip("Tabak alırken durulan yer (tezgahın önü).")]
    public Transform passStand;

    void Awake()
    {
        Instance = this;
        NoPropShadows(transform, "Stove", "Counter", "Pantry", "Samovar", "ServingPass", "Table_");
    }

    /// <summary>
    /// Vagon içindeki eşyalar ay ışığının gölgesini düşürmesin. Vagonun içi zaten çatının gölgesinde;
    /// eşyaların kendi gölgeleri ince parçalarda (tezgah üstü, ocak plakası, raflar) "normal bias" yüzünden
    /// kayıp titriyor, eşyanın üstüne kara lekeler düşürüyordu. Gölge ALMAYA devam ederler (pencereden giren ışık).
    /// </summary>
    public static void NoPropShadows(Transform root, params string[] prefixes)
    {
        foreach (Transform c in root)
        {
            bool hit = false;
            foreach (var pre in prefixes) if (c.name.StartsWith(pre)) { hit = true; break; }
            if (!hit) continue;
            foreach (var r in c.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
