// ============================================================================
// BRAKEMAN: Son Sefer · WindowPane.cs
// Mekanik: Vagon penceresi camı: kırılınca kenarda sivri parçalar kalır, kırıklar saçılır, ses
//          çıkar.
// Neden:   Yaratık saldırısını hissettirmek için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Vagon penceresindeki cam. Kırılınca cam kaybolur, kenarda sivri kırık parçalar kalır,
/// cam kırıkları saçılır ve ses çıkar. Tamir edilince yeniden takılır.
/// Hangi camın ne zaman kırılacağına WagonGlass karar verir (herkeste aynı sonuç).
/// </summary>
public class WindowPane : MonoBehaviour
{
    [Tooltip("Vagon canı bunun altına inince kırılır.")]
    public float breakBelowHp = 60f;

    public bool Broken { get; private set; }
    public bool Forced { get; set; }   // yaratık kırdı: tam tamire kadar kırık kalır

    Renderer glassRenderer;
    GameObject edge;

    int Seed()
    {
        Vector3 p = transform.localPosition;
        return Mathf.RoundToInt(p.x * 131f + p.y * 977f + p.z * 3571f) + transform.GetSiblingIndex() * 7919;
    }

    void Awake()
    {
        glassRenderer = GetComponent<Renderer>();
        BuildEdge();
    }

    /// <summary>Kırık kenar: çerçeveye yapışık sivri cam dişleri (yerel birim kare -0.5..0.5).</summary>
    void BuildEdge()
    {
        edge = new GameObject("BrokenEdge");
        edge.transform.SetParent(transform, false);
        var mf = edge.AddComponent<MeshFilter>();
        var mr = edge.AddComponent<MeshRenderer>();
        mr.sharedMaterial = glassRenderer != null ? glassRenderer.sharedMaterial : null;

        var rng = new System.Random(Seed());
        var verts = new List<Vector3>();
        var tris = new List<int>();
        // dört kenar boyunca dişler
        Vector2[] a = { new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f), new Vector2(0.5f, 0.5f), new Vector2(-0.5f, 0.5f) };
        for (int side = 0; side < 4; side++)
        {
            Vector2 p0 = a[side], p1 = a[(side + 1) % 4];
            // kenardan karenin içine doğru yön
            Vector2 inward = side % 2 == 0 ? new Vector2(0f, -Mathf.Sign(p0.y)) : new Vector2(-Mathf.Sign(p0.x), 0f);
            int teeth = 3 + rng.Next(3);
            for (int k = 0; k < teeth; k++)
            {
                float t0 = (float)k / teeth, t1 = (float)(k + 1) / teeth;
                Vector2 b0 = Vector2.Lerp(p0, p1, t0), b1 = Vector2.Lerp(p0, p1, t1);
                float depth = 0.08f + (float)rng.NextDouble() * 0.28f;
                Vector2 tip = Vector2.Lerp(b0, b1, 0.3f + (float)rng.NextDouble() * 0.4f) + inward * depth;
                int i = verts.Count;
                verts.Add(b0); verts.Add(tip); verts.Add(b1);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }
        }
        var mesh = new Mesh { name = "BrokenGlass" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mf.sharedMesh = mesh;
        edge.SetActive(false);
    }

    public void SetBroken(bool broken, bool fx)
    {
        if (Broken == broken) return;
        Broken = broken;
        if (glassRenderer != null) glassRenderer.enabled = !broken;
        if (edge != null) edge.SetActive(broken);
        if (!broken) Forced = false;
        if (broken && fx) Shatter();
    }

    void Shatter()
    {
        GameAudio.Play("glass_break", transform.position, 0.85f);
        var mat = glassRenderer != null ? glassRenderer.sharedMaterial : null;
        var rng = new System.Random(Time.frameCount + Seed());
        Transform parent = TrainBody.Instance != null ? TrainBody.Instance.transform : null;
        Vector3 outward = transform.forward; // cam yüzeyinin normali
        for (int i = 0; i < 10; i++)
        {
            var shard = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(shard.GetComponent<Collider>());
            shard.name = "GlassShard";
            if (mat != null) shard.GetComponent<Renderer>().sharedMaterial = mat;
            Vector3 local = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, 0f);
            shard.transform.position = transform.TransformPoint(local);
            shard.transform.rotation = Random.rotation;
            shard.transform.localScale = Vector3.one * (0.05f + (float)rng.NextDouble() * 0.1f);
            if (parent != null) shard.transform.SetParent(parent, true);
            var s = shard.AddComponent<GlassShard>();
            float side = (float)rng.NextDouble() < 0.5f ? -1f : 1f;
            s.velocity = outward * side * (0.6f + (float)rng.NextDouble() * 1.4f) + Vector3.up * (float)rng.NextDouble() * 1.2f;
        }
    }
}
