using System.IO;
using DoomDriver.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Editor tool that rebuilds the LoadingScreenMenu Canvas in the in-game "DoomDriver Phone OS" style:
/// mint background with a drifting dot pattern, cream cards with navy outlines and offset shadows,
/// a shift card with live career stats, app-style tiles, a floating lock-screen phone,
/// matching modals and an animated async loading screen.
/// Menu: DoomDriver/UI/Rebuild Main Menu
/// </summary>
public static class MainMenuBuilder
{
    private const string ScenePath = "Assets/_Game/Scenes/LoadingScreenMenu.unity";
    private const string FontPath = "Assets/_Game/UI/Fonts/FredokaOne-Regular SDF.asset";
    private const string RoundedSpritePath = "Assets/_Game/UI/Sprites/RectangleRadius36.png";
    private const string ScooterPath = "Assets/_Game/Textures/ImageIcons/scooter.png";
    private const string PiggyPath = "Assets/_Game/Textures/ImageIcons/piggy.png";
    private const string WrenchPath = "Assets/_Game/Textures/ImageIcons/wrench.png";
    private const string BackgroundSpritePath = "Assets/_Game/UI/Sprites/MainMenuBackground.png";
    private const string WhiteSpritePath = "Assets/_Game/UI/Sprites/MainMenuWhite.png";
    private const string DotsTexturePath = "Assets/_Game/UI/Sprites/MainMenuDots.png";

    // In-game Phone OS palette
    private static readonly Color Cream = Hex(0xFEF7ED);
    private static readonly Color Paper = Hex(0xFFFDF8);
    private static readonly Color Navy = Hex(0x1E1B4B);
    private static readonly Color NavySoft = new Color(0.118f, 0.106f, 0.294f, 0.7f);
    private static readonly Color NavyLine = new Color(0.118f, 0.106f, 0.294f, 0.22f);
    private static readonly Color Slate = Hex(0x64748B);
    private static readonly Color Mint = Hex(0x34D399);
    private static readonly Color MintDark = Hex(0x059669);
    private static readonly Color MintLight = Hex(0xA7F3D0);
    private static readonly Color Coral = Hex(0xF4405F);
    private static readonly Color Pink = Hex(0xFBCFE8);
    private static readonly Color Amber = Hex(0xF59E0B);
    private static readonly Color AmberLight = Hex(0xFDE68A);
    private static readonly Color Orange = Hex(0xF97316);
    private static readonly Color StatTile = Hex(0xF8FAFC);

    private static TMP_FontAsset font;
    private static Sprite rounded;
    private static Sprite white;
    private static Sprite scooter;
    private static Sprite piggy;
    private static Sprite wrench;

