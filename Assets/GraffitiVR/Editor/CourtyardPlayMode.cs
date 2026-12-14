using UnityEditor;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class CourtyardPlayMode
{
    static bool reloadDeferred;

    static CourtyardPlayMode()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            string path = SceneManager.GetActiveScene().path;
            if (path != "Assets/GraffitiVR/Scenes/Courtyard.unity" &&
                path != "Assets/GraffitiVR/Scenes/CourtyardPreview.unity")
                return;

            // XRI creates its grab monitor and simulator UI bindings only at startup.
            EditorApplication.LockReloadAssemblies();
            reloadDeferred = true;
        }
        else if (state == PlayModeStateChange.ExitingPlayMode && reloadDeferred)
        {
            reloadDeferred = false;
            EditorApplication.UnlockReloadAssemblies();
        }
    }
}
