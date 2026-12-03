// ============================================================================
// BRAKEMAN: Son Sefer · TrainRelativeSync.cs
// Mekanik: NetworkTransform yerine konumu trenin ekseninde gönderir; alıcı kendi tren konumunu
//          ekler.
// Neden:   Tren hareket ederken diğer bilgisayarlarda oyuncular geride kalıp titriyordu.
// ============================================================================

using Unity.Netcode;
using UnityEngine;

/// <summary>
/// NetworkTransform yerine: konumu TRENİN EKSENİNDE gönderir. Tren hareket ederken
/// trendeki oyuncular diğer bilgisayarlarda geride kalıp titremesin diye
/// alıcı, gelen yerel konuma kendi tren konumunu ekler.
/// Sahibi yazar (oyuncu: kendi istemcisi; bot / yaratık: sunucu).
/// </summary>
[DefaultExecutionOrder(500)]
[DisallowMultipleComponent]
public class TrainRelativeSync : NetworkBehaviour
{
    [Tooltip("Takip hızı (büyük = daha sıkı).")]
    public float smoothing = 18f;
    [Tooltip("Bu kadar uzaksa yumuşatmadan ışınla.")]
    public float snapDistance = 5f;

    public readonly NetworkVariable<Vector3> LocalPos = new NetworkVariable<Vector3>(Vector3.zero,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    public readonly NetworkVariable<Quaternion> Rot = new NetworkVariable<Quaternion>(Quaternion.identity,
        NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    bool snapNext = true;

    public override void OnNetworkSpawn()
    {
        if (IsOwner) Push(true);
        else
        {
            snapNext = true;
            LocalPos.OnValueChanged += OnPosChanged;
        }
    }

    public override void OnNetworkDespawn()
    {
        LocalPos.OnValueChanged -= OnPosChanged;
    }

    void OnPosChanged(Vector3 a, Vector3 b)
    {
        if ((a - b).sqrMagnitude > snapDistance * snapDistance) snapNext = true;
    }

    void Push(bool force)
    {
        Vector3 lp = TrainBody.ToLocal(transform.position);
        if (force || (lp - LocalPos.Value).sqrMagnitude > 0.00004f) LocalPos.Value = lp;
        if (force || Quaternion.Angle(transform.rotation, Rot.Value) > 0.4f) Rot.Value = transform.rotation;
    }

    /// <summary>Sahibi için anında ışınlama (karşı tarafta da yumuşatılmaz).</summary>
    public void Teleport(Vector3 pos, Quaternion rot)
    {
        transform.SetPositionAndRotation(pos, rot);
        if (IsSpawned && IsOwner) Push(true);
    }

    void LateUpdate()
    {
        if (!IsSpawned) return;
        if (IsOwner) { Push(false); return; }

        // Önce trenle birlikte taşı (yoksa yumuşatma yüzünden hızlı trende geride kalır)
        transform.position += new Vector3(0f, 0f, TrainBody.DeltaZ);
        Vector3 target = TrainBody.ToWorld(LocalPos.Value);
        var cc = GetComponent<CharacterController>();
        bool ccOn = cc != null && cc.enabled;
        if (ccOn) cc.enabled = false; // uzaktaki karakteri biz sürmüyoruz
        if (snapNext || (transform.position - target).sqrMagnitude > snapDistance * snapDistance)
        {
            transform.SetPositionAndRotation(target, Rot.Value);
            snapNext = false;
        }
        else
        {
            float k = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, target, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, Rot.Value, k);
        }
    }
}
