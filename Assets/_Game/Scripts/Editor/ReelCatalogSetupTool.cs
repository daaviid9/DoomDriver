using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using DoomDriver.Economy;
using DoomDriver.Phone;
using UnityEditor;
using UnityEngine;
using UnityEngine.Video;

namespace DoomDriver.Editor
{
    /// <summary>
    /// Editor utility that scans Assets/_Game/Reels, generates ReelDefinition ScriptableObjects
    /// under Assets/_Game/Data/Reels, builds MainReelCatalog.asset, and assigns it to ReelMediaPlayer.
    /// </summary>
    public static class ReelCatalogSetupTool
    {
        private const string ReelsFolder = "Assets/_Game/Reels";
        private const string OutputDataFolder = "Assets/_Game/Data/Reels";
        private const string CatalogAssetPath = OutputDataFolder + "/MainReelCatalog.asset";
        private static readonly Regex SeriesRegex = new Regex(@"^series_([a-zA-Z0-9]+)_p(\d+)$", RegexOptions.IgnoreCase);

        [MenuItem("Tools/DoomDriver/Reels/Build Reel Catalog From Folder")]
        public static void BuildCatalog()
        {
            EnsureFolderExists(OutputDataFolder);

            string[] videoGuids = AssetDatabase.FindAssets("t:VideoClip", new[] { ReelsFolder });
            if (videoGuids.Length == 0)
            {
                Debug.LogWarning($"[ReelCatalogSetupTool] No VideoClip assets found under {ReelsFolder}.");
                return;
            }

            // Map AudioClips by base filename for optional fallback audio pairing
            var audioByName = new Dictionary<string, AudioClip>(System.StringComparer.OrdinalIgnoreCase);
            string[] audioGuids = AssetDatabase.FindAssets("t:AudioClip", new[] { ReelsFolder });
            foreach (string guid in audioGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null)
                {
                    audioByName[Path.GetFileNameWithoutExtension(path)] = clip;
                }
            }

            // Collect VideoClips, preferring .webm if both .webm and .mp4 share the same base name
            var videosByBaseName = new Dictionary<string, (VideoClip clip, string path)>(System.StringComparer.OrdinalIgnoreCase);
            foreach (string guid in videoGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<VideoClip>(path);
                if (clip == null) continue;

                string baseName = Path.GetFileNameWithoutExtension(path);
                string ext = Path.GetExtension(path).ToLowerInvariant();

                if (!videosByBaseName.TryGetValue(baseName, out var existing) || ext == ".webm")
                {
                    videosByBaseName[baseName] = (clip, path);
                }
            }

            // First pass: count parts per seriesId
            var seriesTotals = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
            foreach (string baseName in videosByBaseName.Keys)
            {
                Match m = SeriesRegex.Match(baseName);
                if (m.Success)
                {
                    string sid = m.Groups[1].Value.ToLowerInvariant();
                    int part = int.Parse(m.Groups[2].Value);
                    if (!seriesTotals.TryGetValue(sid, out int maxPart) || part > maxPart)
                    {
                        seriesTotals[sid] = part;
                    }
                }
            }

            // Second pass: create or update ReelDefinition assets
            var createdDefinitions = new List<ReelDefinition>();
            var sortedNames = new List<string>(videosByBaseName.Keys);
            sortedNames.Sort(System.StringComparer.OrdinalIgnoreCase);

            foreach (string baseName in sortedNames)
            {
                var (videoClip, videoPath) = videosByBaseName[baseName];
                audioByName.TryGetValue(baseName, out AudioClip fallbackAudio);

                string assetPath = $"{OutputDataFolder}/Reel_{SanitizeFileName(baseName)}.asset";
                ReelDefinition def = AssetDatabase.LoadAssetAtPath<ReelDefinition>(assetPath);
                if (def == null)
                {
                    def = ScriptableObject.CreateInstance<ReelDefinition>();
                    AssetDatabase.CreateAsset(def, assetPath);
                }

                DifficultyLevel difficulty = InferDifficulty(baseName, (float)videoClip.length);
                string seriesId = string.Empty;
                int partIndex = 0;
                int totalParts = 0;

                Match m = SeriesRegex.Match(baseName);
                if (m.Success)
                {
                    seriesId = m.Groups[1].Value.ToLowerInvariant();
                    partIndex = int.Parse(m.Groups[2].Value);
                    totalParts = seriesTotals.TryGetValue(seriesId, out int total) ? total : partIndex;
                }

                def.Configure(
                    clip: videoClip,
                    audio: fallbackAudio,
                    reelTitle: baseName,
                    difficulty: difficulty,
                    overrideDuration: 0f,
                    customXpMultiplier: 1f,
                    series: seriesId,
                    part: partIndex,
                    totalParts: totalParts);

                EditorUtility.SetDirty(def);
                createdDefinitions.Add(def);
            }

            // Create or update MainReelCatalog
            ReelCatalog catalog = AssetDatabase.LoadAssetAtPath<ReelCatalog>(CatalogAssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ReelCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogAssetPath);
            }

            catalog.SetReels(createdDefinitions);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Wire onto ReelMediaPlayer in the active scene if present
            ReelMediaPlayer player = Object.FindFirstObjectByType<ReelMediaPlayer>();
            if (player != null)
            {
                SerializedObject so = new SerializedObject(player);
                so.FindProperty("reelCatalog").objectReferenceValue = catalog;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(player);
                Debug.Log($"<color=#34D399>[ReelCatalogSetupTool]</color> Built MainReelCatalog with {createdDefinitions.Count} reels and assigned it to ReelMediaPlayer on '{player.gameObject.name}'.");
            }
            else
            {
                Debug.Log($"<color=#34D399>[ReelCatalogSetupTool]</color> Built MainReelCatalog with {createdDefinitions.Count} reels at {CatalogAssetPath}.");
            }
        }

        private static DifficultyLevel InferDifficulty(string baseName, float lengthSeconds)
        {
            string lower = baseName.ToLowerInvariant();
            if (lower.StartsWith("short_") || lower.StartsWith("medium_")) return DifficultyLevel.Easy;
            if (lower.StartsWith("long_") || lower.StartsWith("hard_")) return DifficultyLevel.Hard;

            if (lengthSeconds >= 18f) return DifficultyLevel.Hard;
            if (lengthSeconds >= 11f) return DifficultyLevel.Medium;
            return DifficultyLevel.Easy;
        }

        private static string SanitizeFileName(string raw)
        {
            return raw.Trim().Replace(' ', '_');
        }

        private static void EnsureFolderExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;

            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
