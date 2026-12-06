using UnityEngine;

/// <summary>
/// Exercise mode: the gearbox starts disassembled and the user has to put
/// each part back IN THE RIGHT ORDER by dragging it onto its place.
/// Counts the errors and shows a result with teaching feedback at the end.
/// </summary>
public class ExerciseManager : MonoBehaviour
{
    [Header("Références")]
    public AssemblyController assembly;
    public UIManager ui;

    [Header("Réglages")]
    [Tooltip("Distance maximale entre la pièce lâchée et son emplacement.")]
    public float snapDistance = 0.6f;

    public bool IsRunning { get; private set; }

    int nextIndex;
    int errors;

    void OnEnable() => TouchInteraction.PartDropped += OnPartDropped;
    void OnDisable() => TouchInteraction.PartDropped -= OnPartDropped;

    public void StartExercise()
    {
        assembly.Explode();
        nextIndex = 0;
        errors = 0;
        IsRunning = true;
        RefreshHud();
        ui.Feedback("Remontez la boîte de vitesses : faites glisser chaque pièce vers sa place.", 4f);
    }

    public void StopExercise()
    {
        IsRunning = false;
    }

    void OnPartDropped(GearboxPart part)
    {
        if (!IsRunning || part.IsAssembled) return;

        if (part.DistanceToSlot() > snapDistance)
        {
            ui.Feedback("Rapprochez la pièce de sa place dans la boîte.");
            return;
        }

        GearboxPart expected = assembly.Parts[nextIndex];
        if (part == expected)
        {
            part.AnimateToAssembled(0.35f);
            nextIndex++;
            ui.Feedback($"Correct ! {part.partName} est montée.");
            if (nextIndex >= assembly.Parts.Count) Finish();
        }
        else
        {
            errors++;
            part.FlashError();
            part.AnimateToExploded(0.5f);
            ui.Feedback($"Ordre incorrect : il faut d'abord monter « {expected.partName} ».", 3.5f);
        }
        RefreshHud();
    }

    void Finish()
    {
        IsRunning = false;

        string comment =
            errors == 0 ? "Parfait : vous connaissez l'ordre de montage." :
            errors <= 2 ? "Bien : revoyez les étapes où vous vous êtes trompé." :
                          "À retravailler : utilisez le mode Guidé pour apprendre la séquence.";

        ui.ShowResult($"Exercice terminé !\n\nErreurs : {errors}\n\n{comment}");
    }

    void RefreshHud()
    {
        if (!IsRunning) return;
        ui.ShowExerciseHud($"Étape {nextIndex + 1}/{assembly.Parts.Count}   Erreurs : {errors}");
    }
}
