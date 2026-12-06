using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>
/// Every touch interaction with the 3D model (and mouse in the Editor):
///  - tap on a part        → select it + show its info
///  - drag a part          → move it (on the plane of the target)
///  - drag on empty space  → rotate the model
///  - pinch with 2 fingers → zoom ; twist with 2 fingers → rotation
///  - mouse wheel          → zoom (Editor)
/// </summary>
public class TouchInteraction : MonoBehaviour
{
    [Header("Références")]
    public Transform modelRoot;
    public ExerciseManager exercise;
    public UIManager ui;

    [Header("Réglages")]
    public float rotationSpeed = 0.3f;          // degrees per pixel
    public float minZoom = 0.4f, maxZoom = 3f;
    public float buttonRotationStep = 30f;
    public float buttonZoomFactor = 1.25f;
    public float tapMaxMovement = 20f;          // pixels
    public Color highlightColor = new Color(1f, 0.85f, 0.2f);

    /// <summary>Raised when the user releases a part they were moving.</summary>
    public static event Action<GearboxPart> PartDropped;

    public GearboxPart SelectedPart { get; private set; }

    Camera cam;
    Vector3 baseScale;
    Quaternion baseRotation;
    float zoom = 1f;

    // single-finger state
    bool pointerDown, pointerOverUI, movedBeyondTap;
    Vector2 pressPosition, lastPosition;
    GearboxPart pressedPart, draggedPart;
    Plane dragPlane;
    Vector3 dragOffset;

    // two-finger state
    bool twoFingers;
    float lastPinchDistance, lastPinchAngle;

    readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    void OnEnable() => EnhancedTouchSupport.Enable();
    void OnDisable() => EnhancedTouchSupport.Disable();

    void Start()
    {
        baseScale = modelRoot.localScale;
        baseRotation = modelRoot.localRotation;
    }

