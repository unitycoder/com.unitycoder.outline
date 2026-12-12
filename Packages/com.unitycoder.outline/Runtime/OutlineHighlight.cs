using System.Collections.Generic;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace UnityCoder.Outline
{
    [NoAutoStaticsCleanup] // Registry is reset explicitly at SubsystemRegistration.
    [DisallowMultipleComponent]
    [AddComponentMenu("UnityCoder/Mesh Outline/Outline Highlight")]
    public sealed class OutlineHighlight : MonoBehaviour
    {
        public bool overrideStyle = true;
        public bool overrideColor;
        public bool excludeFromOutline;
        [Tooltip("Keep this object outlined in Play mode. Also previews it in the Scene view in Edit mode.")]
        public bool highlightOnEnable;
        [Tooltip("Preview the component style in the Scene view outside Play mode, without enabling a runtime highlight.")]
        public bool previewInSceneView;
        public bool includeChildren = true;
        public OutlineStyle style = OutlineStyle.Default;

        internal static readonly List<OutlineHighlight> Active = new List<OutlineHighlight>();
        internal readonly List<Renderer> Renderers = new List<Renderer>();
        public bool IsHighlighted { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRegistry() => Active.Clear();

        void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            RefreshRenderers();
            SetHighlighted(highlightOnEnable);
        }
        void OnDisable()
        {
            Active.Remove(this);
            IsHighlighted = false;
        }
        void OnTransformChildrenChanged() => RefreshRenderers();

        public void RefreshRenderers()
        {
            Renderers.Clear();
            if (includeChildren) GetComponentsInChildren<Renderer>(true, Renderers);
            else GetComponents<Renderer>(Renderers);
        }
        public void SetHighlighted(bool value)
        {
            IsHighlighted = value;
            if (value && Application.isPlaying && isActiveAndEnabled)
                _ = OutlineManager.Instance;
        }
        internal bool WantsEditPreview => isActiveAndEnabled && !excludeFromOutline
            && (highlightOnEnable || previewInSceneView);

        internal static OutlineHighlight FindFor(Renderer r)
        {
            for (var t = r.transform; t != null; t = t.parent)
            {
                if (t.TryGetComponent<OutlineHighlight>(out var h) && h.isActiveAndEnabled
                    && (t == r.transform || h.includeChildren)) return h;
            }
            return null;
        }
        internal OutlineStyle Resolve(OutlineStyle incoming)
        {
            if (!overrideStyle) return incoming;
            return overrideColor ? style : style.WithColor(incoming.color);
        }
    }
}
