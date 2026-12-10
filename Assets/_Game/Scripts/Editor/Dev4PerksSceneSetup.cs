using DoomDriver.Phone;
using DoomDriver.Progression;
using DoomDriver.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DoomDriver.EditorTools
{
    /// <summary>
    /// Safely wires RunPerkEffectCoordinator and PeripheralGpsHUD in the active scene via Unity's serializer.
    /// Available via DoomDriver -> Progression -> Wire Dev 4 Perk Components.
    /// </summary>
    public static class Dev4PerksSceneSetup
    {
        [MenuItem("DoomDriver/Progression/Wire Dev 4 Perk Components")]
        public static void WireDev4PerkComponents()
        {
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogError("[Dev4PerksSceneSetup] No valid active scene.");
                return;
            }

            int changes = 0;

            var progressionManager = Object.FindFirstObjectByType<RunProgressionManager>();
            if (progressionManager != null)
            {
                var progSo = new SerializedObject(progressionManager);
                var catalogProp = progSo.FindProperty("perkCatalog");
                if (catalogProp != null && catalogProp.isArray)
                {
                    for (int i = catalogProp.arraySize - 1; i >= 0; i--)
                    {
                        if (catalogProp.GetArrayElementAtIndex(i).objectReferenceValue == null)
                        {
                            catalogProp.DeleteArrayElementAtIndex(i);
                        }
                    }
                    progSo.ApplyModifiedProperties();
                }

                var coordinator = progressionManager.GetComponent<RunPerkEffectCoordinator>();
                if (coordinator == null)
                {
                    coordinator = Undo.AddComponent<RunPerkEffectCoordinator>(progressionManager.gameObject);
                    changes++;
                }

                var so = new SerializedObject(coordinator);
                so.FindProperty("progressionManager").objectReferenceValue = progressionManager;
                so.FindProperty("reelsManager").objectReferenceValue = Object.FindFirstObjectByType<ReelsManager>();
                so.ApplyModifiedProperties();
            }
            else
            {
                Debug.LogWarning("[Dev4PerksSceneSetup] RunProgressionManager not found in active scene.");
            }

            var runHud = Object.FindFirstObjectByType<RunProgressionHUD>();
            Transform hudRoot = runHud != null && runHud.transform.parent != null
                ? runHud.transform.parent
                : (Object.FindFirstObjectByType<GameUIController>() != null
                    ? Object.FindFirstObjectByType<GameUIController>().transform
                    : null);

            if (hudRoot != null)
            {
                var gpsHud = Object.FindFirstObjectByType<PeripheralGpsHUD>();
                if (gpsHud == null)
                {
                    gpsHud = Undo.AddComponent<PeripheralGpsHUD>(hudRoot.gameObject);
                    changes++;
                }

                var so = new SerializedObject(gpsHud);
                so.FindProperty("navigationSource").objectReferenceValue = Object.FindFirstObjectByType<DashboardNavigationSource>();
                so.FindProperty("phoneSystem").objectReferenceValue = Object.FindFirstObjectByType<PhoneSystem>();
                so.FindProperty("reelsManager").objectReferenceValue = Object.FindFirstObjectByType<ReelsManager>();
                so.ApplyModifiedProperties();
            }
            else
            {
                Debug.LogWarning("[Dev4PerksSceneSetup] Could not locate HUD Canvas parent for PeripheralGpsHUD.");
            }

            EditorSceneManager.MarkSceneDirty(activeScene);
            Debug.Log($"<color=#34D399>[Dev4PerksSceneSetup]</color> Wired Dev 4 perk components in '{activeScene.name}' (added {changes} component(s)). Press Ctrl+S to save scene.");
        }
    }
}

