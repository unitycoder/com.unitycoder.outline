using UnityEditor;
using UnityEngine;

namespace UnityCoder.Outline.Editor
{
    [CustomEditor(typeof(OutlineHighlight)), CanEditMultipleObjects]
    public sealed class OutlineHighlightEditor : UnityEditor.Editor
    {
        bool HasAnimatedPreview()
        {
            if (Application.isPlaying) return false;
            foreach (var item in targets)
            {
                var h = item as OutlineHighlight;
                if (h && h.isActiveAndEnabled && !h.excludeFromOutline
                    && (h.highlightOnEnable || h.previewInSceneView)
                    && (h.style.pattern == OutlinePattern.MarchingAnts
                        || h.style.pattern == OutlinePattern.Pulse
                        || h.style.pattern == OutlinePattern.Dashed)) return true;
            }
            return false;
        }

        public override bool RequiresConstantRepaint() => HasAnimatedPreview();

        public override void OnInspectorGUI()
        {
            bool changed = DrawDefaultInspector();
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Enable Highlight On Enable for a persistent runtime outline and Edit mode preview, or Preview In Scene View for preview only. The renderer feature must have Show In Scene View enabled.", MessageType.Info);
            }
            if (changed || (Event.current.type == EventType.Repaint && HasAnimatedPreview()))
                SceneView.RepaintAll();
        }
    }
}
