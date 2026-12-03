// ============================================================================
// BRAKEMAN: Son Sefer · Ladder.cs
// Mekanik: Merdiven: içindeyken W/S ile tırmanılır, tepede çatıya çıkılır.
// Neden:   Vagon çatısına (taret, mermi) erişim için.
// ============================================================================

using UnityEngine;

/// <summary>Merdiven tetikleyicisi. İçindeyken W/S ile tırmanılır; tepede çatıya çıkılır.</summary>
public class Ladder : MonoBehaviour
{
    float roofY = float.NaN;

    /// <summary>Çatıya çıkış noktası (merdivenin önündeki çatının üstü). Lokomotif kabininin çatısı vagonlardan yüksek.</summary>
    public Vector3 TopExit
    {
        get
        {
            Vector3 p = transform.position + transform.forward * 0.75f;
            if (float.IsNaN(roofY))
            {
                roofY = TrainPosts.RoofTop;
                var hits = Physics.RaycastAll(new Vector3(p.x, p.y + 9f, p.z), Vector3.down, 9f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MinValue;
                foreach (var h in hits)
                    if (h.collider.GetComponentInParent<PlayerController>() == null && h.collider.GetComponentInParent<BotController>() == null
                        && h.collider.GetComponentInParent<CreatureController>() == null
                        && h.point.y > best) best = h.point.y;
                if (best > 1.5f) roofY = best - transform.position.y;   // trenin ekseninde (yükseklik sabit)
            }
            return new Vector3(p.x, transform.position.y + roofY + 0.05f, p.z);
        }
    }

    /// <summary>Çatının yüksekliği (dünya).</summary>
    public float RoofY => TopExit.y - 0.05f;
}
