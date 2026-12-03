// ============================================================================
// BRAKEMAN: Son Sefer · CarryAnchor.cs
// Mekanik: Taşınan kömür kovası karakterin iki elinin arasında durur ve animasyonla oynar.
// Neden:   Eskiden göğsün önünde havada asılı kutu gibi duruyordu; daha inandırıcı görünmesi için.
// ============================================================================

using UnityEngine;

/// <summary>
/// Taşınan şey (kömür kovası) karakterin iki elinin arasında durur ve animasyonla birlikte oynar.
/// Eskiden göğsün önünde sabit bir kutu havada asılı kalıyordu.
/// Aktif rol modelinin Fist.L / Fist.R kemiklerini bulur; bulamazsa eski sabit yerinde kalır.
/// </summary>
public class CarryAnchor : MonoBehaviour
{
    [Tooltip("Ellerin ortasına göre ince ayar (karakterin yerel ekseninde).")]
    public Vector3 offset = new Vector3(0f, -0.06f, 0.04f);

    CharacterAnimator ca;
    Transform root, lf, rf;
    GameObject model;
    Vector3 fallbackPos;
    Quaternion fallbackRot;

    void Awake()
    {
        ca = GetComponentInParent<CharacterAnimator>();
        root = ca != null ? ca.transform : transform.parent;
        fallbackPos = transform.localPosition;
        fallbackRot = transform.localRotation;
    }

    GameObject ActiveModel()
    {
        if (ca == null || ca.roleModels == null) return null;
        foreach (var m in ca.roleModels)
            if (m != null && m.activeInHierarchy) return m;
        return null;
    }

    static Transform Find(Transform r, string n)
    {
        foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    void LateUpdate()
    {
        var m = ActiveModel();
        if (m != model)
        {
            model = m;
            lf = m != null ? Find(m.transform, "Fist.L") : null;
            rf = m != null ? Find(m.transform, "Fist.R") : null;
        }
        if (lf == null || rf == null || root == null)
        {
            transform.localPosition = fallbackPos;
            transform.localRotation = fallbackRot;
            return;
        }
        Vector3 fwd = Vector3.ProjectOnPlane(root.forward, Vector3.up);
        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
        var rot = Quaternion.LookRotation(fwd, Vector3.up);
        transform.SetPositionAndRotation((lf.position + rf.position) * 0.5f + rot * offset, rot);
    }
}
