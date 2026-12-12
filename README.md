# UnityCoder Outline

<img width="1023" height="668" alt="image" src="https://github.com/user-attachments/assets/bb7e8b25-4c2d-4045-a3ad-1a8d2582a4c2" />

Mesh selection, highlighting and HDR screen-space outlines for Unity 6.7+ and the Universal Render Pipeline (URP). Useful for games, mouse-over effects, object selection, CAD and visualization tools, and VR interactions.

Uses Render Graph and mesh silhouette masks without modifying source meshes or materials, duplicating GameObjects, or requiring dedicated layers.

## Features

- Simple manager API for GameObjects, Renderers and arrays of either.
- Automatic replacement of previous hover outlines and independent named selection channels.
- Outer, inner, combined outlines and silhouette fill.
- Visible-only, through-wall and X-ray visibility modes.
- Solid, dashed, animated marching ants and pulsing patterns.
- HDR colors for Bloom, separate occluded colors and adjustable width and opacity.
- Rounded and box kernels, with desktop and mobile/VR quality presets.
- MeshRenderer, SkinnedMeshRenderer, child renderers and multiple submeshes.
- Optional per-object style overrides, permanent highlights and Edit mode Scene view previews.
- Designed for Forward, Forward+, Deferred and Deferred+, including XR single-pass instanced and multiview rendering.

## Installation

In Unity, open **Window > Package Management > Package Manager**, click **+**, choose **Install package from git URL** (or **Add package from git URL**) and paste:

```text
https://github.com/unitycoder/com.unitycoder.outline.git?path=/Packages/com.unitycoder.outline
```

Alternatively, add the following entry to the existing `dependencies` object in your project's `Packages/manifest.json`:

```json
"com.unitycoder.outline": "https://github.com/unitycoder/com.unitycoder.outline.git?path=/Packages/com.unitycoder.outline"
```

You can also install a local tarball using Package Manager or extract the `com.unitycoder.outline` folder into your project's `Packages` directory.

Requires Unity 6.7 (6000.7), URP 17.7 or a newer compatible version, and the 3D Universal Renderer with Render Graph enabled. Git must be installed for Git URL installation. Built-in, HDRP and the 2D Renderer are not supported.

## Setup

1. Select the **Universal Renderer Data** asset used by your camera (not the URP pipeline asset itself).
2. In the Inspector, select **Add Renderer Feature > Outline Renderer Feature**. Alternatively use **Tools > UnityCoder > Mesh Outline > Add Feature to Selected Renderer**.
3. Optionally add an Outline Manager using **GameObject > UnityCoder > Mesh Outline Manager** to customize defaults. Otherwise `OutlineManager.Instance` creates one automatically at runtime.
4. Repeat the renderer feature setup for each renderer data asset that should render outlines, including any separate Android renderer.

For glowing outlines, enable camera/pipeline HDR, post-processing and Bloom in a Volume. The outline is composited before post-processing.

## Quick start

```csharp
using UnityEngine;
using UnityCoder.Outline;

// Inside a runtime method:
var manager = OutlineManager.Instance;
manager.SetOutline(gameObject, Color.yellow);
```

Each `SetOutline()` replaces the previous transient selection, making it suitable for mouse hover and raycast-based VR selection.

```csharp
manager.SetOutline(targetGameObject, Color.cyan);
manager.SetOutline(targetRenderer, Color.red);
manager.SetOutline(new GameObject[] { objectA, objectB }, Color.yellow);
manager.SetOutline(new Renderer[] { rendererA, rendererB }, Color.green);
manager.SetOutline(gameObject, new Color(0.2f, 3f, 5f, 1f)); // HDR
manager.ClearOutline();
```

GameObject requests include child renderers by default. Renderer requests affect only the supplied renderers. An empty array or typed null clears the transient selection; use `ClearOutline()` to avoid ambiguous null overloads. All calls are main-thread only.

### Independent selection channels

Keep persistent selections separate from hover outlines:

```csharp
manager.SetChannel("Selection", selectedObjects, Color.yellow);
manager.SetChannel("Objectives", objectiveObjects, Color.green);
manager.SetOutline(hoveredObject, Color.cyan);

manager.ClearOutline();             // Only hover
manager.ClearChannel("Selection");  // Only selection
manager.ClearAll();                 // All manager requests
```

If a renderer belongs to multiple requests, transient selection takes priority, followed by named channels in reverse creation order, then component highlights. `ClearAll()` does not disable autonomous component highlights.

## Outline styles

```csharp
var style = OutlineStyle.Default;
style.color = new Color(4f, 1f, 0.1f, 1f);
style.width = 4f;
style.placement = OutlinePlacement.Both;
style.visibility = OutlineVisibility.XRay;
style.occludedColor = Color.blue;
style.occludedOpacity = 0.35f;
style.fillOpacity = 0.08f;
manager.SetOutline(gameObject, style);
```

