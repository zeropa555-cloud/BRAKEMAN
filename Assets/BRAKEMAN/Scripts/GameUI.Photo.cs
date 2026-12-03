// ============================================================================
// BRAKEMAN: Son Sefer · GameUI.Photo.cs
// Mekanik: Fotoğraf modu [P]: oyun durmaz, kamera oyuncunun etrafında uçar, arayüz gizlenir,
//          filtreler.
// Neden:   Çok oyunculu oyunda bile paylaşılabilir anlar yakalamak için.
// ============================================================================

using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UiKit;

/// <summary>
/// GameUI: FOTOĞRAF MODU [P] — herkes kullanabilir. Oyun durmaz (çok oyunculu); kamera oyuncunun etrafında
/// serbestçe uçar (en fazla ~28 m), arayüz gizlenir. Filtreler, yakınlaştırma, yatırma, arka plan bulanıklığı,
/// BRAKEMAN damgası. Sol tık çeker → Resimler/BRAKEMAN.
/// </summary>
public partial class GameUI
{
    GameObject photoRoot;
    CanvasGroup photoGuides;       // çekimde gizlenen her şey (çerçeve, ızgara, yardım)
    GameObject photoGrid, photoHelp, photoMark;
    Text photoFilter, photoInfo;
    Image photoFlash;
    RawImage photoThumb;
    RectTransform photoThumbCard;
    Texture2D photoLast;
    float photoFlashA, photoThumbUntil;
    bool photoMode, photoBusy;

