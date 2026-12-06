using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Navigation between scenes + Android "Back" button.
/// </summary>
public class SceneLoader : MonoBehaviour
{
    public const string MenuScene = "MenuPrincipal";
    public const string ARScene = "SceneAR";
    public const string AboutScene = "APropos";

    /// <summary>true = the AR scene opens straight into Exercise mode.</summary>
    public static bool StartInExercise;

    void Update()
    {
        // On Android, the system "Back" button is seen as the Escape key.
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            if (SceneManager.GetActiveScene().name == MenuScene) Quit();
            else LoadMenu();
        }
    }

    public void LoadMenu() => SceneManager.LoadScene(MenuScene);

    public void LoadAR()
    {
        StartInExercise = false;
        SceneManager.LoadScene(ARScene);
    }

    public void LoadExercise()
    {
        StartInExercise = true;
        SceneManager.LoadScene(ARScene);
    }

    public void LoadAbout() => SceneManager.LoadScene(AboutScene);

    public void Quit()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