    void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || !TrackingState.IsTracked) { CancelPointer(); return; }

        var touches = ETouch.activeTouches;

        // --- Two fingers: zoom + rotation ---
        if (touches.Count >= 2)
        {
            CancelPointer();
            HandleTwoFingers(touches[0].screenPosition, touches[1].screenPosition);
            return;
        }
        twoFingers = false;

        // --- One finger, or the mouse ---
        bool down = false;
        Vector2 pos = lastPosition;
        if (touches.Count == 1)
        {
            var phase = touches[0].phase;
            down = phase != UnityEngine.InputSystem.TouchPhase.Ended && phase != UnityEngine.InputSystem.TouchPhase.Canceled;
            pos = touches[0].screenPosition;
        }
        else if (Mouse.current != null)
        {
            down = Mouse.current.leftButton.isPressed;
            pos = Mouse.current.position.ReadValue();
            float scroll = Mouse.current.scroll.ReadValue().y;
            if (scroll != 0f && !IsOverUI(pos)) ApplyZoom(scroll > 0 ? 1.1f : 1f / 1.1f);
        }

        if (down && !pointerDown) PointerBegin(pos);
        else if (down) PointerMove(pos);
        else if (pointerDown) PointerEnd();
    }

    // ---------- One finger ----------

    void PointerBegin(Vector2 pos)
    {
        pointerDown = true;
        movedBeyondTap = false;
        pressPosition = lastPosition = pos;
        pointerOverUI = IsOverUI(pos);
        pressedPart = pointerOverUI ? null : RaycastPart(pos);
    }

    void PointerMove(Vector2 pos)
    {
        if (pointerOverUI) return;

        if (!movedBeyondTap && (pos - pressPosition).magnitude > tapMaxMovement)
        {
            movedBeyondTap = true;
            if (pressedPart != null && CanDrag(pressedPart)) BeginDrag(pressedPart, pressPosition);
        }

        if (movedBeyondTap)
        {
            if (draggedPart != null) UpdateDrag(pos);
            else RotateModel(-(pos.x - lastPosition.x) * rotationSpeed);
        }
        lastPosition = pos;
    }

    void PointerEnd()
    {
        if (!pointerOverUI)
        {
            if (draggedPart != null) EndDrag();
            else if (!movedBeyondTap) Select(pressedPart); // simple tap
        }
        pointerDown = false;
        pressedPart = null;
    }

    void CancelPointer()
    {
        if (draggedPart != null) EndDrag();
        pointerDown = false;
        pressedPart = null;
    }

    // ---------- Moving a part ----------

    bool CanDrag(GearboxPart part)
    {
        // In exercise mode, a part that is already mounted cannot be moved.
        if (exercise && exercise.IsRunning) return !part.IsAssembled;
        return true;
    }

    void BeginDrag(GearboxPart part, Vector2 screenPos)
    {
        draggedPart = part;
        part.BeginManualMove();
        Select(part);
        // Horizontal plane (parallel to the target) passing through the part.
        dragPlane = new Plane(modelRoot.up, part.transform.position);
        Ray ray = cam.ScreenPointToRay(screenPos);
        dragOffset = dragPlane.Raycast(ray, out float d) ? part.transform.position - ray.GetPoint(d) : Vector3.zero;
    }

    void UpdateDrag(Vector2 pos)
    {
        Ray ray = cam.ScreenPointToRay(pos);
        if (dragPlane.Raycast(ray, out float d))
            draggedPart.transform.position = ray.GetPoint(d) + dragOffset;
    }

    void EndDrag()
    {
        var part = draggedPart;
        draggedPart = null;
        PartDropped?.Invoke(part);
    }

    // ---------- Selection ----------

    void Select(GearboxPart part)
    {
        if (SelectedPart != null) SelectedPart.ClearTint();
        SelectedPart = part;
        if (part != null)
        {
            part.SetTint(highlightColor);
            if (ui) ui.ShowInfo(part);
        }
        else if (ui) ui.HideInfo();
    }

    public void ClearSelection() => Select(null);

    GearboxPart RaycastPart(Vector2 pos)
    {
        if (Physics.Raycast(cam.ScreenPointToRay(pos), out RaycastHit hit, 100f))
            return hit.collider.GetComponentInParent<GearboxPart>();
        return null;
    }

    bool IsOverUI(Vector2 pos)
    {
        if (EventSystem.current == null) return false;
        var data = new PointerEventData(EventSystem.current) { position = pos };
        uiHits.Clear();
        EventSystem.current.RaycastAll(data, uiHits);
        return uiHits.Count > 0;
    }

    // ---------- Two fingers ----------

    void HandleTwoFingers(Vector2 a, Vector2 b)
    {
        float distance = Vector2.Distance(a, b);
        float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
        if (twoFingers && lastPinchDistance > 0f)
        {
            ApplyZoom(distance / lastPinchDistance);
            RotateModel(-Mathf.DeltaAngle(lastPinchAngle, angle));
        }
        twoFingers = true;
        lastPinchDistance = distance;
        lastPinchAngle = angle;
    }

    // ---------- Geometric transformations ----------

    void RotateModel(float degrees) => modelRoot.Rotate(Vector3.up, degrees, Space.Self);

    void ApplyZoom(float factor)
    {
        zoom = Mathf.Clamp(zoom * factor, minZoom, maxZoom);
        modelRoot.localScale = baseScale * zoom;
    }

    // ---------- UI buttons ----------

    public void RotateLeft() => RotateModel(buttonRotationStep);
    public void RotateRight() => RotateModel(-buttonRotationStep);
    public void ZoomIn() => ApplyZoom(buttonZoomFactor);
    public void ZoomOut() => ApplyZoom(1f / buttonZoomFactor);

    public void ResetView()
    {
        zoom = 1f;
        modelRoot.localScale = baseScale;
        modelRoot.localRotation = baseRotation;
    }
}
