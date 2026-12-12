using UnityEngine;
using UnityCoder.Outline;

// Assign one or more objects, including one partially behind a wall.
// This simple desktop IMGUI demo is not intended for XR UI.
public sealed class OutlineStyleDemo : MonoBehaviour
{
    public GameObject[] targets;
    public OutlineStyle style = OutlineStyle.Default;
    public OutlineQuality quality = OutlineQuality.Auto;
    bool active = true;
    readonly string[] placements = { "Outer", "Inner", "Both", "Fill" };
    readonly string[] visibility = { "Visible", "Always", "X-Ray" };
    readonly string[] patterns = { "Solid", "Dashed", "Ants", "Pulse" };
    readonly string[] qualities = { "Auto", "Quest", "Balanced", "High", "Ultra" };
    readonly string[] kernels = { "Round", "Box" };

    void Start() => Apply();
    void Apply()
    {
        var manager = OutlineManager.Instance;
        if (!manager) return;
        manager.quality = quality;
        if (active) manager.SetChannel("Style Demo", targets, style);
        else manager.ClearChannel("Style Demo");
    }
    void OnGUI()
    {
        GUILayout.BeginArea(new Rect(12, 12, 420, 345), GUI.skin.box);
        GUILayout.Label("Mesh Outline - Style Demo");
        active = GUILayout.Toggle(active, "Enable demo selection");
        GUILayout.Label("Placement");
        style.placement = (OutlinePlacement)GUILayout.Toolbar((int)style.placement, placements);
        GUILayout.Label("Visibility");
        style.visibility = (OutlineVisibility)GUILayout.Toolbar((int)style.visibility, visibility);
        GUILayout.Label("Pattern");
        style.pattern = (OutlinePattern)GUILayout.Toolbar((int)style.pattern, patterns);
        GUILayout.Label("Quality");
        quality = (OutlineQuality)GUILayout.Toolbar((int)quality, qualities);
        style.kernel = (OutlineKernel)GUILayout.Toolbar((int)style.kernel, kernels);
        GUILayout.Label("Width: " + style.width.ToString("0.0") + " render pixels");
        style.width = GUILayout.HorizontalSlider(style.width, 0.5f, 16f);
        GUILayout.Label("Fill opacity: " + style.fillOpacity.ToString("0.00"));
        style.fillOpacity = GUILayout.HorizontalSlider(style.fillOpacity, 0, 1);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("HDR cyan")) { style.color = new Color(0.2f, 3f, 5f, 1f); GUI.changed = true; }
        if (GUILayout.Button("Ants preset")) { style = OutlineStyle.MarchingAnts; GUI.changed = true; }
        if (GUILayout.Button("Reset")) { style = OutlineStyle.Default; GUI.changed = true; }
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
        if (GUI.changed) Apply();
    }
    void OnDisable()
    {
        var manager = OutlineManager.Active;
        if (manager) manager.ClearChannel("Style Demo");
    }
}
