using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

/// <summary>
/// Adds the VUFORIA_INSTALLED symbol when the Vuforia package is present
/// (and removes it otherwise), so that TargetManager.cs compiles
/// with or without Vuforia. Lives in its own assembly so it keeps compiling
/// even if the rest of the project has errors.
/// </summary>
[InitializeOnLoad]
static class VuforiaDefineSetter
{
    const string Symbol = "VUFORIA_INSTALLED";

    static VuforiaDefineSetter()
    {
        bool present = AppDomain.CurrentDomain.GetAssemblies()
            .Any(a => a.GetType("Vuforia.ObserverBehaviour", false) != null);

        foreach (var target in new[] { NamedBuildTarget.Android, NamedBuildTarget.Standalone, NamedBuildTarget.iOS })
        {
            var symbols = PlayerSettings.GetScriptingDefineSymbols(target)
                .Split(';').Where(s => s.Length > 0).ToList();
            bool has = symbols.Contains(Symbol);
            if (present == has) continue;
            if (present) symbols.Add(Symbol); else symbols.Remove(Symbol);
            PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", symbols));
        }
    }
}
