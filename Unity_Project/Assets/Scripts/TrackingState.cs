using System;

/// <summary>
/// Shared state: "is the Image Target currently seen by the camera?".
/// TargetManager (Vuforia) writes it, and the other scripts read it.
/// Without Vuforia (testing in the Editor), it stays true.
/// </summary>
public static class TrackingState
{
    public static bool IsTracked { get; private set; } = true;

    /// <summary>Raised whenever the target is found (true) or lost (false).</summary>
    public static event Action<bool> Changed;

    public static void Set(bool tracked)
    {
        if (tracked == IsTracked) return;
        IsTracked = tracked;
        Changed?.Invoke(tracked);
    }
}
