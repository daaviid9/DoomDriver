using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using TMPro;
using DoomDriver.Economy;
using DoomDriver.Phone;

namespace DoomDriver.EditorTools
{
    /// <summary>
    /// Editor utility for setting up the Bills & Debts system in prefabs and creating test scenes.
    /// Available via DoomDriver menu in the Unity Editor.
    /// </summary>
    public static class BillsSystemSetup
    {
        public const string TestScenePath = "Assets/_Game/Scenes/_Tests/BillsSystemTest.unity";
        public const string BillCardPrefabPath = "Assets/_Game/Prefabs/Phone/BillCardItem.prefab";

        [MenuItem("DoomDriver/Economy/Create Bill Card Prefab")]
        public static GameObject CreateBillCardPrefab()
        {
            // Create root
            var cardObj = new GameObject("BillCardItem", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline), typeof(LayoutElement), typeof(BillCardView));
            var rt = cardObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(440, 130);

            var bgImage = cardObj.GetComponent<Image>();
            bgImage.color = new Color(0.12f, 0.12f, 0.15f, 0.95f);

            var outline = cardObj.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.4f);
            outline.effectDistance = new Vector2(1, -1);

            var le = cardObj.GetComponent<LayoutElement>();
            le.preferredWidth = 440;
            le.preferredHeight = 130;

            // Load TMP font
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Game/UI/Fonts/Bruno SDF.asset")
                                 ?? Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

