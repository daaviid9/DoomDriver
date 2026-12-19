using DoomDriver.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Editor tool that restyles the existing PausePanel in EnviromentScene to match the
/// compact DoomDriver menu card aesthetic (cream card, navy outline, offset shadow, FredokaOne).
/// Preserves the PausePanel GameObject and PauseMenuUI component so PauseController references stay intact.
/// Menu: DoomDriver/UI/Rebuild Pause Menu
/// </summary>
public static class PauseMenuBuilder
{
    private const string ScenePath = "Assets/_Game/Scenes/EnviromentScene.unity";
    private const string FontPath = "Assets/_Game/UI/Fonts/FredokaOne-Regular SDF.asset";
    private const string RoundedSpritePath = "Assets/_Game/UI/Sprites/RectangleRadius36.png";

    private static readonly Color Cream = Hex(0xFEF7ED);
    private static readonly Color Paper = Hex(0xFFFDF8);
    private static readonly Color Navy = Hex(0x1E1B4B);
    private static readonly Color Mint = Hex(0x34D399);
    private static readonly Color Coral = Hex(0xF4405F);
    private static readonly Color Amber = Hex(0xF59E0B);
    private static readonly Color Orange = Hex(0xF97316);
    private static readonly Color BackdropDim = new Color(0.03f, 0.03f, 0.10f, 0.84f);

    private static TMP_FontAsset font;
    private static Sprite rounded;

    [MenuItem("DoomDriver/UI/Rebuild Pause Menu")]
    public static void Rebuild()
    {
        if (SceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        rounded = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedSpritePath);

        var pauseUI = Object.FindFirstObjectByType<PauseMenuUI>(FindObjectsInactive.Include);
        if (pauseUI == null)
        {
            Debug.LogError("[PauseMenuBuilder] PauseMenuUI not found in EnviromentScene.");
            return;
        }

        Transform panel = pauseUI.transform;
        var panelRt = (RectTransform)panel;
        panelRt.anchorMin = Vector2.zero;
        panelRt.anchorMax = Vector2.one;
        panelRt.offsetMin = Vector2.zero;
        panelRt.offsetMax = Vector2.zero;
        panelRt.localScale = Vector3.one;

        // Clear only children so PauseController's reference to PausePanel stays intact.
        for (int i = panel.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(panel.GetChild(i).gameObject);

        if (!panel.TryGetComponent(out Image dimImg))
            dimImg = panel.gameObject.AddComponent<Image>();
        dimImg.sprite = null;
        dimImg.color = BackdropDim;
        dimImg.raycastTarget = true;

        // Centered compact card
        var card = UI("PauseCard", panel);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = Vector2.zero;
        card.sizeDelta = new Vector2(380f, 0f);

        AddImage(card.gameObject, Cream, rounded, 1.5f, raycast: true);
        AddOutline(card.gameObject, Navy, 3.5f);
        AddShadow(card.gameObject, Amber, new Vector2(0f, -7f));

        var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(24, 24, 20, 22);
        vlg.spacing = 10f;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var fitter = card.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        AddText(card, "Kicker", "SHIFT PAUSED", 13, Orange, TextAlignmentOptions.Center, bold: true);
        AddText(card, "Title", "Paused", 34, Navy, TextAlignmentOptions.Center, bold: true);

        Spacer(card, 3f);

        var resumeBtn = CreateButton(card, "ResumeButton", "RESUME", Mint, Navy, 52f, 20f);
        var mainMenuBtn = CreateButton(card, "MainMenuButton", "MAIN MENU", Paper, Navy, 46f, 18f);
        var quitBtn = CreateButton(card, "QuitButton", "QUIT GAME", Coral, Color.white, 46f, 18f);

        var so = new SerializedObject(pauseUI);
        Set(so, "resumeButton", resumeBtn);
        Set(so, "mainMenuButton", mainMenuBtn);
        Set(so, "quitButton", quitBtn);
        so.ApplyModifiedPropertiesWithoutUndo();

        LayoutRebuilder.ForceRebuildLayoutImmediate(card);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("[PauseMenuBuilder] Pause menu rebuilt and EnviromentScene saved.");
    }

    private static Button CreateButton(Transform parent, string name, string label, Color bg, Color fg, float height, float fontSize)
    {
        var rt = UI(name, parent);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;

        var img = AddImage(rt.gameObject, bg, rounded, 2.2f, raycast: true);
        AddOutline(rt.gameObject, Navy, 2.5f);
        AddShadow(rt.gameObject, Navy, new Vector2(0f, -4f));

        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        colors.selectedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
        colors.pressedColor = new Color(0.76f, 0.76f, 0.76f, 1f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        var txt = AddText(rt, "Label", label, fontSize, fg, TextAlignmentOptions.Center, bold: true);
        txt.rectTransform.anchorMin = Vector2.zero;
        txt.rectTransform.anchorMax = Vector2.one;
        txt.rectTransform.offsetMin = new Vector2(12f, 0f);
        txt.rectTransform.offsetMax = new Vector2(-12f, -2f);
        return button;
    }

    private static RectTransform UI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image AddImage(GameObject go, Color color, Sprite sprite, float ppuMultiplier, bool raycast = false)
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

    private static void Spacer(Transform parent, float height)
    {
        var le = UI("Spacer", parent).gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;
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
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private static void Set(SerializedObject so, string prop, Object value)
    {
        var p = so.FindProperty(prop);
        if (p == null)
        {
            Debug.LogWarning($"[PauseMenuBuilder] Property '{prop}' not found on {so.targetObject.GetType().Name}.");
            return;
        }
        p.objectReferenceValue = value;
    }

    private static Color Hex(int rgb) =>
        new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
}