| Setting | Options |
| --- | --- |
| Placement | Outer, Inner, Both, FillOnly |
| Visibility | VisibleOnly, Always, XRay |
| Pattern | Solid, Dashed, MarchingAnts, Pulse |
| Kernel | Rounded, Box |
| Width | 0.5-16 camera render pixels |
| Color | Primary, occluded and alternate HDR colors |
| Opacity | Outline alpha, occluded opacity and fill opacity |
| Animation | Pattern length/speed, pulse frequency/minimum opacity |
| Merge same style | Combined silhouette or separate renderer boundaries |

Use `OutlineStyle.Default` as a starting point instead of `new OutlineStyle()`, which initializes all fields to zero. `Always` renders the whole silhouette through walls; `XRay` uses a separate tint for hidden portions. `VisibleOnly` uses camera depth to mask hidden parts.

### Marching ants

```csharp
var style = OutlineStyle.MarchingAnts;
style.width = 2f;
style.patternLength = 10f;
style.patternSpeed = 30f;
manager.SetOutline(gameObject, style);
```

The Photoshop-inspired effect uses animated screen-space stripes, not an exact contour-distance calculation.

## Scene view and permanent outlines

Add the **Outline Highlight** component to a mesh or parent GameObject. Ensure **Show In Scene View** is enabled on the renderer feature (enabled by default).

| Component setting | Behavior |
| --- | --- |
| Highlight On Enable | Permanent runtime highlight and Edit mode preview |
| Preview In Scene View | Edit mode preview without permanent runtime highlight |
| Override Style | Use component settings for manager requests |
| Override Color | Also replace the primary color supplied by the manager |
| Exclude From Outline | Exclude renderers governed by the component |
| Include Children | Apply to descendant renderers |

Adjust the component's style in the Inspector to preview it without entering Play mode. No manager is required for Edit mode previews. Outlines remain visible when deselecting the object. If a deselected animated outline stops moving, enable continuous Scene view refresh. Play mode Scene view displays actual runtime selections.

Persistent highlights can also be toggled from scripts:

```csharp
highlight.SetHighlighted(true);
highlight.SetHighlighted(false);
highlight.RefreshRenderers(); // Refresh after hierarchy changes
```

## Quality presets

Set quality in the manager Inspector or from a script:

```csharp
manager.quality = OutlineQuality.Quest;
```

| Preset | Mask resolution | Radial taps per ring | Max rings | Suggested use |
| --- | --- | --- | --- | --- |
| Auto | Platform-specific | - | - | Quest on Android, High elsewhere |
| Quest | 50% | 8 | 2 | Standalone VR/mobile |
| Balanced | 75% | 8 | 4 | PC VR and mid-range PC |
| High | 100% | 8 | 6 | Desktop |
| Ultra | 100% | 16 | 8 | High-quality desktop tools |

Mask resolution is per dimension. The Box kernel uses separate mask-resolution filters. Identical complete styles share a mask by default; different styles/colors increase the number of passes. No outline rendering passes are enqueued when there are no eligible targets. For large selections, reuse styles where possible.

## Compatibility

| Configuration | Status |
| --- | --- |
| Unity 6.7+ / URP Render Graph | Target |
| Forward / Forward+ | Designed for both |
| Deferred / Deferred+ | Designed for both |
| PC VR / single-pass instanced | Designed for XR |
| Meta Quest / Vulkan / multiview | Designed for XR |
| Scene view / Edit mode | Implemented |
| Built-in / HDRP / 2D Renderer | Not supported |

The feature uses camera depth rather than the G-buffer, normals or a specific lighting loop. XR shaders use stereo-aware textures and SRP Blitter, not legacy CommandBuffer.Blit. No compute shaders are required.

For Quest, start with Vulkan, the Quest preset, a 2-4 pixel solid outline and one style group. Start with fixed render scale and foveated rendering disabled. Force Intermediate Color is enabled by default for consistent target orientation but can add bandwidth cost. Disable Tile-Only mode if it prevents sampling intermediate textures. HDR/Bloom availability depends on the platform and camera.

## Samples

Import **Mouse Hover and Selection** from the package's Samples tab. It includes a mouse-ray hover and click-selection example, plus an interactive style demo for testing outline patterns, quality and occlusion.

## Limitations

- Alpha clipping approximates common material properties; custom shader masks, vertex deformation and transparent material alpha are not reproduced.
- Non-depth-writing transparent occluders do not block outlines. Reduced-resolution masks may show occlusion halos or miss thin details; adjust depth bias or quality if needed.
- Manual draws do not automatically follow URP LOD selection; pass the active LOD Renderer for LOD groups. Identical merged silhouettes do not show internal boundaries.
- Reflection and Preview camera types are excluded. Overlay cameras are disabled by default. Custom Game-type reflection cameras are not automatically identifiable.
- Dynamic resolution, foveated rendering, camera stacking, static batching and unusual viewport configurations require additional testing.
- The package has been statically reviewed, but not compiled or run in Unity or tested on XR hardware in the delivery environment. Rendering-path and XR compatibility are design targets, not verified device results.

## Migrating from the previous package name

Remove the old `com.kelobyte.meshoutline` package before installing this one. Update C# imports from `Kelobyte.MeshOutline` to `UnityCoder.Outline` and update assembly references by name if used. Existing `.meta` GUIDs are preserved to help retain script and renderer feature references, but verify serialized references after migration. Do not install both packages together.
