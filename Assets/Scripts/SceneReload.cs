using UnityEngine;
using UnityEngine.SceneManagement;

/// Loads a scene by build index, or reloads the current one. A scene that is not in the build settings (the
/// SkillTests scenes, played from the editor) has build index -1; in the editor it is reloaded by its path.
public static class SceneReload
{
    /// Loads buildIndex; -1 means "this scene again" when the current scene is not in the build.
    public static void Load(int buildIndex)
    {
        if (buildIndex >= 0)
        {
            SceneManager.LoadScene(buildIndex);
            return;
        }
#if UNITY_EDITOR
        var path = SceneManager.GetActiveScene().path;
        if (!string.IsNullOrEmpty(path))
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path,
                new LoadSceneParameters(LoadSceneMode.Single));
#endif
    }

    public static void Current() => Load(SceneManager.GetActiveScene().buildIndex);
}
