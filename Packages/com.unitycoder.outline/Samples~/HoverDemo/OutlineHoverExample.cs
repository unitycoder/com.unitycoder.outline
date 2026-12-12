using UnityEngine;
using UnityCoder.Outline;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Add this to a camera or controller. The objects need colliders for raycasting.
public sealed class OutlineHoverExample : MonoBehaviour
{
    public Camera targetCamera;
    public LayerMask layers = ~0;
    [ColorUsage(true, true)] public Color hoverColor = new Color(0.1f, 2.5f, 4f, 1f);
    [ColorUsage(true, true)] public Color selectionColor = new Color(3f, 1f, 0.1f, 1f);
    public bool highlightAttachedRigidbody = true;
    public float maxDistance = 1000f;
    GameObject lastHover;
    GameObject selected;

    void Update()
    {
        if (!targetCamera) targetCamera = GetComponent<Camera>();
        if (!targetCamera) targetCamera = Camera.main;
        if (!targetCamera) return;
        Vector2 cursor;
        bool clicked;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current == null) return;
        cursor = Mouse.current.position.ReadValue();
        clicked = Mouse.current.leftButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        cursor = Input.mousePosition;
        clicked = Input.GetMouseButtonDown(0);
#else
        return;
#endif
#if ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
        var ray = targetCamera.ScreenPointToRay(cursor);
        GameObject target = null;
        if (Physics.Raycast(ray, out var hit, maxDistance, layers, QueryTriggerInteraction.Ignore))
            target = highlightAttachedRigidbody && hit.rigidbody ? hit.rigidbody.gameObject : hit.collider.gameObject;
        var manager = OutlineManager.Instance;
        if (target != lastHover)
        {
            if (target) manager.SetOutline(target, hoverColor);
            else manager.ClearOutline();
            lastHover = target;
        }
        if (clicked)
        {
            selected = target == selected ? null : target;
            if (selected) manager.SetChannel("Selection", selected, selectionColor);
            else manager.ClearChannel("Selection");
        }
#endif
    }
    void OnDisable()
    {
        var manager = OutlineManager.Active;
        if (manager)
        {
            manager.ClearOutline();
            manager.ClearChannel("Selection");
        }
        lastHover = null; selected = null;
    }
}
