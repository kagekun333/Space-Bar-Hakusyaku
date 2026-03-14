using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ABIBuildTools
{
    private const string MenuPath = "ABI/Build/Windows Test Build";
    private const string OutputDirectory = "Builds/Windows";
    private const string OutputFileName = "ABI_SpaceBar_Test.exe";
    private const string XrOriginName = "XR Origin (VR)";
    private const string LogPrefix = "[ABI/Build]";

    [MenuItem(MenuPath)]
    public static void BuildWindowsTestBuild()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (!TryGetBuildScene(activeScene, out string scenePath))
        {
            return;
        }

        try
        {
            if (!ConfirmBuildForUnsavedScene(activeScene))
            {
                Debug.LogWarning(LogPrefix + " 未保存シーンのためビルドを中断しました。");
                return;
            }

            if (!ConfirmBuildWithoutXrOrigin(activeScene))
            {
                Debug.LogWarning(LogPrefix + " `XR Origin (VR)` 不在のためビルドを中断しました。");
                return;
            }

            string outputPath = Path.Combine(OutputDirectory, OutputFileName);
            string fullOutputPath = Path.GetFullPath(outputPath);

            EnsureOutputDirectoryExists(OutputDirectory);

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };

            Debug.Log(LogPrefix + " Windows Test Build を開始します。出力先: " + fullOutputPath);
            BuildReport report = BuildPipeline.BuildPlayer(options);

            LogBuildResult(report, fullOutputPath);
        }
        catch (Exception exception)
        {
            Debug.LogError(LogPrefix + " ビルド中に例外が発生しました。\n" + exception);
        }
    }

    [MenuItem(MenuPath, true)]
    private static bool ValidateBuildWindowsTestBuild()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        return activeScene.IsValid() && activeScene.isLoaded;
    }

    private static bool TryGetBuildScene(Scene activeScene, out string scenePath)
    {
        scenePath = string.Empty;

        if (!activeScene.IsValid() || !activeScene.isLoaded)
        {
            Debug.LogError(LogPrefix + " アクティブなシーンを取得できません。");
            return false;
        }

        if (string.IsNullOrWhiteSpace(activeScene.path))
        {
            Debug.LogWarning(LogPrefix + " 現在のシーンは未保存です。先に保存してから再実行してください。");
            EditorUtility.DisplayDialog(
                "Windows Test Build",
                "現在のシーンはまだ保存されていません。保存後にビルドを実行してください。",
                "OK");
            return false;
        }

        scenePath = activeScene.path;
        return true;
    }

    private static bool ConfirmBuildForUnsavedScene(Scene activeScene)
    {
        if (!activeScene.isDirty)
        {
            return true;
        }

        Debug.LogWarning(LogPrefix + " 現在のシーンに未保存の変更があります: " + activeScene.path);
        return EditorUtility.DisplayDialog(
            "Windows Test Build",
            "現在のシーンに未保存の変更があります。このままビルドを続行しますか？",
            "続行",
            "中断");
    }

    private static bool ConfirmBuildWithoutXrOrigin(Scene activeScene)
    {
        if (FindSceneObject(activeScene, XrOriginName) != null)
        {
            return true;
        }

        Debug.LogWarning(LogPrefix + " `XR Origin (VR)` が見つかりません。");
        return EditorUtility.DisplayDialog(
            "Windows Test Build",
            "`XR Origin (VR)` が見つかりません。このままビルドを続行しますか？",
            "続行",
            "中断");
    }

    private static void EnsureOutputDirectoryExists(string directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            throw new ArgumentException("出力ディレクトリが無効です。", nameof(directoryPath));
        }

        Directory.CreateDirectory(directoryPath);
    }

    private static void LogBuildResult(BuildReport report, string fullOutputPath)
    {
        if (report == null)
        {
            Debug.LogError(LogPrefix + " BuildReport を取得できませんでした。出力先: " + fullOutputPath);
            return;
        }

        BuildSummary summary = report.summary;
        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log(LogPrefix + " ビルド成功: " + fullOutputPath);
            return;
        }

        Debug.LogError(
            LogPrefix +
            " ビルド失敗: " +
            summary.result +
            " | 出力先: " +
            fullOutputPath +
            " | Errors: " +
            summary.totalErrors +
            " | Warnings: " +
            summary.totalWarnings);
    }

    private static GameObject FindSceneObject(Scene scene, string objectName)
    {
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrWhiteSpace(objectName))
        {
            return null;
        }

        GameObject[] rootObjects = scene.GetRootGameObjects();
        for (int i = 0; i < rootObjects.Length; i++)
        {
            GameObject found = FindInHierarchy(rootObjects[i] != null ? rootObjects[i].transform : null, objectName);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private static GameObject FindInHierarchy(Transform current, string objectName)
    {
        if (current == null)
        {
            return null;
        }

        if (current.name == objectName)
        {
            return current.gameObject;
        }

        for (int i = 0; i < current.childCount; i++)
        {
            GameObject found = FindInHierarchy(current.GetChild(i), objectName);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }
}
