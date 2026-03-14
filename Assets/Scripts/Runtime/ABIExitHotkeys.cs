using UnityEngine;
using UnityEngine.SceneManagement;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

#if UNITY_EDITOR
using UnityEditor;
#endif

public class ABIExitHotkeys : MonoBehaviour
{
    private void Awake()
    {
        Application.runInBackground = true;
    }

    private void Update()
    {
        if (IsEscapeTriggered())
        {
            QuitApplication();
        }

        if (IsF10Triggered())
        {
            LogSceneInfo();
        }
    }

    private static bool IsEscapeTriggered()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            return true;
        }
#endif

#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard?.escapeKey?.wasPressedThisFrame == true)
        {
            return true;
        }
#endif

        return false;
    }

    private static bool IsF10Triggered()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.F10))
        {
            return true;
        }
#endif

#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard?.f10Key?.wasPressedThisFrame == true)
        {
            return true;
        }
#endif

        return false;
    }

    private static void QuitApplication()
    {
#if UNITY_EDITOR
        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
            return;
        }
#endif
        Application.Quit();
    }

    private void LogSceneInfo()
    {
        Scene scene = SceneManager.GetActiveScene();
        Debug.Log($"ABIExitHotkeys: scene=\"{scene.name}\", loaded={scene.isLoaded}, active={gameObject.activeInHierarchy}");
    }

#if UNITY_EDITOR
    [MenuItem("ABI/Event/Add Exit Hotkeys To Scene")]
    private static void AddExitHotkeysToScene()
    {
        GameObject runtimeRoot = GameObject.Find("ABI_Runtime");
        if (runtimeRoot == null)
        {
            runtimeRoot = new GameObject("ABI_Runtime");
            Undo.RegisterCreatedObjectUndo(runtimeRoot, "Create ABI_Runtime");
        }

        if (runtimeRoot.GetComponent<ABIExitHotkeys>() == null)
        {
            Undo.AddComponent<ABIExitHotkeys>(runtimeRoot);
        }

        Selection.activeGameObject = runtimeRoot;
    }
#endif
}
