# Changelog

## 1.0.2

- Rename package to `com.unitycoder.outline`, namespace and assemblies to `UnityCoder.Outline`, and update editor menus and shader paths.
- Preserve existing Unity asset GUIDs.
- Add Git URL installation and refresh GitHub README.

## 1.0.1

- Mark manually reset static registries and cached shader IDs with Unity lifecycle attributes for Unity 6.7.
- Remove reflection-camera option; CameraType.Reflection is always excluded.
- Add true Edit mode Scene view previews, including persistent highlights and an independent preview-only toggle. No runtime manager or temporary scene objects are needed for previews.
- Repaint Scene view after Inspector changes and while editing animated highlights. Filter Scene view targets by stage and editor visibility.
- Document Forward, Forward+, Deferred and Deferred+ compatibility by design; Unity and device tests are still required.

## 1.0.0

- Initial source implementation for Unity 6.7 URP Render Graph.
- Runtime selection manager, independent channels, optional component overrides, HDR outlines, visibility modes, animated patterns and quality presets.
- XR-aware mask and composite shaders, editor setup helper, hover and style samples.
