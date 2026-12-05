#if UNITY_EDITOR
using DoomDriver.Phone;
using UnityEditor;
using UnityEngine;

namespace DoomDriver.Editor
{
    /// <summary>
    /// Custom Inspector for StreakPopupUI allowing instant animation previews
    /// directly in Edit Mode (Scene/Game view) or Play Mode.
    /// </summary>
    [CustomEditor(typeof(StreakPopupUI))]
    public class StreakPopupUIEditor : UnityEditor.Editor
    {
        private bool isPreviewingInEditMode;
        private double previewStartTime;
        private float previewMultiplier = 1.5f;
        private bool originalVisibleState;
        private string originalText;

        private void OnDisable()
        {
            StopEditModePreview();
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space(8);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Animation Preview", EditorStyles.boldLabel);

            StreakPopupUI popup = (StreakPopupUI)target;
            if (popup.PopupText == null)
            {
                EditorGUILayout.HelpBox("Assign 'Popup Text' above to preview the animation.", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Test x1.25!")) TriggerPreview(popup, 1.25f);
            if (GUILayout.Button("Test x1.5!")) TriggerPreview(popup, 1.5f);
            if (GUILayout.Button("Test x2!")) TriggerPreview(popup, 2.0f);
            EditorGUILayout.EndHorizontal();

            if (isPreviewingInEditMode && GUILayout.Button("Stop Preview"))
            {
                StopEditModePreview();
            }

            EditorGUILayout.EndVertical();
        }

        private void TriggerPreview(StreakPopupUI popup, float multiplier)
        {
            if (Application.isPlaying)
            {
                popup.PreviewPopup(multiplier);
                return;
            }

            StartEditModePreview(popup, multiplier);
        }

        private void StartEditModePreview(StreakPopupUI popup, float multiplier)
        {
            StopEditModePreview();

            var textComp = popup.PopupText;
            if (textComp == null)
                return;

            originalVisibleState = textComp.gameObject == popup.gameObject
                ? textComp.enabled
                : textComp.gameObject.activeSelf;
            originalText = textComp.text;
            previewMultiplier = multiplier;
            previewStartTime = EditorApplication.timeSinceStartup;
            isPreviewingInEditMode = true;

            EditorApplication.update += UpdateEditModePreview;
            UpdateEditModePreview();
        }

        private void UpdateEditModePreview()
        {
            if (!isPreviewingInEditMode || target == null)
            {
                StopEditModePreview();
                return;
            }

            StreakPopupUI popup = (StreakPopupUI)target;
            float elapsed = (float)(EditorApplication.timeSinceStartup - previewStartTime);

            if (elapsed >= popup.TotalDuration)
            {
                StopEditModePreview();
                return;
            }

            popup.SampleAnimationAt(elapsed, previewMultiplier);
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private void StopEditModePreview()
        {
            if (!isPreviewingInEditMode)
                return;

            EditorApplication.update -= UpdateEditModePreview;
            isPreviewingInEditMode = false;

            if (target != null)
            {
                StreakPopupUI popup = (StreakPopupUI)target;
                if (popup.PopupText != null)
                {
                    popup.PopupText.text = originalText;
                }
                popup.RestorePreviewDefaults(originalVisibleState);
                SceneView.RepaintAll();
                EditorApplication.QueuePlayerLoopUpdate();
            }
        }
    }
}
#endif