    [MenuItem("DoomDriver/UI/Rebuild Main Menu")]
    public static void Rebuild()
    {
        if (SceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        rounded = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedSpritePath);
        scooter = AssetDatabase.LoadAssetAtPath<Sprite>(ScooterPath);
        piggy = AssetDatabase.LoadAssetAtPath<Sprite>(PiggyPath);
        wrench = AssetDatabase.LoadAssetAtPath<Sprite>(WrenchPath);
        white = EnsureSprite(WhiteSpritePath, BuildWhiteTexture());
        Sprite background = EnsureSprite(BackgroundSpritePath, BuildBackgroundTexture(), overwrite: true);
        Texture2D dots = EnsureTiledTexture(DotsTexturePath, BuildDotsTexture(), overwrite: true);

        var loadingManager = Object.FindFirstObjectByType<LoadingScreenManager>(FindObjectsInactive.Include);
        if (loadingManager == null)
        {
            Debug.LogError("[MainMenuBuilder] LoadingScreenManager not found in scene.");
            return;
        }

        Canvas canvas = FindRootCanvas();
        if (canvas == null)
        {
            Debug.LogError("[MainMenuBuilder] Root Canvas not found in scene.");
            return;
        }

        ConfigureCanvas(canvas);
        Transform root = canvas.transform;
        for (int i = root.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(root.GetChild(i).gameObject);

        // ================= Background =================
        BuildBackdrop(root, "Backdrop", background, dots, out Image displayImage, out Image secondaryImage, loadingManager);

        // ================= Menu panel =================
        var menuPanel = Stretch(UI("MenuPanel", root));
        var menuGroup = menuPanel.gameObject.AddComponent<CanvasGroup>();

        // ---------- Centered compact column ----------
        var center = UI("CenterColumn", menuPanel);
        center.anchorMin = center.anchorMax = center.pivot = new Vector2(0.5f, 0.5f);
        center.anchoredPosition = new Vector2(0f, 8f);
        center.sizeDelta = new Vector2(680f, 0f);
        AddVertical(center.gameObject, new RectOffset(0, 0, 0, 0), 12f);
        AddFitter(center.gameObject);

        var title = AddText(center, "TitleText", "DOOMDRIVER", 96, Cream, TextAlignmentOptions.Center, bold: true);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        AddOutline(title.gameObject, Navy, 4f);
        AddShadow(title.gameObject, Navy, new Vector2(0f, -8f));

        var tagline = AddText(center, "TaglineText", "Deliver fast. Scroll faster. Don't crash.", 22, Cream, TextAlignmentOptions.Center);
        tagline.textWrappingMode = TextWrappingModes.NoWrap;
        AddShadow(tagline.gameObject, Navy, new Vector2(0f, -3f));
        Spacer(center, 6f);

        // ---------- Compact Shift card ----------
        var card = UI("ShiftCard", center);
        AddImage(card.gameObject, Cream, rounded, 1.5f, raycast: true);
        AddOutline(card.gameObject, Navy, 4f);
        AddShadow(card.gameObject, Amber, new Vector2(0f, -8f));
        AddVertical(card.gameObject, new RectOffset(24, 24, 18, 20), 10f);

        var topRow = UI("TopRow", card);
        AddLayout(topRow.gameObject, 34f);

        var statusText = AddText(topRow, "StatusText", "SAVE FOUND • READY", 16, Orange, TextAlignmentOptions.Left, bold: true);
        statusText.rectTransform.anchorMin = new Vector2(0f, 0f);
        statusText.rectTransform.anchorMax = new Vector2(0.75f, 1f);
        statusText.rectTransform.offsetMin = Vector2.zero;
        statusText.rectTransform.offsetMax = Vector2.zero;

        var dayChip = UI("DayChip", topRow);
        dayChip.anchorMin = dayChip.anchorMax = dayChip.pivot = new Vector2(1f, 0.5f);
        dayChip.sizeDelta = new Vector2(108f, 32f);
        AddImage(dayChip.gameObject, Navy, rounded, 2f);
        var dayChipText = AddText(dayChip, "DayChipText", "DAY 1", 16, Cream, TextAlignmentOptions.Center, bold: true);
        Fill(dayChipText.rectTransform, 0f, 0f, 0f, 0f);

        var heroTitle = AddText(card, "HeroTitle", "Back on the road?", 34, Navy, TextAlignmentOptions.Left, bold: true);

        var statsRow = UI("StatsRow", card);
        AddLayout(statsRow.gameObject, 66f);
        AddHorizontal(statsRow.gameObject, 10f);
        var walletValue = StatTileView(statsRow, "WalletTile", "WALLET", "€0.00", MintDark);
        var bestValue = StatTileView(statsRow, "BestDayTile", "BEST DAY", "Day 1", Navy);
        var deliveredValue = StatTileView(statsRow, "DeliveredTile", "DELIVERED", "0", Orange);

        Spacer(card, 2f);
        var continueButton = PrimaryButton(card, "ContinueButton", "CONTINUE SHIFT  →", Mint, Navy, 62f, 24f, out TMP_Text continueLabel, centered: true);

        Spacer(center, 14f);

        // ---------- Compact horizontal secondary buttons (desktop menu style, not phone app tiles) ----------
        var buttonRow = UI("SecondaryButtonRow", center);
        AddLayout(buttonRow.gameObject, 52f);
        AddHorizontal(buttonRow.gameObject, 14f);
        var newGameButton = PrimaryButton(buttonRow, "NewGameButton", "NEW GAME", Paper, Navy, 52f, 19f, out _, centered: true);
        var settingsButton = PrimaryButton(buttonRow, "SettingsButton", "SETTINGS", Paper, Navy, 52f, 19f, out _, centered: true);
        var quitButton = PrimaryButton(buttonRow, "QuitButton", "QUIT", Coral, Color.white, 52f, 19f, out _, centered: true);

        // ---------- Footer hint ----------
        Spacer(center, 2f);
        var hint = AddText(center, "KeyboardHintText", "W / S  navigate     •     ENTER  select     •     ESC  back", 16, Cream, TextAlignmentOptions.Center, bold: true);
        AddShadow(hint.gameObject, Navy, new Vector2(0f, -2f));

        // ================= Confirm New Game modal =================
        var confirmModal = ModalRoot(root, "ConfirmNewGameModal");
        var confirmCard = ModalCard(confirmModal, "ConfirmCard", 640f, Coral);
        AddText(confirmCard, "Kicker", "CAREFUL, COURIER", 18, Coral, TextAlignmentOptions.Left, bold: true);
        AddText(confirmCard, "Title", "Start a new career?", 42, Navy, TextAlignmentOptions.Left, bold: true);
        AddText(confirmCard, "Body", "Your current day, wallet, bills and upgrades will be erased. Audio settings stay saved.", 21, Slate, TextAlignmentOptions.Left);
        Spacer(confirmCard, 6f);
        var confirmRow = UI("ButtonRow", confirmCard);
        AddLayout(confirmRow.gameObject, 72f);
        AddHorizontal(confirmRow.gameObject, 18f);
        var cancelButton = PrimaryButton(confirmRow, "CancelResetButton", "CANCEL", Paper, Navy, 72f, 24f, out _, centered: true);
        var confirmButton = PrimaryButton(confirmRow, "ConfirmResetButton", "ERASE & START", Coral, Color.white, 72f, 24f, out _, centered: true);
        confirmModal.gameObject.SetActive(false);

        // ================= Settings modal =================
        var settingsModal = ModalRoot(root, "SettingsModal");
        var settingsCard = ModalCard(settingsModal, "SettingsCard", 520f, Amber);
        var settingsLayout = settingsCard.GetComponent<VerticalLayoutGroup>();
        settingsLayout.padding = new RectOffset(26, 26, 22, 26);
        settingsLayout.spacing = 10f;
        AddText(settingsCard, "Kicker", "PREFERENCES", 15, Orange, TextAlignmentOptions.Left, bold: true);
        AddText(settingsCard, "Title", "Settings", 32, Navy, TextAlignmentOptions.Left, bold: true);
        var masterSlider = VolumeRow(settingsCard, "MasterRow", "Master volume", Mint, out TMP_Text masterValue);
        var musicSlider = VolumeRow(settingsCard, "MusicRow", "Menu music", Amber, out TMP_Text musicValue);
        var reelsSlider = VolumeRow(settingsCard, "ReelsRow", "DoomTok reels", Coral, out TMP_Text reelsValue);
        Spacer(settingsCard, 4f);
        var closeSettings = PrimaryButton(settingsCard, "CloseSettingsButton", "DONE", Mint, Navy, 56f, 22f, out _, centered: true);
        settingsModal.gameObject.SetActive(false);

        // ================= Loading panel =================
        var loadingPanel = Stretch(UI("LoadingPanel", root));
        BuildBackdrop(loadingPanel, "LoadingBackdrop", background, dots, out _, out _, null).GetComponent<Image>().raycastTarget = true;

        var loadCard = ModalCard(loadingPanel, "LoadingCard", 740f, Amber);
        var loadLayout = loadCard.GetComponent<VerticalLayoutGroup>();
        loadLayout.padding = new RectOffset(36, 36, 28, 30);
        loadLayout.spacing = 12f;

        var loadTopRow = UI("LoadingTopRow", loadCard);
        AddLayout(loadTopRow.gameObject, 38f);
        var loadKicker = AddText(loadTopRow, "Kicker", "CLOCKING IN", 17, Orange, TextAlignmentOptions.Left, bold: true);
        loadKicker.rectTransform.anchorMin = Vector2.zero;
        loadKicker.rectTransform.anchorMax = new Vector2(0.75f, 1f);
        loadKicker.rectTransform.offsetMin = Vector2.zero;
        loadKicker.rectTransform.offsetMax = Vector2.zero;

        var pctPill = UI("PercentPill", loadTopRow);
        pctPill.anchorMin = pctPill.anchorMax = pctPill.pivot = new Vector2(1f, 0.5f);
        pctPill.sizeDelta = new Vector2(96f, 38f);
        AddImage(pctPill.gameObject, Mint, rounded, 2f);
        AddOutline(pctPill.gameObject, Navy, 2.5f);
        var percent = AddText(pctPill, "LoadingPercentText", "0%", 20, Navy, TextAlignmentOptions.Center, bold: true);
        Fill(percent.rectTransform, 0f, 0f, 0f, 0f);

        AddText(loadCard, "Title", "Heading to the depot...", 38, Navy, TextAlignmentOptions.Left, bold: true);
        Spacer(loadCard, 66f); // room for the scooter riding above the bar

        var track = UI("LoadingBarTrack", loadCard);
        AddLayout(track.gameObject, 34f);
        AddImage(track.gameObject, Paper, rounded, 2.5f);
        AddOutline(track.gameObject, Navy, 3f);
        AddShadow(track.gameObject, Navy, new Vector2(0f, -5f));
        var fillRt = UI("LoadingBarFill", track);
        Fill(fillRt, 6f, 6f, 6f, 6f);
        var fill = AddImage(fillRt.gameObject, Mint, white);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = 0;
        fill.fillAmount = 0f;

        var runner = UI("LoadingRunner", track);
        runner.anchorMin = runner.anchorMax = new Vector2(0f, 1f);
        runner.pivot = new Vector2(0.5f, 0f);
        runner.anchoredPosition = new Vector2(0f, 8f);
        runner.sizeDelta = new Vector2(78f, 78f);
        var runnerImg = AddImage(runner.gameObject, Color.white, scooter);
        runnerImg.preserveAspect = true;
        var bump = runner.gameObject.AddComponent<FloatingUI>();
        bump.amplitude = 3f;
        bump.speed = 18f;

        Spacer(loadCard, 4f);

        var tipPill = UI("TipPill", loadCard);
        AddLayout(tipPill.gameObject, 52f);
        AddImage(tipPill.gameObject, StatTile, rounded, 2.5f);
        AddOutline(tipPill.gameObject, NavyLine, 2f);
        var tip = AddText(tipPill, "LoadingTipText", "Warming up the clunker...", 18, Slate, TextAlignmentOptions.Center);
        tip.fontStyle = FontStyles.Italic;
        Fill(tip.rectTransform, 20f, 0f, 20f, 0f);
        loadingPanel.gameObject.SetActive(false);

        // ================= Intro fade =================
        var fade = Stretch(UI("FadeOverlay", root));
        var fadeImg = AddImage(fade.gameObject, Navy);

        // ================= Wiring =================
        if (!canvas.TryGetComponent(out MainMenuUIController controller))
            controller = canvas.gameObject.AddComponent<MainMenuUIController>();
        var cso = new SerializedObject(controller);
        Set(cso, "loadingManager", loadingManager);
        Set(cso, "continueButton", continueButton);
        Set(cso, "careerBadgeText", null);
        Set(cso, "newGameButton", newGameButton);
        Set(cso, "settingsButton", settingsButton);
        Set(cso, "quitButton", quitButton);
        Set(cso, "careerStatsText", null);
        Set(cso, "continueLabelText", continueLabel);
        Set(cso, "heroStatusText", statusText);
        Set(cso, "heroTitleText", heroTitle);
        Set(cso, "dayChipText", dayChipText);
        Set(cso, "walletValueText", walletValue);
        Set(cso, "bestDayValueText", bestValue);
        Set(cso, "deliveriesValueText", deliveredValue);
        Set(cso, "confirmNewGameModal", confirmModal.gameObject);
        Set(cso, "confirmResetButton", confirmButton);
        Set(cso, "cancelResetButton", cancelButton);
        Set(cso, "settingsModal", settingsModal.gameObject);
        Set(cso, "masterVolumeSlider", masterSlider);
        Set(cso, "masterVolumeValueText", masterValue);
        Set(cso, "musicVolumeSlider", musicSlider);
        Set(cso, "musicVolumeValueText", musicValue);
        Set(cso, "reelsVolumeSlider", reelsSlider);
        Set(cso, "reelsVolumeValueText", reelsValue);
        Set(cso, "closeSettingsButton", closeSettings);
        cso.ApplyModifiedPropertiesWithoutUndo();

        var lso = new SerializedObject(loadingManager);
        Set(lso, "fadeOverlay", fadeImg);
        Set(lso, "menuPanel", menuGroup);
        Set(lso, "displayImage", displayImage);
        Set(lso, "secondaryDisplayImage", secondaryImage);
        Set(lso, "loadingPanel", loadingPanel.gameObject);
        Set(lso, "loadingBarFill", fill);
        Set(lso, "loadingRunner", runner);
        Set(lso, "loadingPercentText", percent);
        Set(lso, "loadingTipText", tip);
        lso.ApplyModifiedPropertiesWithoutUndo();

        LayoutRebuilder.ForceRebuildLayoutImmediate(center);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("[MainMenuBuilder] Main menu rebuilt (centered Phone OS + rotating slideshow) and scene saved.");
    }

    // ===================== Composite views =====================

    private static readonly string[] DefaultSlideshowGuids =
    {
        "8e7be39785d501143b92d26d8f9ee079",
        "b1112db4326df1740bc1d7843b7d046d",
        "75043ca40dacda449acfb99349b3a7e6",
        "144fc8942b02cc6408072d59045a007f",
        "7471e121b3660734294463b5abe86290",
    };

    private static void RestoreSlideshowSpritesIfMissing(LoadingScreenManager manager)
    {
        if (manager == null) return;
        if (manager.loadingSprites == null)
            manager.loadingSprites = new System.Collections.Generic.List<Sprite>();
        manager.loadingSprites.RemoveAll(s => s == null);
        if (manager.loadingSprites.Count > 0) return;

        foreach (var guid in DefaultSlideshowGuids)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(guid));
            if (sprite != null) manager.loadingSprites.Add(sprite);
        }
        EditorUtility.SetDirty(manager);
    }

    private static RectTransform BuildBackdrop(Transform parent, string name, Sprite background, Texture2D dots,
        out Image displayImage, out Image secondaryImage, LoadingScreenManager loadingManager)
    {
        var bg = Stretch(UI(name, parent));
        AddImage(bg.gameObject, Color.white, background);

        // Rotating & slowly zooming background slideshow layers inside Backdrop (always behind UI).
        // Oversized slightly so mouse parallax never exposes empty screen edges.
        var slideshowRoot = UI("Slideshow", bg);
        slideshowRoot.anchorMin = Vector2.zero;
        slideshowRoot.anchorMax = Vector2.one;
        slideshowRoot.offsetMin = new Vector2(-40f, -40f);
        slideshowRoot.offsetMax = new Vector2(40f, 40f);
        var parallax = slideshowRoot.gameObject.AddComponent<UIMouseParallax>();
        parallax.parallaxAmount = 24f;
        parallax.smoothSpeed = 5f;

        displayImage = AddImage(Stretch(UI("DisplayImage", slideshowRoot)).gameObject, Color.white);
        secondaryImage = AddImage(Stretch(UI("SecondaryDisplayImage", slideshowRoot)).gameObject, new Color(1f, 1f, 1f, 0f));

        if (loadingManager != null)
        {
            RestoreSlideshowSpritesIfMissing(loadingManager);
            if (loadingManager.loadingSprites != null && loadingManager.loadingSprites.Count > 0)
            {
                Sprite first = loadingManager.loadingSprites[0];
                displayImage.sprite = first;
                secondaryImage.sprite = first;
                displayImage.preserveAspect = false;
                secondaryImage.preserveAspect = false;

                // Stronger dark navy scrim keeps centered menu crisp over rotating photos.
                var scrim = Stretch(UI("SlideshowScrim", bg));
                AddImage(scrim.gameObject, new Color(0.05f, 0.04f, 0.14f, 0.64f));
            }
            else
            {
                displayImage.gameObject.SetActive(false);
                secondaryImage.gameObject.SetActive(false);
            }
        }
        else
        {
            displayImage.gameObject.SetActive(false);
            secondaryImage.gameObject.SetActive(false);
        }

        var pattern = Stretch(UI("DotPattern", bg));
        var raw = pattern.gameObject.AddComponent<RawImage>();
        raw.texture = dots;
        raw.color = new Color(1f, 1f, 1f, 0.10f);
        raw.raycastTarget = false;
        pattern.gameObject.AddComponent<UIScrollingTexture>();
        return bg;
    }

    private static void BuildPhone(Transform parent)
    {
        var phone = UI("Phone", parent);
        phone.anchorMin = phone.anchorMax = new Vector2(1f, 0.5f);
        phone.pivot = new Vector2(0.5f, 0.5f);
        phone.anchoredPosition = new Vector2(-340f, 0f);
        phone.sizeDelta = new Vector2(460f, 880f);
        phone.localRotation = Quaternion.Euler(0f, 0f, -4f);
        AddImage(phone.gameObject, Navy, rounded, 0.7f);
        AddShadow(phone.gameObject, new Color(0.06f, 0.05f, 0.16f, 0.35f), new Vector2(16f, -16f));
        var floating = phone.gameObject.AddComponent<FloatingUI>();
        floating.amplitude = 12f;
        floating.speed = 1.1f;

        var screen = UI("Screen", phone);
        Fill(screen, 16f, 16f, 16f, 16f);
        AddImage(screen.gameObject, Cream, rounded, 1f);

        var clockSmall = AddText(screen, "StatusTime", "23:47", 18, Navy, TextAlignmentOptions.Left, bold: true);
        TopStrip(clockSmall.rectTransform, 22f, 18f, 30f);
        var signal = AddText(screen, "StatusIcons", "5G   100%", 16, Navy, TextAlignmentOptions.Right, bold: true);
        TopStrip(signal.rectTransform, 22f, 18f, 30f);

        var bigClock = AddText(screen, "LockTime", "23:47", 118, Navy, TextAlignmentOptions.Center, bold: true);
        TopStrip(bigClock.rectTransform, 70f, 0f, 140f);
        var date = AddText(screen, "LockDate", "NIGHT SHIFT  •  4 NEW ALERTS", 19, Orange, TextAlignmentOptions.Center, bold: true);
        TopStrip(date.rectTransform, 206f, 0f, 30f);

        var stack = UI("Notifications", screen);
        stack.anchorMin = new Vector2(0f, 1f);
        stack.anchorMax = new Vector2(1f, 1f);
        stack.pivot = new Vector2(0.5f, 1f);
        stack.anchoredPosition = new Vector2(0f, -262f);
        stack.sizeDelta = new Vector2(-36f, 0f);
        AddVertical(stack.gameObject, new RectOffset(0, 0, 0, 0), 14f);
        AddFitter(stack.gameObject);

        Notification(stack, "Quick-Bite", "New order nearby • €12.40 + tip", "now", MintLight, scooter, null);
        Notification(stack, "DoomTok", "3 new reels you can't miss", "1m", Coral, null, "DT");
        Notification(stack, "DoomBank", "€25.00 rent due tonight", "5m", Pink, piggy, null);
        Notification(stack, "Dispatcher", "\"Don't be late again.\"", "9m", AmberLight, null, "!");

        var homeBar = UI("HomeBar", screen);
        homeBar.anchorMin = homeBar.anchorMax = homeBar.pivot = new Vector2(0.5f, 0f);
        homeBar.anchoredPosition = new Vector2(0f, 16f);
        homeBar.sizeDelta = new Vector2(140f, 8f);
        AddImage(homeBar.gameObject, NavyLine, rounded, 8f);
    }

    private static void Notification(Transform parent, string app, string body, string time, Color iconBg, Sprite icon, string glyph)
    {
        var n = UI($"Notif_{app}", parent);
        AddLayout(n.gameObject, 96f);
        AddImage(n.gameObject, Paper, rounded, 2.5f);
        AddOutline(n.gameObject, Navy, 2f);
        AddShadow(n.gameObject, Navy, new Vector2(0f, -4f));

        var iconRt = IconSquare(n, iconBg, icon, glyph, 60f, 2.5f, glyph == "DT" ? Color.white : Navy);
        iconRt.anchorMin = iconRt.anchorMax = iconRt.pivot = new Vector2(0f, 0.5f);
        iconRt.anchoredPosition = new Vector2(16f, 0f);

        var titleText = AddText(n, "App", app, 20, Navy, TextAlignmentOptions.BottomLeft, bold: true);
        titleText.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        titleText.rectTransform.anchorMax = Vector2.one;
        titleText.rectTransform.offsetMin = new Vector2(92f, 2f);
        titleText.rectTransform.offsetMax = new Vector2(-60f, -10f);

        var bodyText = AddText(n, "Body", body, 16, Slate, TextAlignmentOptions.TopLeft);
        bodyText.rectTransform.anchorMin = Vector2.zero;
        bodyText.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        bodyText.rectTransform.offsetMin = new Vector2(92f, 6f);
        bodyText.rectTransform.offsetMax = new Vector2(-14f, -2f);
        bodyText.textWrappingMode = TextWrappingModes.NoWrap;
        bodyText.overflowMode = TextOverflowModes.Ellipsis;

        var timeText = AddText(n, "Time", time, 14, Slate, TextAlignmentOptions.TopRight, bold: true);
        timeText.rectTransform.anchorMin = timeText.rectTransform.anchorMax = timeText.rectTransform.pivot = Vector2.one;
        timeText.rectTransform.anchoredPosition = new Vector2(-14f, -12f);
        timeText.rectTransform.sizeDelta = new Vector2(60f, 22f);
    }

    private static void FloatingIcon(Transform parent, string name, Sprite icon, Color bg, Vector2 pos, float rotation, float speed, float phase)
    {
        var holder = UI(name, parent);
        holder.anchorMin = holder.anchorMax = Vector2.zero;
        holder.pivot = new Vector2(0.5f, 0.5f);
        holder.anchoredPosition = pos + new Vector2(0f, phase * 4f);
        holder.sizeDelta = new Vector2(116f, 116f);
        holder.localRotation = Quaternion.Euler(0f, 0f, rotation);
        AddImage(holder.gameObject, bg, rounded, 1.6f);
        AddOutline(holder.gameObject, Navy, 4f);
        AddShadow(holder.gameObject, Navy, new Vector2(0f, -8f));
        var f = holder.gameObject.AddComponent<FloatingUI>();
        f.amplitude = 14f;
        f.speed = speed;

        var img = UI("Icon", holder);
        Fill(img, 18f, 18f, 18f, 18f);
        var i = AddImage(img.gameObject, Color.white, icon);
        i.preserveAspect = true;
    }

    private static TMP_Text StatTileView(Transform parent, string name, string label, string value, Color valueColor)
    {
        var tile = UI(name, parent);
        AddImage(tile.gameObject, StatTile, rounded, 2.5f);
        AddOutline(tile.gameObject, NavyLine, 2f);

        var l = AddText(tile, "Label", label, 14, Slate, TextAlignmentOptions.Center, bold: true);
        l.rectTransform.anchorMin = new Vector2(0f, 0.55f);
        l.rectTransform.anchorMax = Vector2.one;
        l.rectTransform.offsetMin = new Vector2(8f, 0f);
        l.rectTransform.offsetMax = new Vector2(-8f, -10f);

        var v = AddText(tile, "Value", value, 26, valueColor, TextAlignmentOptions.Center, bold: true);
        v.rectTransform.anchorMin = Vector2.zero;
        v.rectTransform.anchorMax = new Vector2(1f, 0.6f);
        v.rectTransform.offsetMin = new Vector2(8f, 10f);
        v.rectTransform.offsetMax = new Vector2(-8f, 0f);
        v.textWrappingMode = TextWrappingModes.NoWrap;
        return v;
    }

    private static Button PrimaryButton(Transform parent, string name, string label, Color bg, Color fg,
        float height, float fontSize, out TMP_Text labelText, bool centered = false)
    {
        var rt = UI(name, parent);
        AddLayout(rt.gameObject, height);
        var img = AddImage(rt.gameObject, bg, rounded, 2f, raycast: true);
        AddOutline(rt.gameObject, Navy, 3f);
        AddShadow(rt.gameObject, Navy, new Vector2(0f, -6f));
        var button = SetupButton(rt.gameObject, img, 1.02f);

        labelText = AddText(rt, "Label", label, fontSize, fg, centered ? TextAlignmentOptions.Center : TextAlignmentOptions.Left, bold: true);
        Fill(labelText.rectTransform, centered ? 12f : 30f, 0f, 12f, 2f);
        return button;
    }

    private static Button AppTile(Transform parent, string name, string title, string subtitle, Color iconBg, Sprite icon, string glyph)
    {
        var rt = UI(name, parent);
        var img = AddImage(rt.gameObject, Paper, rounded, 1.8f, raycast: true);
        AddOutline(rt.gameObject, Navy, 3f);
        AddShadow(rt.gameObject, Navy, new Vector2(0f, -6f));
        var button = SetupButton(rt.gameObject, img, 1.04f);

        var iconRt = IconSquare(rt, iconBg, icon, glyph, 78f, 2.2f, Coral);
        iconRt.anchorMin = iconRt.anchorMax = iconRt.pivot = new Vector2(0.5f, 1f);
        iconRt.anchoredPosition = new Vector2(0f, -20f);

        var t = AddText(rt, "Title", title, 24, Navy, TextAlignmentOptions.Center, bold: true);
        t.rectTransform.anchorMin = new Vector2(0f, 0f);
        t.rectTransform.anchorMax = new Vector2(1f, 0f);
        t.rectTransform.pivot = new Vector2(0.5f, 0f);
        t.rectTransform.anchoredPosition = new Vector2(0f, 40f);
        t.rectTransform.sizeDelta = new Vector2(-16f, 32f);

        var s = AddText(rt, "Subtitle", subtitle, 15, Slate, TextAlignmentOptions.Center);
        s.rectTransform.anchorMin = new Vector2(0f, 0f);
        s.rectTransform.anchorMax = new Vector2(1f, 0f);
        s.rectTransform.pivot = new Vector2(0.5f, 0f);
        s.rectTransform.anchoredPosition = new Vector2(0f, 16f);
        s.rectTransform.sizeDelta = new Vector2(-16f, 24f);
        return button;
    }

    private static RectTransform IconSquare(Transform parent, Color bg, Sprite icon, string glyph, float size, float ppu, Color glyphColor)
    {
        var sq = UI("IconSquare", parent);
        sq.sizeDelta = new Vector2(size, size);
        AddImage(sq.gameObject, bg, rounded, ppu);
        AddOutline(sq.gameObject, Navy, 2.5f);

        if (icon != null)
        {
            var i = UI("Icon", sq);
            Fill(i, size * 0.16f, size * 0.16f, size * 0.16f, size * 0.16f);
            AddImage(i.gameObject, Color.white, icon).preserveAspect = true;
        }
        else if (!string.IsNullOrEmpty(glyph))
        {
            var g = AddText(sq, "Glyph", glyph, size * 0.36f, glyphColor, TextAlignmentOptions.Center, bold: true);
            Fill(g.rectTransform, 0f, 0f, 0f, 0f);
        }
        return sq;
    }

    private static Slider VolumeRow(Transform parent, string name, string label, Color fillColor, out TMP_Text valueText)
    {
        var row = UI(name, parent);
        AddLayout(row.gameObject, 58f);

        var lbl = AddText(row, "Label", label, 18, Navy, TextAlignmentOptions.TopLeft, bold: true);
        lbl.rectTransform.anchorMin = new Vector2(0f, 1f);
        lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
        lbl.rectTransform.pivot = new Vector2(0.5f, 1f);
        lbl.rectTransform.sizeDelta = new Vector2(-80f, 24f);
        lbl.rectTransform.anchoredPosition = new Vector2(-40f, 0f);

        valueText = AddText(row, "Value", "100%", 18, Slate, TextAlignmentOptions.TopRight, bold: true);
        var vrt = valueText.rectTransform;
        vrt.anchorMin = vrt.anchorMax = vrt.pivot = new Vector2(1f, 1f);
        vrt.sizeDelta = new Vector2(80f, 24f);
        vrt.anchoredPosition = Vector2.zero;

        var sliderGo = DefaultControls.CreateSlider(new DefaultControls.Resources());
        sliderGo.name = "Slider";
        sliderGo.layer = 5;
        var srt = (RectTransform)sliderGo.transform;
        srt.SetParent(row, false);
        srt.anchorMin = new Vector2(0f, 0f);
        srt.anchorMax = new Vector2(1f, 0f);
        srt.pivot = new Vector2(0.5f, 0f);
        srt.anchoredPosition = new Vector2(0f, 4f);
        srt.sizeDelta = new Vector2(-12f, 24f);

        var slider = sliderGo.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 1f;
        var snav = slider.navigation;
        snav.mode = Navigation.Mode.None;
        slider.navigation = snav;

        var bgImg = srt.Find("Background").GetComponent<Image>();
        StyleSliced(bgImg, StatTile, 4f);
        AddOutline(bgImg.gameObject, Navy, 2f);

        var fillImg = srt.Find("Fill Area/Fill").GetComponent<Image>();
        StyleSliced(fillImg, fillColor, 4f);

        var handleRt = (RectTransform)srt.Find("Handle Slide Area/Handle");
        handleRt.sizeDelta = new Vector2(30f, 14f);
        var handleImg = handleRt.GetComponent<Image>();
        StyleSliced(handleImg, Color.white, 3f);
        AddOutline(handleImg.gameObject, Navy, 3f);
        slider.targetGraphic = handleImg;
        return slider;
    }

    private static RectTransform ModalRoot(Transform parent, string name)
    {
        var rt = Stretch(UI(name, parent));
        AddImage(rt.gameObject, new Color(0.05f, 0.04f, 0.14f, 0.78f), null, 1f, raycast: true);
        return rt;
    }

    private static RectTransform ModalCard(Transform parent, string name, float width, Color shadowColor)
    {
        var card = UI(name, parent);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
        card.sizeDelta = new Vector2(width, 0f);
        AddImage(card.gameObject, Cream, rounded, 1.5f, raycast: true);
        AddOutline(card.gameObject, Navy, 4f);
        AddShadow(card.gameObject, shadowColor, new Vector2(0f, -12f));
        AddVertical(card.gameObject, new RectOffset(36, 36, 32, 36), 14f);
        AddFitter(card.gameObject);
        return card;
    }

    private static Button SetupButton(GameObject go, Image target, float hoverScale)
    {
        var button = go.AddComponent<Button>();
        button.targetGraphic = target;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.93f, 0.93f, 0.93f, 1f);
        colors.selectedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        var nav = button.navigation;
        nav.mode = Navigation.Mode.None; // MainMenuUIController handles keyboard navigation
        button.navigation = nav;

        var hover = go.AddComponent<ButtonHoverScale>();
        hover.hoverScaleSize = hoverScale;
        hover.scaleSpeed = 15f;
        return button;
    }

    // ===================== Low-level helpers =====================

    private static RectTransform UI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static RectTransform Stretch(RectTransform rt) => Fill(rt, 0f, 0f, 0f, 0f);

    /// <summary>Stretches to parent with left/top/right/bottom insets.</summary>
    private static RectTransform Fill(RectTransform rt, float left, float top, float right, float bottom)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }

    private static void TopStrip(RectTransform rt, float top, float sideInset, float height)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -top);
        rt.sizeDelta = new Vector2(-sideInset * 2f, height);
    }

    private static Image AddImage(GameObject go, Color color, Sprite sprite = null, float ppuMultiplier = 1f, bool raycast = false)
    {
        var img = go.AddComponent<Image>();
        img.color = color;
        img.sprite = sprite;
        img.raycastTarget = raycast;
        if (sprite != null && sprite.border != Vector4.zero)
        {
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppuMultiplier;
        }
        return img;
    }

    private static void StyleSliced(Image img, Color color, float ppu)
    {
        img.sprite = rounded;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = ppu;
        img.color = color;
    }

    private static void AddOutline(GameObject go, Color color, float distance)
    {
        var o = go.AddComponent<Outline>();
        o.effectColor = color;
        o.effectDistance = new Vector2(distance, -distance);
    }

    private static void AddShadow(GameObject go, Color color, Vector2 distance)
    {
        var s = go.AddComponent<Shadow>();
        s.effectColor = color;
        s.effectDistance = distance;
    }

    private static void AddLayout(GameObject go, float preferredHeight)
    {
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = preferredHeight;
        le.minHeight = preferredHeight;
    }

    private static void Spacer(Transform parent, float height) => AddLayout(UI("Spacer", parent).gameObject, height);

    private static void AddVertical(GameObject go, RectOffset padding, float spacing)
    {
        var v = go.AddComponent<VerticalLayoutGroup>();
        v.padding = padding;
        v.spacing = spacing;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
    }

    private static void AddHorizontal(GameObject go, float spacing)
    {
        var h = go.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = true;
    }

    private static void AddFitter(GameObject go)
    {
        var f = go.AddComponent<ContentSizeFitter>();
        f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private static TextMeshProUGUI AddText(Transform parent, string name, string text, float size, Color color,
        TextAlignmentOptions align, bool bold = false)
    {
        var rt = UI(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private static void Set(SerializedObject so, string prop, Object value)
    {
        var p = so.FindProperty(prop);
        if (p == null)
        {
            Debug.LogWarning($"[MainMenuBuilder] Property '{prop}' not found on {so.targetObject.GetType().Name}.");
            return;
        }
        p.objectReferenceValue = value;
    }

    private static Canvas FindRootCanvas()
    {
        var existing = Object.FindFirstObjectByType<MainMenuUIController>(FindObjectsInactive.Include);
        if (existing != null && existing.TryGetComponent(out Canvas c)) return c;

        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.TryGetComponent(out Canvas rootCanvas)) return rootCanvas;
        return null;
    }

    private static void ConfigureCanvas(Canvas canvas)
    {
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        if (!canvas.TryGetComponent(out CanvasScaler scaler))
            scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        if (!canvas.TryGetComponent(out GraphicRaycaster _)) canvas.gameObject.AddComponent<GraphicRaycaster>();
    }

    private static Color Hex(int rgb) =>
        new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

    // ===================== Generated textures =====================

    private static Texture2D BuildBackgroundTexture()
    {
        const int h = 256;
        var tex = new Texture2D(1, h, TextureFormat.RGBA32, false);
        Color bottom = Hex(0x0B1120);
        Color top = Hex(0x16133A);
        for (int y = 0; y < h; y++)
            tex.SetPixel(0, y, Color.Lerp(bottom, top, Mathf.SmoothStep(0f, 1f, y / (float)(h - 1))));
        tex.Apply();
        return tex;
    }

    private static Texture2D BuildDotsTexture()
    {
        const int size = 48;
        const float radius = 1.6f;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Vector2 c = new Vector2(size * 0.5f - 0.5f, size * 0.5f - 0.5f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Vector2.Distance(new Vector2(x, y), c);
            float a = Mathf.Clamp01(radius - d + 0.5f) * 0.18f;
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        return tex;
    }

    private static Texture2D BuildWhiteTexture()
    {
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        var px = new Color[16];
        for (int i = 0; i < px.Length; i++) px[i] = Color.white;
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Sprite EnsureSprite(string path, Texture2D source, bool overwrite = false)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null && !overwrite)
        {
            Object.DestroyImmediate(source);
            return existing;
        }

        WriteTexture(path, source);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Texture2D EnsureTiledTexture(string path, Texture2D source, bool overwrite = false)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null && !overwrite)
        {
            Object.DestroyImmediate(source);
            return existing;
        }

        WriteTexture(path, source);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Bilinear;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void WriteTexture(string path, Texture2D source)
    {
        File.WriteAllBytes(path, source.EncodeToPNG());
        Object.DestroyImmediate(source);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }
}
