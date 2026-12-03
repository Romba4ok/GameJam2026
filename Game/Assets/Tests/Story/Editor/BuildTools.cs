using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Тестовая сборка (Development: меню F10 доступно). Релиз собирать без этого флага.
public static class BuildTools
{
    [MenuItem("Thirteenth Hour/Собрать тестовую версию для Windows")]
    public static void BuildWindows()
    {
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        var report = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes.Select(s => s.path).ToArray(),
            "../build/Windows/TheThirteenthHour.exe", BuildTarget.StandaloneWindows64, BuildOptions.Development);
        var ok = report.summary.result == BuildResult.Succeeded;
        Debug.Log("BUILD " + report.summary.result + ", ошибок: " + report.summary.totalErrors);
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }
}
