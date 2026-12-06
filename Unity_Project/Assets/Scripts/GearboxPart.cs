using System.Collections;
using UnityEngine;

/// <summary>
/// One part (or group of identical parts) of the gearbox.
/// Stores the teaching info (name, description, instruction), the assembly order,
/// and the assembled / exploded positions. Moves itself in an animated way.
/// </summary>
public class GearboxPart : MonoBehaviour
{
    [Header("Informations pédagogiques")]
    public string partName;
    [TextArea(2, 6)] public string description;
    [TextArea(2, 4)] public string instruction;

    [Header("Assemblage")]
    [Tooltip("Position dans la séquence de montage (0 = première pièce montée).")]
    public int assemblyOrder;
    [Tooltip("Décalage (repère local du parent) appliqué en vue éclatée.")]
    public Vector3 explodedOffset;

    public Vector3 AssembledPosition { get; private set; }
    public Quaternion AssembledRotation { get; private set; }
    public Vector3 ExplodedPosition => AssembledPosition + explodedOffset;

    public bool IsAssembled { get; private set; } = true;
    public bool IsMoving { get; private set; }
    public bool IsVisible { get; private set; } = true;

    static readonly int ColorId = Shader.PropertyToID("_Color");

    Renderer[] renderers;
    Collider[] colliders;
    MaterialPropertyBlock block;
    Coroutine moveRoutine;
    Vector3 targetPosition;
    Quaternion targetRotation;
    bool targetIsAssembled;

    void Awake()
    {
        // The position in the scene (placed in the Editor) = the assembled position.
        AssembledPosition = transform.localPosition;
        AssembledRotation = transform.localRotation;
        renderers = GetComponentsInChildren<Renderer>(true);
        colliders = GetComponentsInChildren<Collider>(true);
        block = new MaterialPropertyBlock();
    }

    // ---------- Movement ----------

    public void AnimateToAssembled(float duration, float delay = 0f) =>
        StartMove(AssembledPosition, AssembledRotation, true, duration, delay);

    public void AnimateToExploded(float duration, float delay = 0f) =>
        StartMove(ExplodedPosition, AssembledRotation, false, duration, delay);

    public void SnapToAssembled()
    {
        StopMove();
        transform.localPosition = AssembledPosition;
        transform.localRotation = AssembledRotation;
        IsAssembled = true;
    }

    /// <summary>Called when the user starts moving the part with a finger.</summary>
    public void BeginManualMove()
    {
        StopMove();
        IsAssembled = false;
    }

    /// <summary>Horizontal distance (ignoring height) between the part and its assembled position.</summary>
    public float DistanceToSlot()
    {
        Vector3 d = transform.localPosition - AssembledPosition;
        d.y = 0f;
        return d.magnitude;
    }

    void StartMove(Vector3 position, Quaternion rotation, bool assembled, float duration, float delay)
    {
        StopMove();
        IsAssembled = false;
        targetPosition = position;
        targetRotation = rotation;
        targetIsAssembled = assembled;

        if (!isActiveAndEnabled) { FinishMove(); return; } // hidden object: move instantly
        moveRoutine = StartCoroutine(MoveRoutine(duration, delay));
    }

    IEnumerator MoveRoutine(float duration, float delay)
    {
        IsMoving = true;
        if (delay > 0f) yield return new WaitForSeconds(delay);

        Vector3 startPos = transform.localPosition;
        Quaternion startRot = transform.localRotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duration);
            float k = Mathf.SmoothStep(0f, 1f, t);           // ease-in / ease-out
            transform.localPosition = Vector3.Lerp(startPos, targetPosition, k);
            transform.localRotation = Quaternion.Slerp(startRot, targetRotation, k);
            yield return null;
        }
        FinishMove();
    }

    void FinishMove()
    {
        transform.localPosition = targetPosition;
        transform.localRotation = targetRotation;
        IsAssembled = targetIsAssembled;
        IsMoving = false;
        moveRoutine = null;
    }

    void StopMove()
    {
        if (moveRoutine != null) StopCoroutine(moveRoutine);
        moveRoutine = null;
        IsMoving = false;
    }

    // If the object is hidden (target lost) mid-animation, finish the movement right away.
    void OnDisable()
    {
        if (IsMoving) FinishMove();
    }

    // ---------- Appearance ----------

    public void SetTint(Color color)
    {
        foreach (var r in renderers)
        {
            r.GetPropertyBlock(block);
            block.SetColor(ColorId, color);
            r.SetPropertyBlock(block);
        }
    }

    public void ClearTint()
    {
        foreach (var r in renderers) r.SetPropertyBlock(null);
    }

    public void FlashError()
    {
        if (isActiveAndEnabled) StartCoroutine(FlashRoutine());
    }

    IEnumerator FlashRoutine()
    {
        SetTint(new Color(1f, 0.2f, 0.2f));
        yield return new WaitForSeconds(0.5f);
        ClearTint();
    }

    /// <summary>Shows or hides the part (renderers + colliders).</summary>
    public void SetVisible(bool visible)
    {
        IsVisible = visible;
        foreach (var r in renderers) r.enabled = visible;
        foreach (var c in colliders) c.enabled = visible;
    }
}
