using System.Collections.Generic;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace UnityCoder.Outline
{
    [DisallowMultipleRendererFeature]
    public sealed class OutlineRendererFeature : ScriptableRendererFeature
    {
        [SerializeField, Tooltip("Render outlines in the Scene view, including Edit mode previews.")] bool showInSceneView = true;
        [SerializeField, Tooltip("Force an intermediate color target for consistent orientation. Disable only after testing your renderer and XR configuration.")] bool forceIntermediateColor = true;
        [SerializeField] bool showInOverlayCameras;
        [SerializeField] Shader maskShader;
        [SerializeField] Shader compositeShader;
        Material maskMaterial, compositeMaterial;
        OutlinePass pass;
        readonly OutlineManager.Collector collector = new OutlineManager.Collector();
        bool warned;

        public override void Create()
        {
            Release();
            if (!maskShader) maskShader = Resources.Load<Shader>("UnityCoderOutline/OutlineMask");
            if (!compositeShader) compositeShader = Resources.Load<Shader>("UnityCoderOutline/OutlineComposite");
            if (!maskShader || !compositeShader) return;
            maskMaterial = CoreUtils.CreateEngineMaterial(maskShader);
            maskMaterial.enableInstancing = true;
            compositeMaterial = CoreUtils.CreateEngineMaterial(compositeShader);
            pass = new OutlinePass(maskMaterial, compositeMaterial)
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing
            };
        }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var cameraData = renderingData.cameraData;
            var camera = cameraData.camera;
            if (camera.cameraType == CameraType.Preview || camera.cameraType == CameraType.Reflection
                || (!showInSceneView && camera.cameraType == CameraType.SceneView)
                || (!showInOverlayCameras && cameraData.renderType == CameraRenderType.Overlay)) return;

            var manager = OutlineManager.Active;
            bool editPreview = false;
#if UNITY_EDITOR
            editPreview = !Application.isPlaying && camera.cameraType == CameraType.SceneView;
            if (editPreview)
            {
                // A manager is optional in Edit mode. Use its quality and depth settings
                // if there is an enabled manager in the camera's stage.
                manager = null;
                foreach (var candidate in StageUtility.GetCurrentStageHandle().FindComponentsOfType<OutlineManager>())
                {
                    if (candidate.isActiveAndEnabled && StageUtility.IsGameObjectRenderedByCamera(candidate.gameObject, camera))
                    { manager = candidate; break; }
                }
            }
#endif
            if (!editPreview && (!manager || !manager.isActiveAndEnabled || !manager.HasRequests)) return;
            if (pass == null)
            {
                if (!warned) { Debug.LogWarning("Mesh Outline shaders are missing. Reimport the package."); warned = true; }
                return;
            }
            var groups = collector.Collect(camera, manager, editPreview);
            if (groups.Count == 0) return;
            pass.requiresIntermediateTexture = forceIntermediateColor;
            float time = Time.unscaledTime;
#if UNITY_EDITOR
            if (editPreview) time = (float)EditorApplication.timeSinceStartup;
#endif
            pass.Setup(groups, QualityConfig.Get(manager ? manager.quality : OutlineQuality.Auto),
                manager ? manager.depthBias : 0.02f, manager ? manager.relativeDepthBias : 0.0001f, time);
            renderer.EnqueuePass(pass);
        }
        protected override void Dispose(bool disposing) => Release();
        void Release()
        {
            if (pass != null) pass.Release();
            pass = null;
            CoreUtils.Destroy(maskMaterial); CoreUtils.Destroy(compositeMaterial);
            maskMaterial = compositeMaterial = null;
        }

        [NoAutoStaticsCleanup] // Cached shader property IDs are immutable.
        sealed class OutlinePass : ScriptableRenderPass
        {
            static readonly Vector4 ScaleBias = new Vector4(1,1,0,0);
            static readonly int MaskSize = Shader.PropertyToID("_KMO_MaskSize");
            static readonly int DepthParams = Shader.PropertyToID("_KMO_DepthParams");
            static readonly int AlphaTexture = Shader.PropertyToID("_KMO_AlphaTex");
            static readonly int AlphaST = Shader.PropertyToID("_KMO_AlphaST");
            static readonly int AlphaParams = Shader.PropertyToID("_KMO_AlphaParams");
            static readonly int Radius = Shader.PropertyToID("_KMO_Radius");
            static readonly int Sampling = Shader.PropertyToID("_KMO_Sampling");
            static readonly int Style = Shader.PropertyToID("_KMO_Style");
            static readonly int Pattern = Shader.PropertyToID("_KMO_Pattern");
            static readonly int Animation = Shader.PropertyToID("_KMO_Animation");
            static readonly int ColorId = Shader.PropertyToID("_KMO_Color");
            static readonly int HiddenColor = Shader.PropertyToID("_KMO_HiddenColor");
            static readonly int AlternateColor = Shader.PropertyToID("_KMO_AlternateColor");
            static readonly int FilteredMask = Shader.PropertyToID("_KMO_FilteredMask");
            readonly Material maskMaterial, compositeMaterial;
            readonly Dictionary<Material, Material> alphaMaterials = new Dictionary<Material, Material>();
            readonly List<Material> deadMaterials = new List<Material>();
            List<OutlineManager.Group> groups;
            QualityConfig quality;
            float depthBias, relativeDepthBias, time;
            bool warnedDepth;

            public OutlinePass(Material mask, Material composite)
            { maskMaterial = mask; compositeMaterial = composite; profilingSampler = new ProfilingSampler("Mesh Outline"); }
            public void Setup(List<OutlineManager.Group> groups, QualityConfig quality, float depthBias, float relativeDepthBias, float time)
            {
                this.groups = groups; this.quality = quality; this.time = time;
                this.depthBias = Mathf.Max(0, depthBias); this.relativeDepthBias = Mathf.Max(0, relativeDepthBias);
                bool needsDepth = false;
                foreach (var group in groups) if (group.style.visibility != OutlineVisibility.Always) needsDepth = true;
                ConfigureInput(needsDepth ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None);
            }
            public void Release()
            {
                foreach (var m in alphaMaterials.Values) CoreUtils.Destroy(m);
                alphaMaterials.Clear(); groups = null;
            }
            void PruneMaterials()
            {
                deadMaterials.Clear();
                foreach (var pair in alphaMaterials) if (!pair.Key) deadMaterials.Add(pair.Key);
                foreach (var key in deadMaterials) { CoreUtils.Destroy(alphaMaterials[key]); alphaMaterials.Remove(key); }
            }
            Material GetMaskMaterial(OutlineManager.DrawItem draw)
            {
                if (!draw.sourceMaterial || draw.cutoff < 0f) return maskMaterial;
                if (!alphaMaterials.TryGetValue(draw.sourceMaterial, out var mat))
                {
                    mat = CoreUtils.CreateEngineMaterial(maskMaterial.shader);
                    mat.enableInstancing = true;
                    alphaMaterials.Add(draw.sourceMaterial, mat);
                }
                mat.SetTexture(AlphaTexture, draw.alphaTexture ? draw.alphaTexture : Texture2D.whiteTexture);
                mat.SetVector(AlphaST, draw.alphaST);
                mat.SetVector(AlphaParams, new Vector4(draw.cutoff, draw.alpha, 0, 0));
                return mat;
            }
            struct DrawCommand
            {
                public Renderer renderer;
                public Material material;
                public int submesh;
            }
            class MaskData
            {
                public DrawCommand[] draws;
                public Vector4 size, depthParams;
            }
            class FilterData
            {
                public TextureHandle source;
                public Material material;
                public Vector4 radius;
                public int shaderPass;
            }
            class CompositeData
            {
                public TextureHandle mask, filtered;
                public Material material;
                public Vector4 radius, sampling, style, pattern, animation;
                public Vector4 color, hiddenColor, alternateColor;
                public bool box;
            }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameContext)
            {
                if (groups == null || groups.Count == 0) return;
                var resources = frameContext.Get<UniversalResourceData>();
                var cameraData = frameContext.Get<UniversalCameraData>();
                var cameraColor = resources.activeColorTexture;
                if (!cameraColor.IsValid()) return;
                var cameraDesc = cameraData.cameraTargetDescriptor;
                // Explicit dimensions with the camera's XR layout; do not inherit MSAA,
                // memoryless, VRS, dynamic resolution or depth flags from the color target.
                var desc = new TextureDesc(Mathf.Max(1, Mathf.CeilToInt(cameraDesc.width * quality.scale)),
                    Mathf.Max(1, Mathf.CeilToInt(cameraDesc.height * quality.scale)))
                {
                    dimension = cameraDesc.dimension,
                    slices = Mathf.Max(1, cameraDesc.volumeDepth),
                    vrUsage = cameraDesc.vrUsage,
                    format = GraphicsFormat.R8G8B8A8_UNorm,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    msaaSamples = MSAASamples.None,
                    clearColor = Color.clear,
                    clearBuffer = true,
                    name = "Mesh Outline Mask"
                };
                var size = new Vector4(desc.width, desc.height, 1f / desc.width, 1f / desc.height);
                var depth = resources.cameraDepthTexture;
                PruneMaterials();
                foreach (var group in groups)
                {
                    var style = group.style;
                    bool depthNeeded = style.visibility != OutlineVisibility.Always;
                    bool useDepth = depthNeeded && depth.IsValid();
                    if (depthNeeded && !useDepth && !warnedDepth)
                    {
                        Debug.LogWarning("Mesh Outline: camera depth is unavailable; using unoccluded masks for this camera.");
                        warnedDepth = true;
                    }
                    var mask = graph.CreateTexture(desc);
                    using (var builder = graph.AddRasterRenderPass<MaskData>("Mesh Outline / Mask", out var data))
                    {
                        data.draws = new DrawCommand[group.draws.Count];
                        for (int i = 0; i < group.draws.Count; ++i)
                        {
                            var draw = group.draws[i];
                            data.draws[i] = new DrawCommand { renderer = draw.renderer, submesh = draw.submesh, material = GetMaskMaterial(draw) };
                        }
                        data.size = size;
                        data.depthParams = new Vector4(useDepth ? 1f : 0f, depthBias, relativeDepthBias, 0f);
                        if (useDepth) builder.UseTexture(depth, AccessFlags.Read);
                        builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                        builder.AllowGlobalStateModification(true);
                        builder.SetRenderFunc(static (MaskData d, RasterGraphContext ctx) =>
                        {
                            ctx.cmd.SetGlobalVector(MaskSize, d.size);
                            ctx.cmd.SetGlobalVector(DepthParams, d.depthParams);
                            foreach (var draw in d.draws)
                                if (draw.renderer) ctx.cmd.DrawRenderer(draw.renderer, draw.material, draw.submesh, 0);
                        });
                    }
                    var radius = new Vector4(style.width / Mathf.Max(1, cameraDesc.width),
                        style.width / Mathf.Max(1, cameraDesc.height), style.width * desc.width / Mathf.Max(1f, cameraDesc.width),
                        style.width * desc.height / Mathf.Max(1f, cameraDesc.height));
                    bool box = style.kernel == OutlineKernel.Box && style.placement != OutlinePlacement.FillOnly;
                    TextureHandle filtered = mask;
                    if (box)
                    {
                        var filterDesc = desc;
                        filterDesc.clearBuffer = false;
                        filterDesc.name = "Mesh Outline Horizontal";
                        var horizontal = graph.CreateTexture(filterDesc);
                        filterDesc.name = "Mesh Outline Filtered";
                        filtered = graph.CreateTexture(filterDesc);
                        AddFilter(graph, mask, horizontal, radius, 1, "Mesh Outline / Horizontal");
                        AddFilter(graph, horizontal, filtered, radius, 2, "Mesh Outline / Vertical");
                    }
                    using (var builder = graph.AddRasterRenderPass<CompositeData>("Mesh Outline / Composite", out var data))
                    {
                        data.mask = mask; data.filtered = filtered; data.box = box;
                        data.material = compositeMaterial; data.radius = radius;
                        data.sampling = new Vector4(quality.directions, Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(radius.z, radius.w) / 2f), 1, quality.rings), 0, 0);
                        data.style = new Vector4((int)style.placement, (int)style.visibility, style.fillOpacity, style.occludedOpacity);
                        data.pattern = new Vector4((int)style.pattern, style.patternLength, style.patternSpeed, time);
                        data.animation = new Vector4(style.pulseMinimum, style.pulseFrequency, cameraDesc.width, cameraDesc.height);
                        // Preserve HDR RGB. Colors supplied by API are used in project working color space.
                        data.color = style.color; data.hiddenColor = style.occludedColor; data.alternateColor = style.alternateColor;
                        builder.UseTexture(mask, AccessFlags.Read);
                        if (box) builder.UseTexture(filtered, AccessFlags.Read);
                        builder.SetRenderAttachment(cameraColor, 0, AccessFlags.ReadWrite);
                        builder.AllowGlobalStateModification(true);
                        builder.SetRenderFunc(static (CompositeData d, RasterGraphContext ctx) =>
                        {
                            ctx.cmd.SetGlobalVector(Radius, d.radius);
                            ctx.cmd.SetGlobalVector(Sampling, d.sampling);
                            ctx.cmd.SetGlobalVector(Style, d.style);
                            ctx.cmd.SetGlobalVector(Pattern, d.pattern);
                            ctx.cmd.SetGlobalVector(Animation, d.animation);
                            ctx.cmd.SetGlobalVector(ColorId, d.color);
                            ctx.cmd.SetGlobalVector(HiddenColor, d.hiddenColor);
                            ctx.cmd.SetGlobalVector(AlternateColor, d.alternateColor);
                            if (d.box) ctx.cmd.SetGlobalTexture(FilteredMask, d.filtered);
                            Blitter.BlitTexture(ctx.cmd, d.mask, ScaleBias, d.material, d.box ? 3 : 0);
                        });
                    }
                }
                groups = null;
            }
            void AddFilter(RenderGraph graph, TextureHandle source, TextureHandle dest, Vector4 radius, int shaderPass, string name)
            {
                using (var builder = graph.AddRasterRenderPass<FilterData>(name, out var data))
                {
                    data.source = source; data.material = compositeMaterial; data.radius = radius; data.shaderPass = shaderPass;
                    builder.UseTexture(source, AccessFlags.Read);
                    builder.SetRenderAttachment(dest, 0, AccessFlags.WriteAll);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc(static (FilterData d, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.SetGlobalVector(Radius, d.radius);
                        Blitter.BlitTexture(ctx.cmd, d.source, ScaleBias, d.material, d.shaderPass);
                    });
                }
            }
        }
    }
}
