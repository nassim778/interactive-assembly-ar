using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controls the gearbox as a whole: exploded view (disassembly),
/// assembly, reset, and step-by-step guided mode.
/// Goes on the root object of the model (GearboxRoot).
/// </summary>
public class AssemblyController : MonoBehaviour
{
    [Header("Animation")]
    public float moveDuration = 0.8f;
    [Tooltip("Délai entre le départ de deux pièces successives.")]
    public float stagger = 0.25f;
    [Tooltip("Distance horizontale (unités locales) en dessous de laquelle une pièce relâchée se remet en place.")]
    public float snapDistance = 0.35f;

    [Header("Références")]
    public GearboxSimulator simulator;
    public ExerciseManager exercise;
    public UIManager ui;
    [Tooltip("Pièces que le bouton « Couvercle » masque (couvercle + vis).")]
    public GearboxPart[] hideableParts;

    /// <summary>Parts sorted in assembly order.</summary>
    public List<GearboxPart> Parts { get; private set; }

    /// <summary>Number of parts already mounted in guided mode.</summary>
    public int CurrentStep { get; private set; }

    public bool IsFullyAssembled
    {
        get
        {
            foreach (var p in Parts) if (!p.IsAssembled) return false;
            return true;
        }
    }

    bool partsHidden;

    void Awake()
    {
        Parts = new List<GearboxPart>(GetComponentsInChildren<GearboxPart>(true));
        Parts.Sort((a, b) => a.assemblyOrder.CompareTo(b.assemblyOrder));
        CurrentStep = Parts.Count;
    }

    void OnEnable() => TouchInteraction.PartDropped += OnPartDropped;
    void OnDisable() => TouchInteraction.PartDropped -= OnPartDropped;

    /// <summary>Disassembly animation: parts come off in reverse mounting order.</summary>
    public void Explode()
    {
        if (simulator) simulator.StopAndNeutral();
        int k = 0;
        for (int i = Parts.Count - 1; i >= 0; i--)
            Parts[i].AnimateToExploded(moveDuration, k++ * stagger);
        CurrentStep = 0;
        if (ui) ui.Feedback("Désassemblage : les pièces sortent dans l'ordre inverse du montage.");
    }

    /// <summary>Assembly animation: parts go back in mounting order.</summary>
    public void Assemble()
    {
        if (simulator) simulator.StopAndNeutral();
        for (int i = 0; i < Parts.Count; i++)
            Parts[i].AnimateToAssembled(moveDuration, i * stagger);
        CurrentStep = Parts.Count;
        if (ui) ui.Feedback("Assemblage : les pièces se montent dans l'ordre.");
    }

    /// <summary>Puts every part back instantly and shows the cover again.</summary>
    public void ResetModel()
    {
        if (simulator) simulator.StopAndNeutral();
        foreach (var p in Parts) { p.SnapToAssembled(); p.ClearTint(); }
        SetHiddenParts(false);
        CurrentStep = Parts.Count;
    }

    // ---------- Guided mode ----------

    public void StartGuided()
    {
        Explode();
        CurrentStep = 0;
        NotifyStep();
    }

    public void NextStep()
    {
        if (CurrentStep >= Parts.Count) return;
        Parts[CurrentStep].AnimateToAssembled(moveDuration);
        CurrentStep++;
        NotifyStep();
    }

    public void PreviousStep()
    {
        if (CurrentStep <= 0) return;
        if (simulator) simulator.StopAndNeutral();
        CurrentStep--;
        Parts[CurrentStep].AnimateToExploded(moveDuration);
        NotifyStep();
    }

    void NotifyStep()
    {
        if (ui) ui.ShowStep(CurrentStep, Parts.Count, CurrentStep < Parts.Count ? Parts[CurrentStep] : null);
    }

    // ---------- Show / hide ----------

    public void ToggleHiddenParts()
    {
        SetHiddenParts(!partsHidden);
        if (ui) ui.Feedback(partsHidden ? "Couvercle masqué : observez l'intérieur de la boîte." : "Couvercle affiché.");
    }

    void SetHiddenParts(bool hidden)
    {
        partsHidden = hidden;
        if (hideableParts == null) return;
        foreach (var p in hideableParts) if (p) p.SetVisible(!hidden);
    }

    // ---------- Free movement (explore mode) ----------

    void OnPartDropped(GearboxPart part)
    {
        if (exercise && exercise.IsRunning) return; // in exercise mode, ExerciseManager handles the drop
        if (part.DistanceToSlot() < snapDistance)
        {
            part.AnimateToAssembled(0.4f);
            if (ui) ui.Feedback($"{part.partName} : remis en place.");
        }
    }
}
