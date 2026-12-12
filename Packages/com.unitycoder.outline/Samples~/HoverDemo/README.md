# Hover and Style Demo

1. Install the Outline Renderer Feature on the Universal Renderer Data used by your camera.
2. Add a few mesh objects with colliders (cubes, spheres, etc.) to a URP scene.
3. For mouse hover, attach OutlineHoverExample to the camera. Move the mouse to highlight; click to select or clear selection.
4. For interactive style testing, add OutlineStyleDemo to an empty GameObject and assign target GameObjects. Place an opaque cube in front of one target to test visible-only and X-ray modes.
5. Enter Play mode. Use the style demo buttons to change width, pattern, kernel, visibility and quality.

The hover sample works with either the legacy input manager or the Input System package. If importing the sample into a custom assembly definition, add an Input System reference when applicable. The IMGUI style demo is for desktop validation, not XR UI. For VR, call the same manager methods using an XR controller raycast or interaction event.
