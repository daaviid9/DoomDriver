#if UNITY_EDITOR
using DoomDriver.Economy;
using DoomDriver.NearMiss;
using DoomDriver.Progression;
using DoomDriver.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DoomDriver.EditorTools
{
    /// <summary>
    /// One-click wiring of the near-miss system (DoomDriver menu). Idempotent: running it twice
    /// only re-assigns references. Save the scene / prefab afterwards and commit them.
    /// </summary>
    public static class NearMissSetupTool
    {
        private const string GameScenePath = "Assets/_Game/Scenes/EnviromentScene.unity";
        private const string ConfigPath = "Assets/_Game/Data/Gameplay/NearMissConfig.asset";
        private const string SummaryPrefabPath = "Assets/_Game/Prefabs/UI/DeliverySummaryPanel.prefab";
        private const string FontPath = "Assets/_Game/UI/Fonts/Bruno SDF.asset";
        private const string PopupObjectName = "NearMissPopup";
        private const string SummaryRowName = "NearMissRow";
        private static readonly string[] NearMissPerkPaths =
        {
            "Assets/_Game/Data/Perks/Perk_AdrenalineJunkie.asset",
            "Assets/_Game/Data/Perks/Perk_ClipFarming.asset",
            "Assets/_Game/Data/Perks/Perk_Daredevil.asset",
            "Assets/_Game/Data/Perks/Perk_RazorsEdge.asset",
        };

        [MenuItem("DoomDriver/Gameplay/Near-Miss/1. Wire Near-Miss System In EnviromentScene")]
        public static void WireOpenScene()
        {
            var config = AssetDatabase.LoadAssetAtPath<NearMissConfig>(ConfigPath);
            if (config == null)
            {
                Debug.LogError($"[NearMissSetupTool] {ConfigPath} could not be loaded as NearMissConfig. Right-click it > Reimport, then run again.");
                return;
            }

            if (!EnsureGameSceneOpen()) return;

            var collisionHandler = Object.FindFirstObjectByType<VehicleCollisionHandler>(FindObjectsInactive.Include);
            if (collisionHandler == null)
            {
                Debug.LogError($"[NearMissSetupTool] No VehicleCollisionHandler in '{EditorSceneManager.GetActiveScene().path}'.");
                return;
            }

            GameObject car = collisionHandler.gameObject;
            var detector = GetOrAdd<NearMissDetector>(car);
            var tracker = GetOrAdd<NearMissTracker>(car);

            var movement = car.GetComponent<VehicleMovement>();
            if (movement == null) movement = Object.FindFirstObjectByType<VehicleMovement>(FindObjectsInactive.Include);
            Assign(detector, "config", config);
            Assign(detector, "bodyCollider", car.GetComponent<Collider>());
            Assign(detector, "movement", movement);
            Assign(detector, "obstacleSpawner", Object.FindFirstObjectByType<ObstacleSpawner>(FindObjectsInactive.Include));

            Assign(tracker, "config", config);
            Assign(tracker, "detector", detector);
            Assign(tracker, "collisionHandler", collisionHandler);

            var calculator = Object.FindFirstObjectByType<DeliveryRewardCalculator>(FindObjectsInactive.Include);
            if (calculator != null) Assign(calculator, "nearMissTracker", tracker);
            else Debug.LogWarning("[NearMissSetupTool] No DeliveryRewardCalculator in scene: bonus will not be paid out.");

            WirePopup(tracker);

            if (car.GetComponent<Collider>() == null)
                Debug.LogWarning($"[NearMissSetupTool] '{car.name}' has no Collider on its root. Assign NearMissDetector.bodyCollider manually.", car);

            if (!VerifyReference(detector, "config") || !VerifyReference(detector, "bodyCollider") || !VerifyReference(tracker, "config"))
            {
                Debug.LogError("[NearMissSetupTool] Wiring did not stick (see errors above). Scene NOT saved.", car);
                return;
            }

            EditorSceneManager.MarkSceneDirty(car.scene);
            EditorSceneManager.SaveScene(car.scene);
            Debug.Log($"<color=green>[NearMissSetupTool]</color> Near-miss wired on '{car.name}' and scene saved.", car);
        }

        [MenuItem("DoomDriver/Gameplay/Near-Miss/2. Add Near-Miss Row To Delivery Summary Prefab")]
        public static void AddSummaryRow()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(SummaryPrefabPath);
            try
            {
                var summary = root.GetComponentInChildren<DeliverySummaryUI>(true);
                var so = summary != null ? new SerializedObject(summary) : null;
                var missedAmount = so?.FindProperty("missedTurnsText").objectReferenceValue as TMP_Text;
                if (missedAmount == null || missedAmount.transform.parent == null)
                {
                    Debug.LogError("[NearMissSetupTool] DeliverySummaryUI.missedTurnsText row not found in prefab.");
                    return;
                }

                Transform templateRow = missedAmount.transform.parent;
                Transform row = templateRow.parent.Find(SummaryRowName);
                if (row == null)
                {
                    row = Object.Instantiate(templateRow.gameObject, templateRow.parent).transform;
                    row.name = SummaryRowName;
                    // Bonuses read before deductions: place right before the missed-turns row.
                    row.SetSiblingIndex(templateRow.GetSiblingIndex());
                }

                var amount = row.GetChild(missedAmount.transform.GetSiblingIndex()).GetComponent<TMP_Text>();
                TMP_Text label = FindLabel(row, amount);
                amount.name = "NearMissAmount";
                amount.text = "+€0.00";
                // The row is cloned from the (red) missed-turns row: a bonus uses the tip's profit color.
                var tipAmount = so.FindProperty("timeTipText").objectReferenceValue as TMP_Text;
                if (tipAmount != null) amount.color = tipAmount.color;
                if (label != null)
                {
                    label.name = "NearMissLabel";
                    label.text = "Near misses";
                }

                so.FindProperty("nearMissRow").objectReferenceValue = row.gameObject;
                so.FindProperty("nearMissText").objectReferenceValue = amount;
                so.FindProperty("nearMissLabelText").objectReferenceValue = label;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, SummaryPrefabPath);
                Debug.Log($"<color=green>[NearMissSetupTool]</color> Added '{SummaryRowName}' to {SummaryPrefabPath}.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Adds the near-miss perks to RunProgressionManager.perkCatalog (append only, existing entries untouched)
        /// and the Clip Farming XP granter to the player. Requires step 1 (NearMissTracker on the car).
        /// </summary>
        [MenuItem("DoomDriver/Gameplay/Near-Miss/3. Add Near-Miss Perks To Draft Pool")]
        public static void AddNearMissPerks()
        {
            if (!EnsureGameSceneOpen()) return;

            var tracker = Object.FindFirstObjectByType<NearMissTracker>(FindObjectsInactive.Include);
            var progression = Object.FindFirstObjectByType<RunProgressionManager>(FindObjectsInactive.Include);
            if (tracker == null || progression == null)
            {
                Debug.LogError("[NearMissSetupTool] Needs a NearMissTracker (run step 1) and a RunProgressionManager in the scene.");
                return;
            }

            var granter = GetOrAdd<NearMissXpGranter>(tracker.gameObject);
            Assign(granter, "tracker", tracker);

            var so = new SerializedObject(progression);
            SerializedProperty catalog = so.FindProperty("perkCatalog");
            int added = 0;
            foreach (string path in NearMissPerkPaths)
            {
                var perk = AssetDatabase.LoadAssetAtPath<RoguelikePerkDefinition>(path);
                if (perk == null)
                {
                    Debug.LogError($"[NearMissSetupTool] {path} could not be loaded. Reimport it, then run again.");
                    return;
                }

                if (ContainsReference(catalog, perk)) continue;

                catalog.InsertArrayElementAtIndex(catalog.arraySize);
                catalog.GetArrayElementAtIndex(catalog.arraySize - 1).objectReferenceValue = perk;
                added++;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(progression);
            EditorSceneManager.MarkSceneDirty(progression.gameObject.scene);
            EditorSceneManager.SaveScene(progression.gameObject.scene);
            Debug.Log($"<color=green>[NearMissSetupTool]</color> Added {added} near-miss perk(s) to the draft pool and wired NearMissXpGranter. Scene saved.", progression);
        }

        private static bool ContainsReference(SerializedProperty array, Object value)
        {
            for (int i = 0; i < array.arraySize; i++)
            {
                if (array.GetArrayElementAtIndex(i).objectReferenceValue == value) return true;
            }
            return false;
        }

        /// <summary>Opens the main game scene (asking to save the current one) unless it is already active.</summary>
        private static bool EnsureGameSceneOpen()
        {
            if (EditorSceneManager.GetActiveScene().path == GameScenePath) return true;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;

            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            return EditorSceneManager.GetActiveScene().path == GameScenePath;
        }

        private static void WirePopup(NearMissTracker tracker)
        {
            // The delivery timer always lives on the driving HUD, so its root canvas is the HUD canvas.
            var timer = Object.FindFirstObjectByType<DeliveryTimerUI>(FindObjectsInactive.Include);
            Canvas canvas = timer != null ? timer.GetComponentInParent<Canvas>(true) : null;
            if (canvas != null) canvas = canvas.rootCanvas;
            if (canvas == null)
            {
                Debug.LogWarning("[NearMissSetupTool] No HUD Canvas found (DeliveryTimerUI parent). Popup skipped: add a TMP text with NearMissPopupUI manually.");
                return;
            }

            Transform existing = canvas.transform.Find(PopupObjectName);
            GameObject popupObject = existing != null ? existing.gameObject : CreatePopupText(canvas.transform);

            var popup = GetOrAdd<NearMissPopupUI>(popupObject);
            Assign(popup, "tracker", tracker);
            Assign(popup, "popupText", popupObject.GetComponent<TMP_Text>());
        }

        private static GameObject CreatePopupText(Transform parent)
        {
            var go = new GameObject(PopupObjectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            Undo.RegisterCreatedObjectUndo(go, "Create Near-Miss Popup");
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.68f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(700f, 120f);

            var text = go.GetComponent<TextMeshProUGUI>();
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font != null) text.font = font;
            text.fontSize = 48f;
            text.fontStyle = FontStyles.Bold | FontStyles.Italic;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.text = "+€0.50 CLOSE CALL!";
            return go;
        }

        private static TMP_Text FindLabel(Transform row, TMP_Text amount)
        {
            foreach (var text in row.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text != amount && text.name.Contains("Label")) return text;
            }
            return null;
        }

        private static bool VerifyReference(Object target, string property)
        {
            Object value = new SerializedObject(target).FindProperty(property)?.objectReferenceValue;
            if (value != null) return true;

            Debug.LogError($"[NearMissSetupTool] {target.GetType().Name}.{property} is still empty after wiring.", target);
            return false;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var component = go.GetComponent<T>();
            return component != null ? component : Undo.AddComponent<T>(go);
        }

        private static void Assign(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(property);
            if (prop == null)
            {
                Debug.LogError($"[NearMissSetupTool] Property '{property}' not found on {target.GetType().Name}.");
                return;
            }

            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
#endif