            // Category tag (top left)
            var catObj = new GameObject("Category", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            catObj.transform.SetParent(cardObj.transform, false);
            var catRt = catObj.GetComponent<RectTransform>();
            catRt.anchorMin = new Vector2(0, 1);
            catRt.anchorMax = new Vector2(0, 1);
            catRt.pivot = new Vector2(0, 1);
            catRt.anchoredPosition = new Vector2(15, -8);
            catRt.sizeDelta = new Vector2(180, 16);
            var catText = catObj.GetComponent<TextMeshProUGUI>();
            if (font != null) catText.font = font;
            catText.fontSize = 18;
            catText.fontStyle = FontStyles.Bold;
            catText.color = new Color(0.6f, 0.65f, 0.75f, 1f);
            catText.text = "RENT";

            // Title (left middle)
            var titleObj = new GameObject("Title", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(cardObj.transform, false);
            var titleRt = titleObj.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0, 1);
            titleRt.anchorMax = new Vector2(0, 1);
            titleRt.pivot = new Vector2(0, 1);
            titleRt.anchoredPosition = new Vector2(15, -26);
            titleRt.sizeDelta = new Vector2(280, 22);
            var titleText = titleObj.GetComponent<TextMeshProUGUI>();
            if (font != null) titleText.font = font;
            titleText.fontSize = 24;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = Color.white;
            titleText.text = "Studio Apartment Rent";

            // Description (left bottom)
            var descObj = new GameObject("Description", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            descObj.transform.SetParent(cardObj.transform, false);
            var descRt = descObj.GetComponent<RectTransform>();
            descRt.anchorMin = new Vector2(0, 0);
            descRt.anchorMax = new Vector2(0, 0);
            descRt.pivot = new Vector2(0, 0);
            descRt.anchoredPosition = new Vector2(15, 10);
            descRt.sizeDelta = new Vector2(280, 32);
            var descText = descObj.GetComponent<TextMeshProUGUI>();
            if (font != null) descText.font = font;
            descText.fontSize = 17;
            descText.color = new Color(0.7f, 0.7f, 0.7f, 1f);
            descText.enableWordWrapping = true;
            descText.text = "Cardboard walls, radiator screams in D minor.";

            // Cost (top right)
            var costObj = new GameObject("Cost", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            costObj.transform.SetParent(cardObj.transform, false);
            var costRt = costObj.GetComponent<RectTransform>();
            costRt.anchorMin = new Vector2(1, 1);
            costRt.anchorMax = new Vector2(1, 1);
            costRt.pivot = new Vector2(1, 1);
            costRt.anchoredPosition = new Vector2(-15, -12);
            costRt.sizeDelta = new Vector2(120, 24);
            var costText = costObj.GetComponent<TextMeshProUGUI>();
            if (font != null) costText.font = font;
            costText.fontSize = 28;
            costText.fontStyle = FontStyles.Bold;
            costText.alignment = TextAlignmentOptions.Right;
            costText.color = new Color(0.96f, 0.25f, 0.37f, 1f); // #F43F5E
            costText.text = "-â‚¬40.00";

            // Pay Button (bottom right)
            var btnObj = new GameObject("PayButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(Outline));
            btnObj.transform.SetParent(cardObj.transform, false);
            var btnRt = btnObj.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(1, 0);
            btnRt.anchorMax = new Vector2(1, 0);
            btnRt.pivot = new Vector2(1, 0);
            btnRt.anchoredPosition = new Vector2(-15, 12);
            btnRt.sizeDelta = new Vector2(100, 32);

            var btnImg = btnObj.GetComponent<Image>();
            btnImg.color = new Color(0.20f, 0.83f, 0.60f, 1f); // #34D399

            var btnOutline = btnObj.GetComponent<Outline>();
            btnOutline.effectColor = new Color(0f, 0f, 0f, 0.3f);
            btnOutline.effectDistance = new Vector2(1, -1);

            var btn = btnObj.GetComponent<Button>();
            btn.targetGraphic = btnImg;

            // Pay Button Text
            var btnTxtObj = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            btnTxtObj.transform.SetParent(btnObj.transform, false);
            var btnTxtRt = btnTxtObj.GetComponent<RectTransform>();
            btnTxtRt.anchorMin = Vector2.zero;
            btnTxtRt.anchorMax = Vector2.one;
            btnTxtRt.sizeDelta = Vector2.zero;
            var btnText = btnTxtObj.GetComponent<TextMeshProUGUI>();
            if (font != null) btnText.font = font;
            btnText.fontSize = 20;
            btnText.fontStyle = FontStyles.Bold;
            btnText.alignment = TextAlignmentOptions.Center;
            btnText.color = new Color(0.05f, 0.15f, 0.10f, 1f);
            btnText.text = "PAY";

            // Wire view
            var view = cardObj.GetComponent<BillCardView>();
            var so = new SerializedObject(view);
            so.FindProperty("titleText").objectReferenceValue = titleText;
            so.FindProperty("costText").objectReferenceValue = costText;
            so.FindProperty("descriptionText").objectReferenceValue = descText;
            so.FindProperty("categoryText").objectReferenceValue = catText;
            so.FindProperty("payButton").objectReferenceValue = btn;
            so.FindProperty("payButtonText").objectReferenceValue = btnText;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Save as prefab
            System.IO.Directory.CreateDirectory("Assets/_Game/Prefabs/Phone");
            var savedPrefab = PrefabUtility.SaveAsPrefabAsset(cardObj, BillCardPrefabPath);
            Object.DestroyImmediate(cardObj);

            Debug.Log($"<color=green>[BillsSystemSetup]</color> Created Bill Card Prefab at: {BillCardPrefabPath}");
            return savedPrefab;
        }

        [MenuItem("DoomDriver/Economy/Setup Bills App in PhoneOSCanvas Prefab")]
        public static void SetupBillsAppInPhonePrefab()
        {
            string prefabPath = "Assets/_Game/Prefabs/Phone/PhoneOSCanvas.prefab";
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null)
            {
                Debug.LogError($"[BillsSystemSetup] Could not load {prefabPath}");
                return;
            }

            try
            {
                var cardPrefab = CreateBillCardPrefab();

                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Game/UI/Fonts/Bruno SDF.asset")
                                     ?? Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

                Transform billsPanelTransform = root.transform.Find("BillsScreenPanel");
                if (billsPanelTransform == null)
                {
                    Debug.LogError("[BillsSystemSetup] BillsScreenPanel not found in PhoneOSCanvas!");
                    return;
                }

                // Ensure BillsAppUI component exists on BillsScreenPanel
                var billsAppUI = billsPanelTransform.GetComponent<BillsAppUI>();
                if (billsAppUI == null) billsAppUI = billsPanelTransform.gameObject.AddComponent<BillsAppUI>();

                // Configure TopBar inside BillsScreenPanel
                Transform topBarTransform = billsPanelTransform.Find("TopBar");
                if (topBarTransform != null)
                {
                    var titleText = topBarTransform.Find("HeaderPanel/AppTitleText")?.GetComponent<TextMeshProUGUI>();
                    if (titleText != null) titleText.text = "DOOM BANK";
                }

                // 1. Debt Header Summary Panel
                Transform headerPanel = billsPanelTransform.Find("DebtSummaryHeader");
                if (headerPanel == null)
                {
                    var hObj = new GameObject("DebtSummaryHeader", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    hObj.transform.SetParent(billsPanelTransform, false);
                    headerPanel = hObj.transform;

                    var hRt = headerPanel.GetComponent<RectTransform>();
                    hRt.anchorMin = new Vector2(0, 1);
                    hRt.anchorMax = new Vector2(1, 1);
                    hRt.pivot = new Vector2(0.5f, 1);
                    hRt.anchoredPosition = new Vector2(0, -110);
                    hRt.sizeDelta = new Vector2(-40, 88);

                    var hImg = hObj.GetComponent<Image>();
                    hImg.color = new Color(0.08f, 0.08f, 0.11f, 0.95f);
                }

                // Always update DebtSummaryHeader position so it sits cleanly below TopBar
                var headerRt = headerPanel.GetComponent<RectTransform>();
                headerRt.anchorMin = new Vector2(0, 1);
                headerRt.anchorMax = new Vector2(1, 1);
                headerRt.pivot = new Vector2(0.5f, 1);
                headerRt.anchoredPosition = new Vector2(0, -125);
                headerRt.sizeDelta = new Vector2(-40, 88);

                // Total Debt Label & Amount
                Transform debtAmountT = headerPanel.Find("TotalDebtAmount");
                TextMeshProUGUI debtAmountText = null;
                if (debtAmountT == null)
                {
                    var lblObj = new GameObject("TotalDebtLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    lblObj.transform.SetParent(headerPanel, false);
                    var lblRt = lblObj.GetComponent<RectTransform>();
                    lblRt.anchorMin = new Vector2(0, 1);
                    lblRt.anchorMax = new Vector2(0, 1);
                    lblRt.pivot = new Vector2(0, 1);
                    lblRt.anchoredPosition = new Vector2(15, -10);
                    lblRt.sizeDelta = new Vector2(150, 18);
                    var lbl = lblObj.GetComponent<TextMeshProUGUI>();
                    if (font != null) lbl.font = font;
                    lbl.fontSize = 18;
                    lbl.color = new Color(0.6f, 0.65f, 0.75f, 1f);
                    lbl.text = "TOTAL DAILY DEBT";

                    var dObj = new GameObject("TotalDebtAmount", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    dObj.transform.SetParent(headerPanel, false);
                    var dRt = dObj.GetComponent<RectTransform>();
                    dRt.anchorMin = new Vector2(0, 1);
                    dRt.anchorMax = new Vector2(0, 1);
                    dRt.pivot = new Vector2(0, 1);
                    dRt.anchoredPosition = new Vector2(15, -30);
                    dRt.sizeDelta = new Vector2(180, 36);
                    debtAmountText = dObj.GetComponent<TextMeshProUGUI>();
                    if (font != null) debtAmountText.font = font;
                    debtAmountText.fontSize = 36;
                    debtAmountText.fontStyle = FontStyles.Bold;
                    debtAmountText.color = new Color(0.96f, 0.25f, 0.37f, 1f);
                    debtAmountText.text = "â‚¬ 90.00";
                }
                else
                {
                    debtAmountText = debtAmountT.GetComponent<TextMeshProUGUI>();
                    if (debtAmountText != null) debtAmountText.fontSize = 36;
                    var lblT = headerPanel.Find("TotalDebtLabel")?.GetComponent<TextMeshProUGUI>();
                    if (lblT != null) lblT.fontSize = 18;
                }

                // Pay All Button
                Transform payAllT = headerPanel.Find("PayAllButton");
                Button payAllBtn = null;
                TextMeshProUGUI payAllBtnText = null;
                if (payAllT == null)
                {
                    var bObj = new GameObject("PayAllButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(Outline));
                    bObj.transform.SetParent(headerPanel, false);
                    var bRt = bObj.GetComponent<RectTransform>();
                    bRt.anchorMin = new Vector2(1, 0.5f);
                    bRt.anchorMax = new Vector2(1, 0.5f);
                    bRt.pivot = new Vector2(1, 0.5f);
                    bRt.anchoredPosition = new Vector2(-15, 0);
                    bRt.sizeDelta = new Vector2(150, 44);

                    var bImg = bObj.GetComponent<Image>();
                    bImg.color = new Color(0.20f, 0.83f, 0.60f, 1f);

                    var bOutline = bObj.GetComponent<Outline>();
                    bOutline.effectColor = new Color(0f, 0f, 0f, 0.3f);
                    bOutline.effectDistance = new Vector2(1, -1);

                    payAllBtn = bObj.GetComponent<Button>();
                    payAllBtn.targetGraphic = bImg;

                    var btObj = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    btObj.transform.SetParent(bObj.transform, false);
                    var btRt = btObj.GetComponent<RectTransform>();
                    btRt.anchorMin = Vector2.zero;
                    btRt.anchorMax = Vector2.one;
                    btRt.sizeDelta = Vector2.zero;
                    payAllBtnText = btObj.GetComponent<TextMeshProUGUI>();
                    if (font != null) payAllBtnText.font = font;
                    payAllBtnText.fontSize = 20;
                    payAllBtnText.fontStyle = FontStyles.Bold;
                    payAllBtnText.alignment = TextAlignmentOptions.Center;
                    payAllBtnText.color = new Color(0.05f, 0.15f, 0.10f, 1f);
                    payAllBtnText.text = "PAY ALL";
                }
                else
                {
                    payAllBtn = payAllT.GetComponent<Button>();
                    payAllBtnText = payAllT.GetComponentInChildren<TextMeshProUGUI>();
                }

                // 2. Warning Banner (Eviction / Insufficient Rent)
                Transform warnT = billsPanelTransform.Find("WarningBanner");
                TextMeshProUGUI warnText = null;
                if (warnT == null)
                {
                    var wObj = new GameObject("WarningBanner", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    wObj.transform.SetParent(billsPanelTransform, false);
                    warnT = wObj.transform;

                    var wRt = warnT.GetComponent<RectTransform>();
                    wRt.anchorMin = new Vector2(0, 1);
                    wRt.anchorMax = new Vector2(1, 1);
                    wRt.pivot = new Vector2(0.5f, 1);
                    wRt.anchoredPosition = new Vector2(0, -154);
                    wRt.sizeDelta = new Vector2(-40, 36);

                    var wImg = wObj.GetComponent<Image>();
                    wImg.color = new Color(0.96f, 0.25f, 0.37f, 0.95f); // Vibrant alert red

                    var wtObj = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                    wtObj.transform.SetParent(wObj.transform, false);
                    var wtRt = wtObj.GetComponent<RectTransform>();
                    wtRt.anchorMin = Vector2.zero;
                    wtRt.anchorMax = Vector2.one;
                    wtRt.sizeDelta = new Vector2(-20, 0);
                    warnText = wtObj.GetComponent<TextMeshProUGUI>();
                    if (font != null) warnText.font = font;
                    warnText.fontSize = 18;
                    warnText.fontStyle = FontStyles.Bold;
                    warnText.alignment = TextAlignmentOptions.Center;
                    warnText.color = Color.white;
                    warnText.text = "âš ï¸  URGENT: Lacking funds for Studio Rent! Eviction notice pending!";

                    wObj.SetActive(false); // Hidden by default
                }
                else
                {
                    warnText = warnT.GetComponentInChildren<TextMeshProUGUI>();
                }

                // 3. Scrollable Bills Container (ScrollRect + Viewport + BillsContainer)
                Transform scrollT = billsPanelTransform.Find("BillsScrollView");
                Transform billsContainer = billsPanelTransform.Find("BillsContainer");
                if (scrollT == null)
                {
                    if (billsContainer != null) Object.DestroyImmediate(billsContainer.gameObject);

                    var scrollObj = new GameObject("BillsScrollView", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D));
                    scrollObj.transform.SetParent(billsPanelTransform, false);
                    var sRt = scrollObj.GetComponent<RectTransform>();
                    sRt.anchorMin = new Vector2(0, 0);
                    sRt.anchorMax = new Vector2(1, 1);
                    sRt.offsetMin = new Vector2(20, 65);   // Above BottomNavBar
                    sRt.offsetMax = new Vector2(-36, -225); // Below DebtSummaryHeader, room for scrollbar

                    // Vertical Scrollbar on the right side
                    var sbObj = new GameObject("ScrollbarVertical", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
                    sbObj.transform.SetParent(scrollObj.transform, false);
                    var sbRt = sbObj.GetComponent<RectTransform>();
                    sbRt.anchorMin = new Vector2(1, 0);
                    sbRt.anchorMax = new Vector2(1, 1);
                    sbRt.pivot = new Vector2(1, 0.5f);
                    sbRt.anchoredPosition = new Vector2(-2, 0);
                    sbRt.sizeDelta = new Vector2(10, 0);
                    sbObj.GetComponent<Image>().color = new Color(0.15f, 0.16f, 0.2f, 0.6f);

                    var handleArea = new GameObject("Sliding Area", typeof(RectTransform));
                    handleArea.transform.SetParent(sbObj.transform, false);
                    var haRt = handleArea.GetComponent<RectTransform>();
                    haRt.anchorMin = Vector2.zero;
                    haRt.anchorMax = Vector2.one;
                    haRt.offsetMin = Vector2.zero;
                    haRt.offsetMax = Vector2.zero;

                    var handleObj = new GameObject("Handle", typeof(RectTransform), typeof(Image));
                    handleObj.transform.SetParent(handleArea.transform, false);
                    var hndRt = handleObj.GetComponent<RectTransform>();
                    hndRt.offsetMin = Vector2.zero;
                    hndRt.offsetMax = Vector2.zero;
                    handleObj.GetComponent<Image>().color = new Color(0.96f, 0.62f, 0.04f, 0.9f);

                    var scrollbar = sbObj.GetComponent<Scrollbar>();
                    scrollbar.direction = Scrollbar.Direction.BottomToTop;
                    scrollbar.handleRect = hndRt;
                    scrollbar.targetGraphic = handleObj.GetComponent<Image>();

                    var cObj = new GameObject("BillsContainer", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
                    cObj.transform.SetParent(scrollObj.transform, false);
                    billsContainer = cObj.transform;

                    var cRt = billsContainer.GetComponent<RectTransform>();
                    cRt.anchorMin = new Vector2(0, 1);
                    cRt.anchorMax = new Vector2(1, 1);
                    cRt.pivot = new Vector2(0.5f, 1f);
                    cRt.anchoredPosition = Vector2.zero;
                    cRt.sizeDelta = new Vector2(0, 0);

                    var vlg = cObj.GetComponent<VerticalLayoutGroup>();
                    vlg.padding = new RectOffset(14, 38, 10, 10);
                    vlg.spacing = 12;
                    vlg.childAlignment = TextAnchor.UpperCenter;
                    vlg.childControlWidth = true;
                    vlg.childControlHeight = false;
                    vlg.childForceExpandWidth = true;
                    vlg.childForceExpandHeight = false;

                    var csf = cObj.GetComponent<ContentSizeFitter>();
                    csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                    var sr = scrollObj.GetComponent<ScrollRect>();
                    sr.viewport = sRt;
                    sr.content = cRt;
                    sr.horizontal = false;
                    sr.vertical = true;
                    sr.verticalScrollbar = scrollbar;
                    sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
                    sr.scrollSensitivity = 30f;
                }
                else
                {
                    var sRt = scrollT.GetComponent<RectTransform>();
                    if (sRt != null)
                    {
                        sRt.offsetMin = new Vector2(20, 65);
                        sRt.offsetMax = new Vector2(-36, -225);
                    }
                    billsContainer = scrollT.Find("BillsContainer");
                    if (billsContainer != null)
                    {
                        var vlg = billsContainer.GetComponent<VerticalLayoutGroup>();
                        if (vlg != null)
                        {
                            vlg.padding = new RectOffset(14, 38, 10, 10);
                            vlg.spacing = 12;
                        }
                    }

                    if (scrollT.Find("ScrollbarVertical") == null)
                    {
                        var sbObj = new GameObject("ScrollbarVertical", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
                        sbObj.transform.SetParent(scrollT, false);
                        var sbRt = sbObj.GetComponent<RectTransform>();
                        sbRt.anchorMin = new Vector2(1, 0);
                        sbRt.anchorMax = new Vector2(1, 1);
                        sbRt.pivot = new Vector2(1, 0.5f);
                        sbRt.anchoredPosition = new Vector2(-2, 0);
                        sbRt.sizeDelta = new Vector2(10, 0);
                        sbObj.GetComponent<Image>().color = new Color(0.15f, 0.16f, 0.2f, 0.6f);

                        var handleArea = new GameObject("Sliding Area", typeof(RectTransform));
                        handleArea.transform.SetParent(sbObj.transform, false);
                        var haRt = handleArea.GetComponent<RectTransform>();
                        haRt.anchorMin = Vector2.zero;
                        haRt.anchorMax = Vector2.one;
                        haRt.offsetMin = Vector2.zero;
                        haRt.offsetMax = Vector2.zero;

                        var handleObj = new GameObject("Handle", typeof(RectTransform), typeof(Image));
                        handleObj.transform.SetParent(handleArea.transform, false);
                        var hndRt = handleObj.GetComponent<RectTransform>();
                        hndRt.offsetMin = Vector2.zero;
                        hndRt.offsetMax = Vector2.zero;
                        handleObj.GetComponent<Image>().color = new Color(0.96f, 0.62f, 0.04f, 0.9f);

                        var scrollbar = sbObj.GetComponent<Scrollbar>();
                        scrollbar.direction = Scrollbar.Direction.BottomToTop;
                        scrollbar.handleRect = hndRt;
                        scrollbar.targetGraphic = handleObj.GetComponent<Image>();

                        var sr = scrollT.GetComponent<ScrollRect>();
                        if (sr != null)
                        {
                            sr.verticalScrollbar = scrollbar;
                            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
                        }
                    }
                    else
                    {
                        var sbRt = scrollT.Find("ScrollbarVertical")?.GetComponent<RectTransform>();
                        if (sbRt != null) sbRt.anchoredPosition = new Vector2(-2, 0);
                    }
                }

                // Wire Serialized Properties on BillsAppUI
                var so = new SerializedObject(billsAppUI);
                so.FindProperty("billsContainer").objectReferenceValue = billsContainer;
                so.FindProperty("billCardPrefab").objectReferenceValue = cardPrefab;
                so.FindProperty("totalDebtText").objectReferenceValue = debtAmountText;
                so.FindProperty("payAllButton").objectReferenceValue = payAllBtn;
                so.FindProperty("payAllButtonText").objectReferenceValue = payAllBtnText;
                so.FindProperty("warningBannerObject").objectReferenceValue = warnT != null ? warnT.gameObject : null;
                so.FindProperty("warningBannerText").objectReferenceValue = warnText;
                so.ApplyModifiedPropertiesWithoutUndo();

                // Ensure BottomNavBar with BackButton (←) exists on PhoneOSCanvas
                Transform bottomNavT = root.transform.Find("BottomNavBar");
                if (bottomNavT == null)
                {
                    var navObj = new GameObject("BottomNavBar", typeof(RectTransform), typeof(Image));
                    navObj.transform.SetParent(root.transform, false);
                    var navRt = navObj.GetComponent<RectTransform>();
                    navRt.anchorMin = new Vector2(0f, 0f);
                    navRt.anchorMax = new Vector2(1f, 0f);
                    navRt.pivot = new Vector2(0.5f, 0f);
                    navRt.anchoredPosition = Vector2.zero;
                    navRt.sizeDelta = new Vector2(0f, 52f);
                    navObj.GetComponent<Image>().color = new Color(0.08f, 0.09f, 0.12f, 0.92f);

                    var backBtnObj = new GameObject("BackButton", typeof(RectTransform), typeof(Image), typeof(Button));
                    backBtnObj.transform.SetParent(navObj.transform, false);
                    var backRt = backBtnObj.GetComponent<RectTransform>();
                    backRt.anchorMin = new Vector2(0.5f, 0.5f);
                    backRt.anchorMax = new Vector2(0.5f, 0.5f);
                    backRt.pivot = new Vector2(0.5f, 0.5f);
                    backRt.sizeDelta = new Vector2(140f, 40f);
                    backBtnObj.GetComponent<Image>().color = new Color(0.2f, 0.22f, 0.28f, 1f);

                    var backTxtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    backTxtObj.transform.SetParent(backBtnObj.transform, false);
                    var backTxtRt = backTxtObj.GetComponent<RectTransform>();
                    backTxtRt.anchorMin = Vector2.zero;
                    backTxtRt.anchorMax = Vector2.one;
                    backTxtRt.offsetMin = Vector2.zero;
                    backTxtRt.offsetMax = Vector2.zero;
                    var backTmp = backTxtObj.GetComponent<TextMeshProUGUI>();
                    backTmp.text = "\u2190";
                    backTmp.fontSize = 26f;
                    backTmp.alignment = TextAlignmentOptions.Center;
                    backTmp.color = Color.white;
                    bottomNavT = navObj.transform;
                }

                var osController = root.GetComponent<DoomDriver.Phone.PhoneOSController>();
                if (osController != null)
                {
                    var backBtn = bottomNavT.Find("BackButton")?.GetComponent<Button>();
                    var osSo = new SerializedObject(osController);
                    osSo.FindProperty("bottomBackButton").objectReferenceValue = backBtn;
                    osSo.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Debug.Log($"<color=green>[BillsSystemSetup]</color> Successfully configured BillsScreenPanel on {prefabPath}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [MenuItem("DoomDriver/Economy/Create Bills System Test Scene")]
        public static void CreateBillsTestScene()
        {
            SetupBillsAppInPhonePrefab();

            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
                UnityEditor.SceneManagement.NewSceneMode.Single
            );

            try
            {
                // 1. Lighting
                var lightObj = new GameObject("Directional Light");
                var light = lightObj.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.5f;
                light.color = Color.white;
                lightObj.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

                // 2. Managers
                var mgrObj = new GameObject("GameManagers");
                mgrObj.AddComponent<GameManager>();
                mgrObj.AddComponent<WalletManager>();
                mgrObj.AddComponent<BillsManager>();
                mgrObj.AddComponent<ShiftManager>();
                mgrObj.AddComponent<PauseController>();
                mgrObj.AddComponent<NotificationManager>();

                // 3. UI EventSystem
                var evtObj = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));

                // 4. PhoneOSCanvas Prefab instance
                var phonePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Phone/PhoneOSCanvas.prefab");
                GameObject phoneObj = null;
                if (phonePrefab != null)
                {
                    phoneObj = (GameObject)PrefabUtility.InstantiatePrefab(phonePrefab);
                    phoneObj.name = "PhoneOSCanvas";
                    phoneObj.transform.position = Vector3.zero;

                    var phoneCanvas = phoneObj.GetComponent<Canvas>();
                    if (phoneCanvas != null)
                    {
                        phoneCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    }

                    // Open BillsApp directly on start for instant testing
                    var osController = phoneObj.GetComponent<PhoneOSController>();
                    if (osController != null)
                    {
                        // Will be initialized in Start() of test
                    }
                }

                // 5. Test Helper / Inspector Demo Component
                var demoObj = new GameObject("BillsTestHelper");
                demoObj.AddComponent<BillsTestDemo>();

                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, TestScenePath);
                Debug.Log($"<color=green>[BillsSystemSetup]</color> Created Bills Test Scene at: {TestScenePath}");
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
            }
        }
    }

    /// <summary>
    /// Helper component in the test scene allowing easy Inspector buttons & hotkeys
    /// to test bills payment, generating days, adding/spending wallet cash.
    /// </summary>
    public class BillsTestDemo : MonoBehaviour
    {
        private void Start()
        {
            // Open BillsApp immediately
            if (PhoneOSController.Instance != null)
            {
                PhoneOSController.Instance.SetOSVisible(true);
                PhoneOSController.Instance.OpenScreen(PhoneScreen.BillsApp);
            }
        }

        private void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;

            // 1: Add 50â‚¬ to Wallet
            if (kb.digit1Key.wasPressedThisFrame)
            {
                if (WalletManager.Instance != null)
                {
                    WalletManager.Instance.AddFunds(50f);
                    Debug.Log("<color=green>[TEST]</color> Added 50â‚¬ to Wallet.");
                }
            }

            // 2: Pay All Bills
            if (kb.digit2Key.wasPressedThisFrame)
            {
                if (BillsManager.Instance != null)
                {
                    BillsManager.Instance.PayAllBills();
                    Debug.Log("<color=green>[TEST]</color> Triggered PayAllBills().");
                }
            }

            // 3: Advance to Next Day (accumulate new bills)
            if (kb.digit3Key.wasPressedThisFrame)
            {
                if (ShiftManager.Instance != null)
                {
                    ShiftManager.Instance.AdvanceToNextDay();
                    Debug.Log("<color=cyan>[TEST]</color> Advanced to Next Day.");
                }
            }

            // 4: Reset Bills
            if (kb.digit4Key.wasPressedThisFrame)
            {
                if (BillsManager.Instance != null)
                {
                    BillsManager.Instance.ResetBills();
                    int day = ShiftManager.Instance != null ? ShiftManager.Instance.CurrentDay : 1;
                    BillsManager.Instance.GenerateDailyBills(day);
                    Debug.Log("<color=orange>[TEST]</color> Reset and regenerated bills.");
                }
            }

            // Tab: Toggle between Home and BillsApp
            if (kb.tabKey.wasPressedThisFrame)
            {
                if (PhoneOSController.Instance != null)
                {
                    if (PhoneOSController.Instance.CurrentScreen == PhoneScreen.BillsApp)
                        PhoneOSController.Instance.ReturnToHomeScreen();
                    else
                        PhoneOSController.Instance.OpenScreen(PhoneScreen.BillsApp);
                }
            }
        }
    }
}
