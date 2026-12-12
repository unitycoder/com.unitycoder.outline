using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Scripting.LifecycleManagement;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace UnityCoder.Outline
{
    [NoAutoStaticsCleanup] // Active is reset explicitly at SubsystemRegistration.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1000)]
    [AddComponentMenu("UnityCoder/Mesh Outline/Outline Manager")]
    public sealed class OutlineManager : MonoBehaviour
    {
        public OutlineStyle defaultStyle = OutlineStyle.Default;
        public OutlineQuality quality = OutlineQuality.Auto;
        public bool includeChildren = true;
        public bool respectMaterialAlphaClip = true;
        public bool persistAcrossScenes;
        [Min(0f)] public float depthBias = 0.02f;
        [Min(0f)] public float relativeDepthBias = 0.0001f;

        public static OutlineManager Active { get; private set; }
        public static OutlineManager Instance
        {
            get
            {
                if (Active) return Active;
                if (!Application.isPlaying) return null;
                var go = new GameObject("Outline Manager");
                return go.AddComponent<OutlineManager>();
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() => Active = null;

        struct Request
        {
            public Renderer renderer;
            public OutlineStyle style;
        }
        sealed class Channel
        {
            public readonly List<Request> items = new List<Request>();
            public readonly HashSet<Renderer> seen = new HashSet<Renderer>();
            public void Clear() { items.Clear(); seen.Clear(); }
        }
        readonly Channel transient = new Channel();
        readonly Dictionary<string, Channel> channels = new Dictionary<string, Channel>(StringComparer.Ordinal);
        readonly List<string> channelOrder = new List<string>();
        readonly List<Renderer> scratch = new List<Renderer>();

        void OnEnable()
        {
            if (Active && Active != this)
            {
                Debug.LogWarning("Only one OutlineManager can be active.", this);
                enabled = false;
                return;
            }
            Active = this;
            if (persistAcrossScenes && Application.isPlaying)
            {
                if (transform.parent == null) DontDestroyOnLoad(gameObject);
                else Debug.LogWarning("Persistent OutlineManager must be on a root GameObject.", this);
            }
        }
        void OnDisable() { if (Active == this) Active = null; }

        public void SetOutline(GameObject target) => SetOutline(target, defaultStyle);
        public void SetOutline(GameObject target, Color color) => SetOutline(target, defaultStyle.WithColor(color));
        public void SetOutline(GameObject target, OutlineStyle style)
        { transient.Clear(); Add(transient, target, style); }
        public void SetOutline(Renderer target) => SetOutline(target, defaultStyle);
        public void SetOutline(Renderer target, Color color) => SetOutline(target, defaultStyle.WithColor(color));
        public void SetOutline(Renderer target, OutlineStyle style)
        { transient.Clear(); Add(transient, target, style); }
        public void SetOutline(GameObject[] targets) => SetOutline(targets, defaultStyle);
        public void SetOutline(GameObject[] targets, Color color) => SetOutline(targets, defaultStyle.WithColor(color));
        public void SetOutline(GameObject[] targets, OutlineStyle style)
        { transient.Clear(); Add(transient, targets, style); }
        public void SetOutline(Renderer[] targets) => SetOutline(targets, defaultStyle);
        public void SetOutline(Renderer[] targets, Color color) => SetOutline(targets, defaultStyle.WithColor(color));
        public void SetOutline(Renderer[] targets, OutlineStyle style)
        { transient.Clear(); Add(transient, targets, style); }
        public void SetOutlines(GameObject[] targets, Color color) => SetOutline(targets, color);
        public void SetOutlines(GameObject[] targets, OutlineStyle style) => SetOutline(targets, style);
        public void SetOutlines(Renderer[] targets, Color color) => SetOutline(targets, color);
        public void SetOutlines(Renderer[] targets, OutlineStyle style) => SetOutline(targets, style);
        public void ClearOutline() => transient.Clear();
        public void ClearOutlines() => ClearOutline();

        public void SetChannel(string name, GameObject target, Color color) => SetChannel(name, target, defaultStyle.WithColor(color));
        public void SetChannel(string name, GameObject target, OutlineStyle style) { var c = ReplaceChannel(name); Add(c, target, style); }
        public void SetChannel(string name, Renderer target, Color color) => SetChannel(name, target, defaultStyle.WithColor(color));
        public void SetChannel(string name, Renderer target, OutlineStyle style) { var c = ReplaceChannel(name); Add(c, target, style); }
        public void SetChannel(string name, GameObject[] targets, Color color) => SetChannel(name, targets, defaultStyle.WithColor(color));
        public void SetChannel(string name, GameObject[] targets, OutlineStyle style) { var c = ReplaceChannel(name); Add(c, targets, style); }
        public void SetChannel(string name, Renderer[] targets, Color color) => SetChannel(name, targets, defaultStyle.WithColor(color));
        public void SetChannel(string name, Renderer[] targets, OutlineStyle style) { var c = ReplaceChannel(name); Add(c, targets, style); }
        public void ClearChannel(string name)
        {
            if (name != null && channels.Remove(name)) channelOrder.Remove(name);
        }
        public void ClearAll()
        { transient.Clear(); channels.Clear(); channelOrder.Clear(); }
        Channel ReplaceChannel(string name)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("Channel name must not be empty.", nameof(name));
            if (!channels.TryGetValue(name, out var channel))
            {
                channel = new Channel(); channels.Add(name, channel); channelOrder.Add(name);
            }
            channel.Clear();
            return channel;
        }
        void Add(Channel c, GameObject[] targets, OutlineStyle style)
        { if (targets != null) foreach (var target in targets) Add(c, target, style); }
        void Add(Channel c, Renderer[] targets, OutlineStyle style)
        { if (targets != null) foreach (var target in targets) Add(c, target, style); }
        void Add(Channel c, GameObject target, OutlineStyle style)
        {
            if (!target) return;
            scratch.Clear();
            if (includeChildren) target.GetComponentsInChildren<Renderer>(true, scratch);
            else target.GetComponents<Renderer>(scratch);
            foreach (var r in scratch) Add(c, r, style);
        }
        static void Add(Channel c, Renderer r, OutlineStyle style)
        {
            if (r && (r is MeshRenderer || r is SkinnedMeshRenderer) && c.seen.Add(r))
                c.items.Add(new Request { renderer = r, style = style });
        }
        internal bool HasRequests
        {
            get
            {
                if (transient.items.Count > 0) return true;
                foreach (var c in channels.Values) if (c.items.Count > 0) return true;
                foreach (var h in OutlineHighlight.Active) if (h && h.IsHighlighted && !h.excludeFromOutline) return true;
                return false;
            }
        }
        internal sealed class Group
        {
            public OutlineStyle style;
            public readonly List<DrawItem> draws = new List<DrawItem>();
        }
        internal struct DrawItem
        {
            public Renderer renderer;
            public int submesh;
            public Material sourceMaterial;
            public Texture alphaTexture;
            public Vector4 alphaST;
            public float cutoff, alpha;
        }

        [NoAutoStaticsCleanup] // Cached shader property IDs are immutable.
        internal sealed class Collector
        {
            readonly List<Material> materialScratch = new List<Material>();
            readonly Dictionary<Renderer, OutlineStyle> resolved = new Dictionary<Renderer, OutlineStyle>();
            readonly List<Renderer> resolvedOrder = new List<Renderer>();
            readonly Plane[] frustum = new Plane[6];

#if UNITY_EDITOR
            readonly List<Renderer> previewRenderers = new List<Renderer>();
            internal static bool IsInSceneView(GameObject go, Camera camera)
            {
                return StageUtility.IsGameObjectRenderedByCamera(go, camera)
                    && !SceneVisibilityManager.instance.IsHidden(go);
            }
#endif

            void Resolve(Renderer r, OutlineStyle style, bool persistent)
            {
                if (!r) return;
                var h = OutlineHighlight.FindFor(r);
                if (h && h.excludeFromOutline) return;
                if (h && (!persistent || h.overrideStyle)) style = h.Resolve(style);
                if (!resolved.ContainsKey(r)) resolvedOrder.Add(r);
                resolved[r] = style.Sanitized();
            }
            void Resolve(Channel c)
            {
                // Remove destroyed Unity objects without reallocating the channel.
                for (int i = c.items.Count - 1; i >= 0; --i)
                {
                    var item = c.items[i];
                    if (!item.renderer) { c.seen.Remove(item.renderer); c.items.RemoveAt(i); }
                }
                foreach (var item in c.items) Resolve(item.renderer, item.style, false);
            }
            static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
            static readonly int MainTex = Shader.PropertyToID("_MainTex");
            static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
            static readonly int MainColor = Shader.PropertyToID("_Color");
            static readonly int AlphaClip = Shader.PropertyToID("_AlphaClip");
            static readonly int Cutoff = Shader.PropertyToID("_Cutoff");

            DrawItem BuildDraw(Renderer r, int submesh, Material material, bool respectMaterialAlphaClip)
            {
                var item = new DrawItem { renderer = r, submesh = submesh, alphaST = new Vector4(1,1,0,0), alpha = 1, cutoff = -1 };
                if (!respectMaterialAlphaClip || !material) return item;
                if (!(material.IsKeywordEnabled("_ALPHATEST_ON") || (material.HasProperty(AlphaClip) && material.GetFloat(AlphaClip) > 0.5f))) return item;
                int texId = material.HasProperty(BaseMap) ? BaseMap : MainTex;
                if (material.HasProperty(texId))
                {
                    item.alphaTexture = material.GetTexture(texId);
                    var scale = material.GetTextureScale(texId); var offset = material.GetTextureOffset(texId);
                    item.alphaST = new Vector4(scale.x, scale.y, offset.x, offset.y);
                }
                item.sourceMaterial = material;
                item.cutoff = material.HasProperty(Cutoff) ? material.GetFloat(Cutoff) : 0.5f;
                int colorId = material.HasProperty(BaseColor) ? BaseColor : MainColor;
                if (material.HasProperty(colorId)) item.alpha = material.GetColor(colorId).a;
                return item;
            }
            internal List<Group> Collect(Camera camera, OutlineManager manager, bool editPreview)
            {
                resolved.Clear(); resolvedOrder.Clear();
#if UNITY_EDITOR
                if (editPreview)
                {
                    // Only scan in Edit mode. Never create a manager, mutate scene state,
                    // or register edit-mode objects in the runtime selection registry.
                    foreach (var h in StageUtility.GetCurrentStageHandle().FindComponentsOfType<OutlineHighlight>())
                    {
                        if (!h || !h.WantsEditPreview || !IsInSceneView(h.gameObject, camera)) continue;
                        previewRenderers.Clear();
                        if (h.includeChildren) h.GetComponentsInChildren<Renderer>(true, previewRenderers);
                        else h.GetComponents<Renderer>(previewRenderers);
                        foreach (var r in previewRenderers) Resolve(r, h.style, true);
                    }
                }
                else
#endif
                {
                    foreach (var h in OutlineHighlight.Active)
                    {
                        if (!h || !h.isActiveAndEnabled || !h.IsHighlighted || h.excludeFromOutline) continue;
                        foreach (var r in h.Renderers) Resolve(r, h.style, true);
                    }
                    if (manager)
                    {
                        foreach (string name in manager.channelOrder) Resolve(manager.channels[name]);
                        Resolve(manager.transient);
                    }
                }
                bool respectMaterialAlphaClip = !manager || manager.respectMaterialAlphaClip;
                var groups = new List<Group>();
                var byStyle = new Dictionary<OutlineStyle, Group>();
                bool cull = !camera.stereoEnabled;
                if (cull) GeometryUtility.CalculateFrustumPlanes(camera, frustum);
                foreach (var r in resolvedOrder)
                {
                    if (!r || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy
                        || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly
                        || (camera.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
#if UNITY_EDITOR
                    if (camera.cameraType == CameraType.SceneView && !IsInSceneView(r.gameObject, camera)) continue;
#endif
                    if (cull && !GeometryUtility.TestPlanesAABB(frustum, r.bounds)) continue;
                    Mesh mesh = null;
                    if (r is SkinnedMeshRenderer skinned) mesh = skinned.sharedMesh;
                    else if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf)) mesh = mf.sharedMesh;
                    if (!mesh || mesh.subMeshCount == 0) continue;
                    var style = resolved[r];
                    Group group;
                    if (!style.mergeSameStyle || !byStyle.TryGetValue(style, out group))
                    {
                        group = new Group { style = style };
                        if (style.mergeSameStyle) byStyle.Add(style, group);
                        groups.Add(group);
                    }
                    materialScratch.Clear(); r.GetSharedMaterials(materialScratch);
                    for (int i = 0; i < mesh.subMeshCount; ++i)
                    {
                        Material mat = materialScratch.Count == 0 ? null : materialScratch[Mathf.Min(i, materialScratch.Count - 1)];
                        group.draws.Add(BuildDraw(r, i, mat, respectMaterialAlphaClip));
                    }
                }
                return groups;
            }
        }
    }
}
