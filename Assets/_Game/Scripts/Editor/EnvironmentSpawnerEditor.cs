#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DoomDriver.Editor
{
    /// <summary>
    /// Custom Inspector for EnvironmentSpawner (EnviromentManager) providing a one-click Map Switcher
    /// that automatically scans subfolders under Assets/_Game/Prefabs/Environments (e.g. City_01, Desert_01).
    /// </summary>
    [CustomEditor(typeof(EnvironmentSpawner))]
    public class EnvironmentSpawnerEditor : UnityEditor.Editor
    {
        private SerializedProperty environmentsRootFolderProp;
        private SerializedProperty availableMapsProp;
        private SerializedProperty activeMapIndexProp;
        private SerializedProperty straightPrefabsProp;
        private SerializedProperty yForkPrefabsProp;

        private void OnEnable()
        {
            environmentsRootFolderProp = serializedObject.FindProperty("environmentsRootFolder");
            availableMapsProp = serializedObject.FindProperty("availableMaps");
            activeMapIndexProp = serializedObject.FindProperty("activeMapIndex");
            straightPrefabsProp = serializedObject.FindProperty("straightPrefabs");
            yForkPrefabsProp = serializedObject.FindProperty("yForkPrefabs");

            // Auto-populate maps on first inspect if list is empty
            serializedObject.Update();
            if (availableMapsProp != null && availableMapsProp.arraySize == 0)
            {
                ReloadMapsFromFolder((EnvironmentSpawner)target);
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EnvironmentSpawner spawner = (EnvironmentSpawner)target;

            DrawMapSwitcherBox(spawner);

            EditorGUILayout.Space(6);
            DrawDefaultInspector();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawMapSwitcherBox(EnvironmentSpawner spawner)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Map Switcher (Environments)", EditorStyles.boldLabel);

            int mapCount = availableMapsProp != null ? availableMapsProp.arraySize : 0;

            if (mapCount > 0)
            {
                string[] mapNames = new string[mapCount];
                for (int i = 0; i < mapCount; i++)
                {
                    var elem = availableMapsProp.GetArrayElementAtIndex(i);
                    var nameProp = elem.FindPropertyRelative("mapName");
                    mapNames[i] = !string.IsNullOrEmpty(nameProp.stringValue) ? nameProp.stringValue : $"Map {i}";
                }

                int currentIdx = Mathf.Clamp(activeMapIndexProp.intValue, 0, mapCount - 1);
                int newIdx = EditorGUILayout.Popup("Active Map", currentIdx, mapNames);

                if (newIdx != currentIdx)
                {
                    activeMapIndexProp.intValue = newIdx;
                    ApplySelectedMapToSerializedPrefabs(newIdx);
                    serializedObject.ApplyModifiedProperties();

                    if (Application.isPlaying)
                    {
                        spawner.SelectMap(newIdx, rebuildRoad: true);
                    }
                    else
                    {
                        EditorUtility.SetDirty(spawner);
                    }
                }

                // Summary of active map contents
                var activeElem = availableMapsProp.GetArrayElementAtIndex(Mathf.Clamp(activeMapIndexProp.intValue, 0, mapCount - 1));
                int straightCount = activeElem.FindPropertyRelative("straightPrefabs").arraySize;
                int yForkCount = activeElem.FindPropertyRelative("yForkPrefabs").arraySize;
                int obstacleCount = activeElem.FindPropertyRelative("obstaclePrefabs").arraySize;

                EditorGUILayout.LabelField(
                    $"Loaded: {straightCount} Straight | {yForkCount} Y-Fork | {obstacleCount} Obstacles",
                    EditorStyles.miniLabel);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    $"No maps found under '{environmentsRootFolderProp.stringValue}'. Click Reload Maps below.",
                    MessageType.Info);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Reload Maps from Environments Folder"))
            {
                ReloadMapsFromFolder(spawner);
            }

            if (Application.isPlaying && mapCount > 1)
            {
                if (GUILayout.Button("Next Map (Live)", GUILayout.Width(115)))
                {
                    spawner.CycleMap(rebuildRoad: true);
                    serializedObject.Update();
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void ReloadMapsFromFolder(EnvironmentSpawner spawner)
        {
            serializedObject.Update();
            string rootFolder = environmentsRootFolderProp.stringValue;
            if (string.IsNullOrWhiteSpace(rootFolder) || !AssetDatabase.IsValidFolder(rootFolder))
            {
                Debug.LogWarning($"[EnvironmentSpawnerEditor] Folder not found: '{rootFolder}'");
                return;
            }

            string previousName = null;
            if (availableMapsProp.arraySize > 0 && activeMapIndexProp.intValue >= 0 && activeMapIndexProp.intValue < availableMapsProp.arraySize)
            {
                previousName = availableMapsProp.GetArrayElementAtIndex(activeMapIndexProp.intValue)
                    .FindPropertyRelative("mapName").stringValue;
            }

            string[] subFolders = AssetDatabase.GetSubFolders(rootFolder);
            Array.Sort(subFolders, StringComparer.OrdinalIgnoreCase);

            var loadedMaps = new List<EnvironmentMapSet>();

            for (int i = 0; i < subFolders.Length; i++)
            {
                string mapFolder = subFolders[i];
                string mapName = Path.GetFileName(mapFolder);

                string chunksFolder = $"{mapFolder}/Chunks";
                string chunkSearchFolder = AssetDatabase.IsValidFolder(chunksFolder) ? chunksFolder : mapFolder;

                var straights = new List<GameObject>();
                var yForks = new List<GameObject>();

                string[] chunkGuids = AssetDatabase.FindAssets("t:Prefab", new[] { chunkSearchFolder });
                Array.Sort(chunkGuids, (a, b) => string.Compare(AssetDatabase.GUIDToAssetPath(a), AssetDatabase.GUIDToAssetPath(b), StringComparison.OrdinalIgnoreCase));

                for (int c = 0; c < chunkGuids.Length; c++)
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(chunkGuids[c]);
                    // Skip Obstacles subfolder if scanning root map folder
                    if (assetPath.IndexOf("/Obstacles/", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                    if (prefab == null) continue;

                    if (prefab.TryGetComponent<RoadChunk>(out var roadChunk))
                    {
                        if (roadChunk.ChunkType == RoadChunkType.Straight)
                        {
                            straights.Add(prefab);
                        }
                        else if (roadChunk.ChunkType == RoadChunkType.YFork)
                        {
                            yForks.Add(prefab);
                        }
                        // Legacy 90-degree prefabs (TurnLeft, TurnRight, Crossroads) are intentionally ignored
                    }
                }

                // Skip empty placeholder folders that contain no road chunks
                if (straights.Count == 0 && yForks.Count == 0) continue;

                var obstacles = new List<GameObject>();
                string obstaclesFolder = $"{mapFolder}/Obstacles";
                if (AssetDatabase.IsValidFolder(obstaclesFolder))
                {
                    string[] obsGuids = AssetDatabase.FindAssets("t:Prefab", new[] { obstaclesFolder });
                    for (int o = 0; o < obsGuids.Length; o++)
                    {
                        GameObject obsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(obsGuids[o]));
                        if (obsPrefab != null) obstacles.Add(obsPrefab);
                    }
                }

                loadedMaps.Add(new EnvironmentMapSet
                {
                    mapName = mapName,
                    straightPrefabs = straights.ToArray(),
                    yForkPrefabs = yForks.ToArray(),
                    obstaclePrefabs = obstacles.ToArray()
                });
            }

            // Write into SerializedProperty so Undo & scene saving work cleanly
            availableMapsProp.arraySize = loadedMaps.Count;
            int restoredIndex = 0;

            for (int i = 0; i < loadedMaps.Count; i++)
            {
                var elem = availableMapsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("mapName").stringValue = loadedMaps[i].mapName;
                WriteGameObjectArray(elem.FindPropertyRelative("straightPrefabs"), loadedMaps[i].straightPrefabs);
                WriteGameObjectArray(elem.FindPropertyRelative("yForkPrefabs"), loadedMaps[i].yForkPrefabs);
                WriteGameObjectArray(elem.FindPropertyRelative("obstaclePrefabs"), loadedMaps[i].obstaclePrefabs);

                if (!string.IsNullOrEmpty(previousName) &&
                    string.Equals(loadedMaps[i].mapName, previousName, StringComparison.OrdinalIgnoreCase))
                {
                    restoredIndex = i;
                }
            }

            activeMapIndexProp.intValue = loadedMaps.Count > 0 ? restoredIndex : 0;
            if (loadedMaps.Count > 0)
            {
                ApplySelectedMapToSerializedPrefabs(activeMapIndexProp.intValue);
            }

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(spawner);

            Debug.Log($"[EnvironmentSpawnerEditor] Reloaded {loadedMaps.Count} map(s) from '{rootFolder}'.");
        }

        private void ApplySelectedMapToSerializedPrefabs(int index)
        {
            if (index < 0 || index >= availableMapsProp.arraySize) return;
            var elem = availableMapsProp.GetArrayElementAtIndex(index);

            CopyObjectReferenceArray(elem.FindPropertyRelative("straightPrefabs"), straightPrefabsProp);
            CopyObjectReferenceArray(elem.FindPropertyRelative("yForkPrefabs"), yForkPrefabsProp);
        }

        private static void WriteGameObjectArray(SerializedProperty arrayProp, GameObject[] items)
        {
            arrayProp.arraySize = items != null ? items.Length : 0;
            if (items == null) return;
            for (int i = 0; i < items.Length; i++)
            {
                arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static void CopyObjectReferenceArray(SerializedProperty source, SerializedProperty dest)
        {
            if (source == null || dest == null || source.arraySize == 0) return;
            dest.arraySize = source.arraySize;
            for (int i = 0; i < source.arraySize; i++)
            {
                dest.GetArrayElementAtIndex(i).objectReferenceValue = source.GetArrayElementAtIndex(i).objectReferenceValue;
            }
        }
    }
}
#endif
