using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Interface of the AR scene: switching between the 3 modes (Exploration, Guidé, Exercice),
/// info panel, temporary messages, target status, result screen.
/// </summary>
public class UIManager : MonoBehaviour
{
    [Header("Références")]
    public AssemblyController assembly;
    public ExerciseManager exercise;
    public TouchInteraction touch;

    [Header("Panneaux")]
    public GameObject explorePanel;
    public GameObject guidedPanel;
    public GameObject exercisePanel;
    public GameObject infoPanel;
    public GameObject resultPanel;

    [Header("Textes")]
    public Text modeText;
    public Text statusText;
    public Text feedbackText;
    public Text infoTitle;
    public Text infoBody;
    public Text stepText;
    public Text gearText;
    public Text exerciseText;
    public Text resultText;

    Coroutine feedbackRoutine;

    void OnEnable() => TrackingState.Changed += OnTrackingChanged;
    void OnDisable() => TrackingState.Changed -= OnTrackingChanged;

    void Start()
    {
        feedbackText.gameObject.SetActive(false);
        OnTrackingChanged(TrackingState.IsTracked);
        if (SceneLoader.StartInExercise) ModeExercise();
        else ModeExplore();
    }

    // ---------- Modes ----------

    public void ModeExplore()
    {
        exercise.StopExercise();
        assembly.ResetModel();
        ShowOnly(explorePanel);
        modeText.text = "Exploration";
    }

    public void ModeGuided()
    {
        exercise.StopExercise();
        assembly.ResetModel();
        assembly.StartGuided();
        ShowOnly(guidedPanel);
        modeText.text = "Montage guidé";
    }

    public void ModeExercise()
    {
        assembly.ResetModel();
        exercise.StartExercise();
        ShowOnly(exercisePanel);
        modeText.text = "Exercice";
    }

    void ShowOnly(GameObject panel)
    {
        explorePanel.SetActive(panel == explorePanel);
        guidedPanel.SetActive(panel == guidedPanel);
        exercisePanel.SetActive(panel == exercisePanel);
        resultPanel.SetActive(false);
        touch.ClearSelection();
    }

    // ---------- Information ----------

    public void ShowInfo(GearboxPart part)
    {
        infoPanel.SetActive(true);
        infoTitle.text = $"{part.assemblyOrder + 1}. {part.partName}";
        infoBody.text = part.description;
    }

    public void HideInfo() => infoPanel.SetActive(false);

    public void ShowStep(int step, int total, GearboxPart next)
    {
        stepText.text = next == null
            ? $"Montage terminé ({total}/{total}) !\nPassez en mode Exploration pour tester les vitesses."
            : $"Étape {step + 1}/{total} : {next.partName}\n{next.instruction}";
    }

    public void ShowGearInfo(string text) => gearText.text = text;

    public void ShowExerciseHud(string text) => exerciseText.text = text;

    public void ShowResult(string text)
    {
        resultPanel.SetActive(true);
        resultText.text = text;
    }

    /// <summary>Short message shown for a few seconds.</summary>
    public void Feedback(string message, float duration = 2.5f)
    {
        if (feedbackRoutine != null) StopCoroutine(feedbackRoutine);
        feedbackRoutine = StartCoroutine(FeedbackRoutine(message, duration));
    }

    IEnumerator FeedbackRoutine(string message, float duration)
    {
        feedbackText.text = message;
        feedbackText.gameObject.SetActive(true);
        yield return new WaitForSeconds(duration);
        feedbackText.gameObject.SetActive(false);
    }

    void OnTrackingChanged(bool tracked)
    {
        statusText.gameObject.SetActive(!tracked);
    }
}