    void BuildPhoto()
    {
        var go = new GameObject("PhotoCanvas", typeof(Canvas), typeof(CanvasScaler));
        go.layer = 5;
        go.transform.SetParent(transform, false);
        var cv = go.GetComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = 20;
        var sc = go.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.matchWidthOrHeight = 0.5f;
        photoRoot = go;
        var root = go.transform;

        // ---- çekimde gizlenen kılavuzlar
        var guides = new GameObject("Guides", typeof(RectTransform)).GetComponent<RectTransform>();
        guides.SetParent(root, false);
        guides.Fill();
        photoGuides = guides.gameObject.AddComponent<CanvasGroup>();
        photoGuides.blocksRaycasts = false;

        // köşe çerçeveleri (vizör)
        var cc = new Color(1f, 1f, 1f, 0.75f);
        Vector2[] corners = { TL, TR, BL, BR };
        foreach (var c in corners)
        {
            float sx = c.x < 0.5f ? 1f : -1f, sy = c.y < 0.5f ? 1f : -1f;
            var h = Img(guides, "CornerH", null, cc);
            h.rectTransform.Place(c, c, new Vector2(sx * 60f, sy * 60f), new Vector2(70f, 4f));
            var v = Img(guides, "CornerV", null, cc);
            v.rectTransform.Place(c, c, new Vector2(sx * 60f, sy * 60f), new Vector2(4f, 70f));
        }
        // üçte bir ızgarası [G]
        photoGrid = new GameObject("Grid", typeof(RectTransform));
        photoGrid.transform.SetParent(guides, false);
        ((RectTransform)photoGrid.transform).Fill();
        for (int i = 1; i <= 2; i++)
        {
            var gv = Img(photoGrid.transform, "GV", null, new Color(1f, 1f, 1f, 0.22f));
            gv.rectTransform.anchorMin = new Vector2(i / 3f, 0f); gv.rectTransform.anchorMax = new Vector2(i / 3f, 1f);
            gv.rectTransform.sizeDelta = new Vector2(2f, 0f); gv.rectTransform.anchoredPosition = Vector2.zero;
            var gh = Img(photoGrid.transform, "GH", null, new Color(1f, 1f, 1f, 0.22f));
            gh.rectTransform.anchorMin = new Vector2(0f, i / 3f); gh.rectTransform.anchorMax = new Vector2(1f, i / 3f);
            gh.rectTransform.sizeDelta = new Vector2(0f, 2f); gh.rectTransform.anchoredPosition = Vector2.zero;
        }
        photoGrid.SetActive(false);
        // nişangah noktası (odak)
        var dot = Img(guides, "Focus", Spr("outline", 14), new Color(1f, 1f, 1f, 0.5f));
        dot.rectTransform.Center(Vector2.zero, new Vector2(34f, 34f));

        // üst: başlık + filtre
        var top = CardPanel(guides, "Top", new Color(0.03f, 0.03f, 0.035f, 0.8f), new Color(1f, 0.66f, 0.24f, 0.4f));
        top.Place(TC, TC, new Vector2(0f, -40f), new Vector2(560f, 64f));
        var ic = IconImg(top, "camera", Accent, 30f);
        ic.rectTransform.Place(ML, ML, new Vector2(18f, 0f), new Vector2(30f, 30f));
        var t = Label(top, "Title", "FOTOĞRAF MODU", Head, 36, Ink);
        t.rectTransform.Place(ML, ML, new Vector2(60f, 0f), new Vector2(240f, 50f));
        photoFilter = Label(top, "Filter", "", Bold, 24, Accent, TextAnchor.MiddleRight);
        photoFilter.rectTransform.Place(MR, MR, new Vector2(-20f, 0f), new Vector2(260f, 40f));
        photoInfo = Label(guides, "Info", "", Body, 20, Muted, TextAnchor.MiddleCenter);
        photoInfo.rectTransform.Place(TC, TC, new Vector2(0f, -110f), new Vector2(900f, 28f));

        // alt: tuşlar
        var help = CardPanel(guides, "Help", new Color(0.03f, 0.03f, 0.035f, 0.82f), new Color(1f, 1f, 1f, 0.1f));
        help.Place(BC, BC, new Vector2(0f, 34f), new Vector2(1500f, 118f));
        photoHelp = help.gameObject;
        var keys = new (string[] k, string w)[]
        {
            (new[] { "Sol tık" }, "Çek"), (new[] { "Tab" }, "Filtre"), (new[] { "Z", "X" }, "Yakınlaştır"),
            (new[] { "C", "V" }, "Yatır  ·  R sıfırla"), (new[] { "B" }, "Arka plan bulanık"),
            (new[] { "W", "A", "S", "D" }, "Uç  ·  E/Q yukarı/aşağı"), (new[] { "G" }, "Izgara"), (new[] { "L" }, "Logo damgası"),
            (new[] { "H" }, "Yardımı gizle"), (new[] { "P" }, "Çık"),
        };
        for (int i = 0; i < keys.Length; i++)
            KeyRow(help, keys[i].k, keys[i].w, new Vector2(24f + (i % 5) * 296f, -14f - (i / 5) * 50f));

        // ---- BRAKEMAN damgası (fotoğrafa girer)
        var mark = new GameObject("Watermark", typeof(RectTransform)).GetComponent<RectTransform>();
        mark.SetParent(root, false);
        mark.Place(BR, BR, new Vector2(-36f, 30f), new Vector2(330f, 90f));
        photoMark = mark.gameObject;
        var em = Img(mark, "Emblem", Spr("logo_emblem"), new Color(1f, 1f, 1f, 0.85f));
        em.preserveAspect = true;
        em.rectTransform.Place(MR, MR, Vector2.zero, new Vector2(86f, 86f));
        var mt = Label(mark, "Name", "BRAKEMAN", Head, 52, new Color(1f, 1f, 1f, 0.88f), TextAnchor.MiddleRight);
        mt.rectTransform.Place(MR, MR, new Vector2(-96f, 6f), new Vector2(240f, 56f));
        var ms = Label(mark, "Sub", "SON SEFER", Bold, 18, new Color(1f, 0.66f, 0.24f, 0.9f), TextAnchor.MiddleRight);
        ms.rectTransform.Place(MR, MR, new Vector2(-98f, -28f), new Vector2(240f, 22f));

        // ---- flaş + küçük önizleme
        photoFlash = Img(root, "Flash", null, new Color(1f, 1f, 1f, 0f));
        photoFlash.rectTransform.Fill();
        photoThumbCard = CardPanel(root, "Thumb", new Color(0.03f, 0.03f, 0.035f, 0.92f), new Color(1f, 0.66f, 0.24f, 0.6f));
        photoThumbCard.Place(BL, BL, new Vector2(36f, 170f), new Vector2(340f, 236f));
        photoThumb = new GameObject("Img", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        photoThumb.transform.SetParent(photoThumbCard, false);
        photoThumb.rectTransform.Fill(10f, 40f, 10f, 10f);
        photoThumb.raycastTarget = false;
        var tl = Label(photoThumbCard, "Saved", "Kaydedildi · Resimler/BRAKEMAN", Bold, 18, Ink, TextAnchor.MiddleCenter);
        tl.rectTransform.Place(BC, BC, new Vector2(0f, 6f), new Vector2(320f, 28f));
        photoThumbCard.gameObject.SetActive(false);

        photoRoot.SetActive(false);
    }

    bool photoMarkOn = true;

    /// <summary>P ile aç / kapa. Açıkken Esc de kapatır. true dönerse Esc yutuldu.</summary>
    bool HandlePhoto(bool playing, Keyboard kb, bool esc)
    {
        if (photoRoot == null) return false;
        bool menus = paused || devOpen || mapOpen || upgradesOpen || shopOpen || lootBigOpen || settingsOpen || cookDish != Dish.Yok;
        bool pPressed = kb != null && kb.pKey.wasPressedThisFrame;

        if (photoMode && (!playing || !DevFreeCam.Photo || (esc || pPressed) && !photoBusy))
        {
            ExitPhoto();
            return esc;
        }
        if (!photoMode && playing && pPressed && !menus && !DevFreeCam.Active && PlayerController.Local != null)
        {
            DevFreeCam.Toggle(true);
            if (DevFreeCam.Photo)
            {
                photoMode = true;
                photoRoot.SetActive(true);
                SetHidden(true);
                PhotoFx.SetActive(true);
                photoGuides.alpha = 1f;
            }
        }
        if (photoMode) UpdatePhoto(kb);
        else if (photoFlashA > 0f || photoThumbCard.gameObject.activeSelf) UpdatePhotoFade();
        return false;
    }

    void ExitPhoto()
    {
        photoMode = false;
        if (DevFreeCam.Photo) DevFreeCam.Toggle();
        PhotoFx.SetActive(false);
        SetHidden(uiHidden);
        photoRoot.SetActive(false);
        photoThumbCard.gameObject.SetActive(false);
        photoFlashA = 0f;
    }

    void UpdatePhoto(Keyboard kb)
    {
        float dt = Time.unscaledDeltaTime;
        var mouse = Mouse.current;
        if (kb != null && !photoBusy)
        {
            if (kb.tabKey.wasPressedThisFrame) { PhotoFx.Next(kb.leftShiftKey.isPressed ? -1 : 1); GameAudio.Play2D("ui_click", 0.3f); }
            for (int i = 0; i < PhotoFx.Names.Length && i < 9; i++)
                if (kb[Key.Digit1 + i].wasPressedThisFrame) PhotoFx.Apply(i);
            if (kb.zKey.isPressed) DevFreeCam.FovOffset -= 30f * dt;
            if (kb.xKey.isPressed) DevFreeCam.FovOffset += 30f * dt;
            if (kb.cKey.isPressed) DevFreeCam.Roll += 25f * dt;
            if (kb.vKey.isPressed) DevFreeCam.Roll -= 25f * dt;
            DevFreeCam.FovOffset = Mathf.Clamp(DevFreeCam.FovOffset, -60f, 40f);
            DevFreeCam.Roll = Mathf.Clamp(DevFreeCam.Roll, -45f, 45f);
            if (kb.rKey.wasPressedThisFrame) { DevFreeCam.Roll = 0f; DevFreeCam.FovOffset = 0f; }
            if (kb.bKey.wasPressedThisFrame) PhotoFx.ToggleBlur();
            if (kb.gKey.wasPressedThisFrame) photoGrid.SetActive(!photoGrid.activeSelf);
            if (kb.lKey.wasPressedThisFrame) photoMarkOn = !photoMarkOn;
            if (kb.hKey.wasPressedThisFrame) photoHelp.SetActive(!photoHelp.activeSelf);
        }
        photoMark.SetActive(photoMarkOn);

        // odak: ekranın ortasındaki nesne
        var cam = DevFreeCam.Cam;
        if (cam != null && PhotoFx.Blur)
        {
            var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            PhotoFx.Focus(Physics.Raycast(ray, out var hit, 300f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 40f);
        }

        photoFilter.text = Up(PhotoFx.Names[PhotoFx.Filter]);
        float fov = cam != null ? cam.fieldOfView : 60f;
        photoInfo.text = $"Görüş {fov:0}°   ·   Yatış {DevFreeCam.Roll:0}°   ·   Bulanık arka plan {(PhotoFx.Blur ? "açık" : "kapalı")}   ·   Damga {(photoMarkOn ? "açık" : "kapalı")}";

        if (!photoBusy && mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked)
            StartCoroutine(CapturePhoto());
        UpdatePhotoFade();
    }

    void UpdatePhotoFade()
    {
        photoFlashA = Mathf.MoveTowards(photoFlashA, 0f, Time.unscaledDeltaTime * 2.5f);
        photoFlash.color = new Color(1f, 1f, 1f, photoFlashA);
        bool thumb = Time.unscaledTime < photoThumbUntil && photoLast != null;
        if (photoThumbCard.gameObject.activeSelf != thumb) photoThumbCard.gameObject.SetActive(thumb);
    }

    IEnumerator CapturePhoto()
    {
        photoBusy = true;
        photoGuides.alpha = 0f;                       // kılavuzlar fotoğrafa girmesin
        photoThumbCard.gameObject.SetActive(false);
        photoFlash.color = new Color(1f, 1f, 1f, 0f);
        yield return null;                            // arayüz güncellensin
        yield return new WaitForEndOfFrame();
        Texture2D shot = null;
        try
        {
            shot = ScreenCapture.CaptureScreenshotAsTexture();
            string dir = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures), "BRAKEMAN");
            System.IO.Directory.CreateDirectory(dir);
            string path = System.IO.Path.Combine(dir, $"BRAKEMAN_foto_{System.DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
            System.IO.File.WriteAllBytes(path, shot.EncodeToPNG());
            Debug.Log("[BRAKEMAN] Fotoğraf: " + path);
        }
        catch (System.Exception e) { Debug.LogWarning("[BRAKEMAN] Fotoğraf kaydedilemedi: " + e.Message); }

        photoGuides.alpha = 1f;
        if (shot != null)
        {
            if (photoLast != null) Destroy(photoLast);
            photoLast = shot;
            photoThumb.texture = shot;
            photoThumbUntil = Time.unscaledTime + 3f;
        }
        photoFlashA = 0.85f;
        GameAudio.Play2D("camera_shutter", 0.8f);
        yield return new WaitForSecondsRealtime(0.25f);
        photoBusy = false;
    }
}
