// ============================================================================
// BRAKEMAN: Son Sefer · DevFreeCam.cs
// Mekanik: Sunum modu serbest kamera (F10): karakter dışarıdan görünür, kamera uçar.
// Neden:   Sunum ve trailer çekimleri için.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// SUNUM MODU: serbest (uçan) kamera [F10]. Oyuncunun kamerası kapanır, karakter yerinde durur ve
/// artık dışarıdan görünür; birinci şahıs elleri / tüfek gizlenir.
///  WASD uç · E / Q yukarı / aşağı · Shift hızlı · Ctrl yavaş · fare tekeri hız · T treni takip et / bırak.
/// Hareket yumuşak (sinematik) ve gerçek zamanla çalışır: ağır çekimde de akıcıdır.
/// </summary>
public class DevFreeCam : MonoBehaviour
{
    static DevFreeCam inst;
    public static bool Active => inst != null;
    /// <summary>Fotoğraf modunda açıldı (herkes kullanabilir; oyuncudan uzağa gidemez).</summary>
    public static bool Photo => inst != null && inst.photo;
    /// <summary>Fotoğraf modu: yatış (derece) ve yakınlaştırma (görüş açısı farkı).</summary>
    public static float Roll, FovOffset;
    public static Camera Cam => inst != null ? inst.cam : null;
    public const float PhotoRange = 28f;

    bool photo;

    Camera cam, hiddenCam;
    PlayerController owner;
    float yaw, pitch, speed = 8f;
    Vector3 vel;
    Vector2 look;
    bool follow = true;
    bool orbit;
    float orbitAngle, orbitRadius = 22f, orbitHeight = 7f;

    /// <summary>Trenin ortası (otomatik tur bunun etrafında döner).</summary>
    static Vector3 TrainCenter
    {
        get
        {
            var tb = TrainBody.Instance;
            if (tb == null) return Vector3.zero;
            return new Vector3(0f, 2.2f, tb.transform.position.z + (tb.frontZ + tb.rearZ) * 0.5f);
        }
    }
    readonly List<Renderer> shownBody = new List<Renderer>();
    readonly List<Renderer> hiddenFp = new List<Renderer>();

    public static void Toggle() => Toggle(false);

    public static void Toggle(bool photoMode)
    {
        if (inst != null) { inst.Stop(); return; }
        Roll = 0f; FovOffset = 0f;
        var pc = PlayerController.Local;
        if (pc == null) return;
        var src = pc.GetComponentInChildren<Camera>(true);
        if (src == null) return;

        var go = new GameObject("DevFreeCam");
        go.tag = "MainCamera";
        inst = go.AddComponent<DevFreeCam>();
        inst.photo = photoMode;
        inst.Begin(pc, src);
    }

    void Begin(PlayerController pc, Camera src)
    {
        owner = pc;
        hiddenCam = src;
        cam = gameObject.AddComponent<Camera>();
        cam.CopyFrom(src);
        cam.enabled = true;
        var a = src.GetUniversalAdditionalCameraData();
        var b = cam.GetUniversalAdditionalCameraData();
        if (a != null && b != null)
        {
            b.renderPostProcessing = a.renderPostProcessing;
            b.antialiasing = a.antialiasing;
            b.renderShadows = a.renderShadows;
            if (photo) b.renderPostProcessing = true;   // fotoğraf filtreleri için
        }
        transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
        var e = src.transform.eulerAngles;
        yaw = e.y;
        pitch = e.x > 180f ? e.x - 360f : e.x;
        src.enabled = false;

        // birinci şahıs görüntüsü (tüfek, alet, eller) gizlensin; kendi gövden görünsün
        foreach (var r in src.GetComponentsInChildren<Renderer>(true))
            if (!r.forceRenderingOff) { r.forceRenderingOff = true; hiddenFp.Add(r); }
        foreach (var n in new[] { "Hand_L", "Hand_R" })
        {
            var h = GameObject.Find(n);
            if (h == null) continue;
            foreach (var r in h.GetComponentsInChildren<Renderer>(true))
                if (!r.forceRenderingOff) { r.forceRenderingOff = true; hiddenFp.Add(r); }
        }
        foreach (var r in pc.GetComponentsInChildren<Renderer>(true))
        {
            if (hiddenFp.Contains(r) || r.shadowCastingMode != ShadowCastingMode.ShadowsOnly) continue;
            r.shadowCastingMode = ShadowCastingMode.On;
            shownBody.Add(r);
        }
        if (!photo) PlayerController.Local?.ShowNotice("Serbest kamera — WASD uç · E/Q yukarı/aşağı · T treni takip · O otomatik tur · F10 çık", 3.5f);
    }

    void Stop()
    {
        foreach (var r in hiddenFp) if (r != null) r.forceRenderingOff = false;
        foreach (var r in shownBody) if (r != null) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        if (hiddenCam != null) hiddenCam.enabled = true;
        if (inst == this) inst = null;
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (inst == this) inst = null;
    }

