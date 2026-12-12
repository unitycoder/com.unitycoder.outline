using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace UnityCoder.Outline.Editor
{
    public static class OutlineSetup
    {
        const string InstallMenu = "Tools/UnityCoder/Mesh Outline/Add Feature to Selected Renderer";
        [MenuItem(InstallMenu, true)]
        static bool CanInstall() => Selection.activeObject is UniversalRendererData;
        [MenuItem(InstallMenu)]
        static void Install()
        {
            var data = Selection.activeObject as UniversalRendererData;
            if (!data) return;
            foreach (var existing in data.rendererFeatures)
            {
                if (existing is OutlineRendererFeature)
                {
                    Debug.Log("Mesh Outline is already installed on " + data.name, data);
                    return;
                }
            }
            if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(data)) || !AssetDatabase.IsOpenForEdit(data))
            {
                Debug.LogWarning("Select a writable Universal Renderer Data asset in your project.", data);
                return;
            }
            var feature = ScriptableObject.CreateInstance<OutlineRendererFeature>();
            feature.name = "Mesh Outline";
            feature.hideFlags = HideFlags.HideInHierarchy;
            Undo.RegisterCompleteObjectUndo(data, "Add Mesh Outline Renderer Feature");
            AssetDatabase.AddObjectToAsset(feature, data);
            Undo.RegisterCreatedObjectUndo(feature, "Create Mesh Outline Renderer Feature");
            feature.Create();
            feature.SetActive(true);
            // Keep the renderer feature map aligned with URP's inspector implementation.
            var serialized = new SerializedObject(data);
            var features = serialized.FindProperty("m_RendererFeatures");
            var map = serialized.FindProperty("m_RendererFeatureMap");
            if (features != null && map != null)
            {
                int index = features.arraySize;
                features.InsertArrayElementAtIndex(index);
                features.GetArrayElementAtIndex(index).objectReferenceValue = feature;
                map.arraySize = features.arraySize;
                for (int i = 0; i < features.arraySize; i++)
                {
                    var obj = features.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (obj && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string guid, out long id))
                        map.GetArrayElementAtIndex(i).longValue = id;
                    else map.GetArrayElementAtIndex(i).longValue = 0;
                }
                serialized.ApplyModifiedProperties();
            }
            else data.rendererFeatures.Add(feature);
            data.SetDirty();
            EditorUtility.SetDirty(data);
            EditorUtility.SetDirty(feature);
            AssetDatabase.SaveAssets();
            Debug.Log("Mesh Outline installed. Add an Outline Manager or use OutlineManager.Instance at runtime.", data);
        }

        [MenuItem("GameObject/UnityCoder/Mesh Outline Manager", false, 10)]
        static void CreateManager(MenuCommand command)
        {
            var go = new GameObject("Outline Manager");
            Undo.RegisterCreatedObjectUndo(go, "Create Outline Manager");
            Undo.AddComponent<OutlineManager>(go);
            Selection.activeGameObject = go;
        }
    }
}
