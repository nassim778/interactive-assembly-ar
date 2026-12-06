using System.Collections;
using UnityEngine;

/// <summary>
/// An element that slides when you change gear (crabot sleeve, fork).
/// localOffsetPerGear[0] = neutral, [1] = 1st, [2] = 2nd, [3] = 3rd.
/// </summary>
[System.Serializable]
public class ShiftElement
{
    public Transform target;
    public Vector3[] localOffsetPerGear = new Vector3[4];
    [HideInInspector] public Vector3 basePosition;
}

/// <summary>
/// Secondary gear mounted FREE on its shaft: it is always meshed with its primary gear,
/// so it always turns at (input speed / ratio), whatever gear is engaged.
/// </summary>
[System.Serializable]
public class FreeGear
{
    public Transform gear;
    public float ratio = 1f;
    [HideInInspector] public Quaternion baseRotation;
}

/// <summary>
/// Simulates how the manual gearbox works:
/// gear lever → forks → crabot sleeves → the output shaft turns at
/// (input speed / ratio of the engaged gear).
/// Only works when the gearbox is fully assembled.
/// </summary>
public class GearboxSimulator : MonoBehaviour
{
    [Header("Références")]
    public AssemblyController assembly;
    public UIManager ui;

    [Header("Arbres (rotation autour de l'axe local)")]
    public Transform inputShaft;
    public Transform outputShaft;
    [Tooltip("Autres éléments qui tournent avec l'arbre secondaire (crabots...).")]
    public Transform[] outputExtras;
    [Tooltip("Pignons fous de l'arbre secondaire (prise constante).")]
    public FreeGear[] freeGears = new FreeGear[0];
    public Vector3 rotationAxis = Vector3.right;

    [Header("Rapports (index 0 = point mort)")]
    public float[] ratios = { 0f, 3f, 1.67f, 1f };
    [Tooltip("Vitesse de l'arbre d'entrée en tours/minute (vitesse visuelle).")]
    public float inputRpm = 40f;

    [Header("Commande des vitesses")]
    public ShiftElement[] shiftElements;
    public Transform leverPivot;
    public Vector3[] leverAnglesPerGear = new Vector3[4];
    public float shiftDuration = 0.35f;

    public int CurrentGear { get; private set; }
    public bool MotorOn { get; private set; }

    Quaternion inputBaseRot, outputBaseRot, leverBaseRot;
    Quaternion[] extrasBaseRot;

    void Start()
    {
        inputBaseRot = inputShaft.localRotation;
        outputBaseRot = outputShaft.localRotation;
        extrasBaseRot = new Quaternion[outputExtras.Length];
        for (int i = 0; i < outputExtras.Length; i++) extrasBaseRot[i] = outputExtras[i].localRotation;
        foreach (var g in freeGears) g.baseRotation = g.gear.localRotation;
        foreach (var e in shiftElements) e.basePosition = e.target.localPosition;
        if (leverPivot) leverBaseRot = leverPivot.localRotation;
        ShowInfo();
    }

    // ---------- UI buttons ----------

    /// <summary>Engages a gear: 0 = neutral, 1..3 = gears.</summary>
    public void SetGear(int gear)
    {
        if (!assembly.IsFullyAssembled)
        {
            ui.Feedback("Assemblez complètement la boîte avant de passer une vitesse.");
            return;
        }
        StopAllCoroutines();
        StartCoroutine(ShiftRoutine(Mathf.Clamp(gear, 0, ratios.Length - 1)));
    }

    public void ToggleMotor()
    {
        if (!MotorOn && !assembly.IsFullyAssembled)
        {
            ui.Feedback("Assemblez complètement la boîte avant de démarrer le moteur.");
            return;
        }
        MotorOn = !MotorOn;
        ShowInfo();
    }

    /// <summary>Stops the motor and goes back to neutral instantly (before a disassembly).</summary>
    public void StopAndNeutral()
    {
        if (extrasBaseRot == null) return; // Start() has not run yet
        StopAllCoroutines();
        MotorOn = false;
        CurrentGear = 0;
        inputShaft.localRotation = inputBaseRot;
        outputShaft.localRotation = outputBaseRot;
        for (int i = 0; i < outputExtras.Length; i++) outputExtras[i].localRotation = extrasBaseRot[i];
        foreach (var g in freeGears) g.gear.localRotation = g.baseRotation;
        foreach (var e in shiftElements) e.target.localPosition = e.basePosition + e.localOffsetPerGear[0];
        if (leverPivot) leverPivot.localRotation = leverBaseRot;
        ShowInfo();
    }

    // ---------- Animation ----------

    IEnumerator ShiftRoutine(int gear)
    {
        var start = new Vector3[shiftElements.Length];
        for (int i = 0; i < shiftElements.Length; i++) start[i] = shiftElements[i].target.localPosition;
        Quaternion leverStart = leverPivot ? leverPivot.localRotation : Quaternion.identity;
        Quaternion leverEnd = leverBaseRot * Quaternion.Euler(leverAnglesPerGear[gear]);

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / shiftDuration;
            float k = Mathf.SmoothStep(0f, 1f, t);
            for (int i = 0; i < shiftElements.Length; i++)
            {
                var e = shiftElements[i];
                e.target.localPosition = Vector3.Lerp(start[i], e.basePosition + e.localOffsetPerGear[gear], k);
            }
            if (leverPivot) leverPivot.localRotation = Quaternion.Slerp(leverStart, leverEnd, k);
            yield return null;
        }
        CurrentGear = gear;
        ShowInfo();
    }

    void Update()
    {
        if (!MotorOn) return;
        if (!assembly.IsFullyAssembled) { StopAndNeutral(); return; }

        // rpm → degrees per second: 1 rev/min = 6 °/s
        float inputDeg = inputRpm * 6f * Time.deltaTime;
        inputShaft.Rotate(rotationAxis, inputDeg, Space.Self);

        // The output shaft turns the opposite way, slowed down by the ratio
        // of the engaged gear (0 in neutral: the shaft is free).
        float outputDeg = CurrentGear > 0 ? -inputDeg / ratios[CurrentGear] : 0f;
        outputShaft.Rotate(rotationAxis, outputDeg, Space.Self);
        foreach (var x in outputExtras) x.Rotate(rotationAxis, outputDeg, Space.Self);

        // Free gears always turn (constant mesh). Since they are children of the shaft,
        // only their speed relative to the shaft is applied.
        foreach (var g in freeGears)
            g.gear.Rotate(rotationAxis, -inputDeg / g.ratio - outputDeg, Space.Self);
    }

    void ShowInfo()
    {
        if (!ui) return;
        string motor = MotorOn ? $"Moteur : {inputRpm:0} tr/min" : "Moteur arrêté";
        if (CurrentGear == 0)
            ui.ShowGearInfo($"Point mort (N) : l'arbre secondaire est libre.  {motor}");
        else
        {
            float r = ratios[CurrentGear];
            string output = MotorOn ? $" → sortie {inputRpm / r:0} tr/min" : "";
            ui.ShowGearInfo($"Rapport {CurrentGear} : {r:0.00}:1   {motor}{output}");
        }
    }
}
