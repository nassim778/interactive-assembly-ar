// This script needs Vuforia. The VUFORIA_INSTALLED symbol is added automatically
// (Assets/Editor/VuforiaDetector) as soon as the Vuforia Engine package is imported.
#if VUFORIA_INSTALLED
using UnityEngine;
using Vuforia;

/// <summary>
/// Handles Image Target recognition.
///  - At startup, creates the Vuforia Image Target from the "BoiteDeVitesses" database
///    (unless an ObserverBehaviour is already on this object) and attaches the gearbox to it.
///  - target detected → the gearbox appears (with the "Apparition" animation)
///  - target lost     → the gearbox is hidden and the "Visez la cible" message shows.
/// </summary>
public class TargetManager : MonoBehaviour
{
    [Tooltip("Contenu virtuel affiché quand la cible est reconnue (AppearRoot).")]
    public GameObject virtualContent;

    [Header("Base de données Vuforia (StreamingAssets)")]
    public string databasePath = "Vuforia/BoiteDeVitesses.xml";
    public string targetName = "cible_boitedevitesses";

    ObserverBehaviour observer;
    bool visible = true;

    void Start()
    {
        SetVisible(false);
        observer = GetComponent<ObserverBehaviour>();
        if (observer != null) Subscribe();
        else VuforiaApplication.Instance.OnVuforiaStarted += CreateTarget;
    }

    /// <summary>Creates the Image Target from the database and puts this object (and the gearbox) under it.</summary>
    void CreateTarget()
    {
        VuforiaApplication.Instance.OnVuforiaStarted -= CreateTarget;
        if (observer != null) return;
        observer = VuforiaBehaviour.Instance.ObserverFactory.CreateImageTarget(databasePath, targetName);
        if (observer == null)
        {
            Debug.LogError($"[TargetManager] Impossible de créer la cible '{targetName}' depuis {databasePath}");
            return;
        }
        transform.SetParent(observer.transform, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
        Subscribe();
    }

    void Subscribe()
    {
        observer.OnTargetStatusChanged += OnStatusChanged;
        OnStatusChanged(observer, observer.TargetStatus);
    }

    void OnStatusChanged(ObserverBehaviour behaviour, TargetStatus status)
    {
        bool detected = status.Status == Status.TRACKED ||
                        status.Status == Status.EXTENDED_TRACKED;
        SetVisible(detected);
    }

    void SetVisible(bool detected)
    {
        if (detected == visible) return;
        visible = detected;
        // Re-enabling the object restarts its Animator → "Apparition" animation.
        if (virtualContent) virtualContent.SetActive(detected);
        TrackingState.Set(detected);
    }

    void OnDestroy()
    {
        if (VuforiaApplication.Instance != null) VuforiaApplication.Instance.OnVuforiaStarted -= CreateTarget;
        if (observer != null) observer.OnTargetStatusChanged -= OnStatusChanged;
        TrackingState.Set(true); // reset for the other scenes
    }
}
#endif
