// ============================================================================
// BRAKEMAN: Son Sefer · TrainBody.cs
// Mekanik: Trenin görünen gövdesi: tren gerçekten ilerler (z = kat edilen mesafe), dünya sabit;
//          trendeki herkes her kare trenle taşınır.
// Neden:   Hareket eden platformda FPS yürüyüşünü ve ağ senkronunu kararlı tutmak için seçilen
//          yöntem.
// ============================================================================

using UnityEngine;

/// <summary>
/// Trenin görünen gövdesi (Train prefabının kökü). Tren GERÇEKTEN hareket eder:
/// kökün dünya z'si = kat edilen mesafe. Dünya (ray, istasyon, sis) sabittir.
/// Trendeki oyuncu / bot / yaratık her kare DeltaZ kadar trenle taşınır.
/// Oyuncu bunun bir parçasına basıyorsa "trende" sayılır.
/// </summary>
public class TrainBody : MonoBehaviour
{
    public static TrainBody Instance { get; private set; }

    public Transform[] spawnPoints;
    public Wagon[] wagons;
    [Tooltip("Trenin ön ucu (trenin kendi ekseninde, yerel z).")]
    public float frontZ = 40f;
    [Tooltip("Trenin arka ucu (trenin kendi ekseninde, yerel z).")]
    public float rearZ = -43f;

    static float delta;
    static int deltaFrame = -1;

    /// <summary>Trenin dünya z konumu (= kat edilen mesafe).</summary>
    public static float Z => Instance != null ? Instance.transform.position.z : 0f;

    /// <summary>Bu karede trenin ilerlediği mesafe (trendekiler bu kadar taşınır).</summary>
    public static float DeltaZ => deltaFrame == Time.frameCount ? delta : 0f;

    /// <summary>Ön / arka ucun dünya z'si.</summary>
    public float FrontWorldZ => frontZ + transform.position.z;
    public float RearWorldZ => rearZ + transform.position.z;

    /// <summary>Dünya noktasını trenin eksenine çevir (sadece z kayar).</summary>
    public static Vector3 ToLocal(Vector3 world) => new Vector3(world.x, world.y, world.z - Z);
    public static Vector3 ToWorld(Vector3 local) => new Vector3(local.x, local.y, local.z + Z);

    void Awake()
    {
        Instance = this;
        // Yüzlerce çarpıştırıcı her kare hareket ediyor: kinematik gövde olsun
        var rb = GetComponent<Rigidbody>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.None;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>TrainController her kare çağırır (diğer herkesten önce).</summary>
    public void MoveTo(float z)
    {
        Vector3 p = transform.position;
        float d = z - p.z;
        delta = d;
        deltaFrame = Time.frameCount;
        if (Mathf.Abs(d) < 0.000001f) return;
        transform.position = new Vector3(p.x, p.y, z);
        Physics.SyncTransforms(); // karakterler aynı karede doğru zemine bassın
    }

    /// <summary>Nokta trenin üstünde / içinde mi (zemin değil; çatı ve merdivenler dahil)?</summary>
    public static bool IsInTrainVolume(Vector3 world)
    {
        var tb = Instance;
        if (tb == null) return false;
        float lz = world.z - tb.transform.position.z;
        return Mathf.Abs(world.x) < 2.6f && world.y > 0.7f && world.y < 6f
               && lz > tb.rearZ - 1.5f && lz < tb.frontZ + 1.5f;
    }

    public Vector3 GetSpawn(int index, out Quaternion rotation)
    {
        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            rotation = Quaternion.identity;
            return ToWorld(new Vector3(0f, 1.3f, 20f));
        }
        var t = spawnPoints[Mathf.Abs(index) % spawnPoints.Length];
        rotation = t.rotation;
        return t.position;
    }

    public static bool IsTrainCollider(Collider c)
    {
        return c != null && c.GetComponentInParent<TrainBody>() != null;
    }
}
