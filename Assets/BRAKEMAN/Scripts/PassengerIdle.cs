// ============================================================================
// BRAKEMAN: Son Sefer · PassengerIdle.cs
// Mekanik: Oturan yolcuların küçük hareketleri: nefes, sallanma, yakındaki oyuncuya bakma.
// Neden:   Animasyon klibi olmadan yolcuları canlı göstermek için.
// ============================================================================

using UnityEngine;

/// <summary>
/// Oturan yolcunun "oturma idle"ı: animasyon klibi yok, kaydedilmiş oturuş pozunun üstüne küçük hareketler eklenir.
/// Nefes, trenle birlikte hafif sallanma, etrafa bakınma (yakındaki oyuncuya döner bakar),
/// bazıları uyuklar (başı düşer, arada irkilip uyanır), bazıları dizini sallar / ellerini oynatır.
/// Sadece görüntü; ağ üzerinden bir şey gönderilmez. Kameradan uzaktaysa hiç çalışmaz.
/// </summary>
public class PassengerIdle : MonoBehaviour
{
    public enum Mood { Bakinan, Uyuklayan, Huzursuz }

    /// <summary>Sahne kurucunun sürümü: eskiyse yolcu yeniden kurulur.</summary>
    public const int CurrentBuild = 6;
    [HideInInspector] public int buildVersion;

    public Mood mood = Mood.Bakinan;
    public int seed = 1;
    [Tooltip("Bu mesafeden uzaktaki yolcular güncellenmez.")]
    public float activeDistance = 32f;

    Transform hips, abdomen, torso, neck, head, upL, upR, loL, loR, armL, armR, foreL, foreR;
    Transform[] bones;
    Transform footL, footR;               // IK ayak kemikleri: baldırı takip etsin
    Vector3 footOffL, footOffR;
    Quaternion footRotL, footRotR;
    Quaternion[] basePose;

    float phase, breathRate, yaw, pitch, yawTarget, pitchTarget, nextLook, sleepLift, nextJerk, kneeRate;
    System.Random rng;