    void LateUpdate()
    {
        if (owner == null || !owner.IsSpawned || hiddenCam == null) { Stop(); return; }
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        // tren ilerledikçe kamera da gelsin (sahne bozulmasın)
        if (follow) transform.position += new Vector3(0f, 0f, TrainBody.DeltaZ);

        var kb = Keyboard.current;
        var mouse = Mouse.current;
        bool control = Cursor.lockState == CursorLockMode.Locked;   // menü açıksa kamera dinlemez
        if (photo) follow = true;
        Vector3 wish = Vector3.zero;
        Vector2 md = Vector2.zero;
        if (control && kb != null)
        {
            if (kb.wKey.isPressed) wish += Vector3.forward;
            if (kb.sKey.isPressed) wish += Vector3.back;
            if (kb.dKey.isPressed) wish += Vector3.right;
            if (kb.aKey.isPressed) wish += Vector3.left;
            if (kb.eKey.isPressed || kb.spaceKey.isPressed) wish += Vector3.up * 0.7f;
            if (kb.qKey.isPressed) wish += Vector3.down * 0.7f;
            if (kb.oKey.wasPressedThisFrame && !photo)
            {
                orbit = !orbit;
                if (orbit)
                {
                    var c = TrainCenter;
                    Vector3 d = transform.position - c;
                    orbitHeight = Mathf.Clamp(d.y, 2f, 40f);
                    d.y = 0f;
                    orbitRadius = Mathf.Clamp(d.magnitude, 8f, 90f);
                    orbitAngle = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                }
                PlayerController.Local?.ShowNotice(orbit ? "Otomatik tur: kamera trenin etrafında döner (O kapat · W/S yaklaş/uzaklaş · E/Q yükseklik)" : "Otomatik tur kapandı", 2.2f);
            }
            if (kb.tKey.wasPressedThisFrame && !photo)
            {
                follow = !follow;
                PlayerController.Local?.ShowNotice(follow ? "Kamera treni takip ediyor" : "Kamera sabit (tren geçip gider)", 1.6f);
            }
        }
        if (control && mouse != null)
        {
            md = mouse.delta.ReadValue() * GameSettings.Sensitivity;
            float sc = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(sc) > 0.01f) speed = Mathf.Clamp(speed * (sc > 0f ? 1.2f : 1f / 1.2f), 0.5f, 80f);
        }

        if (orbit)
        {
            // otomatik tur: trenin etrafında yavaşça dön, hep trene bak
            float spin = 9f * (kb != null && control && kb.leftShiftKey.isPressed ? 3f : 1f);
            orbitAngle += spin * dt;
            orbitRadius = Mathf.Clamp(orbitRadius - wish.z * 12f * dt, 6f, 120f);
            orbitHeight = Mathf.Clamp(orbitHeight + wish.y * 10f * dt, 1.5f, 60f);
            var c = TrainCenter;
            Vector3 want = c + Quaternion.Euler(0f, orbitAngle, 0f) * new Vector3(0f, 0f, orbitRadius) + Vector3.up * orbitHeight;
            transform.position = Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-3f * dt));
            var rotWant = Quaternion.LookRotation(c - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotWant, 1f - Mathf.Exp(-4f * dt));
            var eul = transform.eulerAngles;
            yaw = eul.y;
            pitch = eul.x > 180f ? eul.x - 360f : eul.x;
            vel = Vector3.zero;
            cam.fieldOfView = hiddenCam.fieldOfView;
            return;
        }

        // yumuşak bakış
        look = Vector2.Lerp(look, md, 1f - Mathf.Exp(-18f * dt));
        yaw += look.x;
        pitch = Mathf.Clamp(pitch - look.y, -89f, 89f);
        transform.rotation = Quaternion.Euler(pitch, yaw, photo ? Roll : 0f);

        float mul = 1f;
        if (kb != null && control && kb.leftShiftKey.isPressed) mul = 3.5f;
        if (kb != null && control && kb.leftCtrlKey.isPressed) mul = 0.25f;
        Vector3 target = transform.TransformDirection(wish.normalized * wish.magnitude) * speed * mul;
        vel = Vector3.Lerp(vel, target, 1f - Mathf.Exp(-5f * dt));
        transform.position += vel * dt;

        // fotoğraf modu: oyuncudan çok uzaklaşma (keşif hilesi olmasın), yerin altına inme
        if (photo)
        {
            Vector3 anchor = owner.transform.position + Vector3.up * 1.6f;
            Vector3 off = transform.position - anchor;
            if (off.magnitude > PhotoRange) { transform.position = anchor + off.normalized * PhotoRange; vel *= 0.5f; }
            if (transform.position.y < 0.3f) transform.position = new Vector3(transform.position.x, 0.3f, transform.position.z);
        }

        // görüş açısı ayarlardan (+ fotoğraf yakınlaştırması)
        cam.fieldOfView = Mathf.Clamp(hiddenCam.fieldOfView + (photo ? FovOffset : 0f), 12f, 110f);
    }
}