    static Transform Find(Transform r, string n)
    {
        foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    void Start()
    {
        hips = Find(transform, "Hips"); abdomen = Find(transform, "Abdomen"); torso = Find(transform, "Torso");
        neck = Find(transform, "Neck"); head = Find(transform, "Head");
        upL = Find(transform, "UpperLeg.L"); upR = Find(transform, "UpperLeg.R");
        loL = Find(transform, "LowerLeg.L"); loR = Find(transform, "LowerLeg.R");
        armL = Find(transform, "UpperArm.L"); armR = Find(transform, "UpperArm.R");
        foreL = Find(transform, "LowerArm.L"); foreR = Find(transform, "LowerArm.R");
        // ebeveynden çocuğa sırayla (önce gövde, sonra kafa/kollar)
        bones = new[] { abdomen, torso, neck, head, armL, armR, foreL, foreR, upL, upR, loL, loR };
        basePose = new Quaternion[bones.Length];
        for (int i = 0; i < bones.Length; i++) if (bones[i] != null) basePose[i] = bones[i].localRotation;

        footL = Find(transform, "Foot.L"); footR = Find(transform, "Foot.R");
        if (footL != null && loL != null && !footL.IsChildOf(loL))
        { footOffL = loL.InverseTransformPoint(footL.position); footRotL = Quaternion.Inverse(loL.rotation) * footL.rotation; }
        else footL = null;
        if (footR != null && loR != null && !footR.IsChildOf(loR))
        { footOffR = loR.InverseTransformPoint(footR.position); footRotR = Quaternion.Inverse(loR.rotation) * footR.rotation; }
        else footR = null;

        rng = new System.Random(seed);
        phase = (float)rng.NextDouble() * 10f;
        breathRate = 0.22f + (float)rng.NextDouble() * 0.08f;     // ~4 sn'de bir nefes
        kneeRate = 2.5f + (float)rng.NextDouble() * 2f;
        nextLook = Time.time + (float)rng.NextDouble() * 3f;
        nextJerk = Time.time + 8f + (float)rng.NextDouble() * 20f;
    }

    float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    static void Rot(Transform t, Vector3 axis, float deg)
    {
        if (t != null && deg != 0f) t.rotation = Quaternion.AngleAxis(deg, axis) * t.rotation;
    }

    void LateUpdate()
    {
        if (head == null) return;
        var cam = Camera.main;
        if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > activeDistance * activeDistance) return;

        for (int i = 0; i < bones.Length; i++) if (bones[i] != null) bones[i].localRotation = basePose[i];

        float t = Time.time + phase;
        Vector3 up = Vector3.up;
        Vector3 fwd = Vector3.ProjectOnPlane(transform.parent != null ? transform.parent.forward : transform.forward, up).normalized;
        Vector3 right = Vector3.Cross(up, fwd);

        // nefes: göğüs hafif öne/arkaya, omuzlar azıcık kalkar
        float br = Mathf.Sin(t * breathRate * Mathf.PI * 2f);
        float deep = mood == Mood.Uyuklayan ? 1.8f : 1f;
        Rot(abdomen, right, br * 0.8f * deep);
        Rot(torso, right, -br * 1.2f * deep);
        Rot(armL, fwd, br * 1.2f); Rot(armR, fwd, -br * 1.2f);

        // trenin sallantısı: herkes aynı yöne, biraz faz farkıyla
        float sway = Mathf.Sin(Time.time * 1.3f + transform.position.z * 0.15f) * 1.4f
                   + Mathf.Sin(Time.time * 3.1f + transform.position.z * 0.4f) * 0.4f;
        Rot(abdomen, fwd, sway);
        Rot(neck, fwd, -sway * 0.6f);

        // kafa
        if (mood == Mood.Uyuklayan)
        {
            if (Time.time > nextJerk)
            {
                sleepLift = 1f;                                   // irkilip uyanır
                nextJerk = Time.time + R(12f, 30f);
            }
            sleepLift = Mathf.MoveTowards(sleepLift, 0f, Time.deltaTime * 0.12f); // yavaşça yine düşer
            float droop = Mathf.Lerp(28f, 2f, sleepLift) + br * 2f;
            Rot(neck, right, droop * 0.4f);
            Rot(head, right, droop * 0.6f);
            Rot(head, fwd, Mathf.Lerp(9f, 0f, sleepLift) * (seed % 2 == 0 ? 1f : -1f));
        }
        else
        {
            // yakındaki oyuncuya bakar, yoksa etrafa bakınır
            var pl = PlayerController.Local;
            bool watching = false;
            if (pl != null)
            {
                Vector3 to = pl.transform.position + Vector3.up * 1.5f - head.position;
                if (to.sqrMagnitude < 4f * 4f)
                {
                    Vector3 flat = Vector3.ProjectOnPlane(to, up);
                    float y = Vector3.SignedAngle(fwd, flat, up);
                    if (Mathf.Abs(y) < 110f)
                    {
                        yawTarget = Mathf.Clamp(y, -65f, 65f);
                        pitchTarget = Mathf.Clamp(-Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg, -20f, 25f);
                        watching = true;
                    }
                }
            }
            if (!watching && Time.time > nextLook)
            {
                float r = (float)rng.NextDouble();
                if (r < 0.35f) { yawTarget = 0f; pitchTarget = R(-2f, 6f); }                   // karşıya
                else if (r < 0.7f) { yawTarget = R(-40f, 40f); pitchTarget = R(-4f, 8f); }     // vagonun ucuna
                else if (r < 0.85f) { yawTarget = R(70f, 95f) * (rng.Next(2) == 0 ? 1f : -1f); pitchTarget = 0f; } // pencereye
                else { yawTarget = R(-10f, 10f); pitchTarget = R(15f, 24f); }                   // kucağına bakar
                nextLook = Time.time + R(2f, 6f);
            }
            float speed = watching ? 4f : 1.6f;
            yaw = Mathf.Lerp(yaw, yawTarget, 1f - Mathf.Exp(-speed * Time.deltaTime));
            pitch = Mathf.Lerp(pitch, pitchTarget, 1f - Mathf.Exp(-speed * Time.deltaTime));
            Rot(torso, up, yaw * 0.15f);
            Rot(neck, up, yaw * 0.35f);
            Rot(head, up, yaw * 0.5f);
            Vector3 headRight = Quaternion.AngleAxis(yaw, up) * right;
            Rot(neck, headRight, pitch * 0.4f);
            Rot(head, headRight, pitch * 0.6f + br * 0.8f);
        }

        // huzursuz: dizini sallar, elleri kıpır kıpır
        if (mood == Mood.Huzursuz)
        {
            float k = Mathf.Sin(t * kneeRate * Mathf.PI * 2f) * 2.2f;
            Rot(upL, right, k); Rot(loL, right, -k);
            float h = Mathf.Sin(t * 1.7f) * 4f;
            Rot(foreL, up, h); Rot(foreR, up, -h * 0.7f);
        }
        else
        {
            float h = Mathf.Sin(t * 0.5f) * 1.5f;
            Rot(foreL, up, h); Rot(foreR, up, -h);
        }

        if (footL != null) footL.SetPositionAndRotation(loL.TransformPoint(footOffL), loL.rotation * footRotL);
        if (footR != null) footR.SetPositionAndRotation(loR.TransformPoint(footOffR), loR.rotation * footRotR);
    }
}
