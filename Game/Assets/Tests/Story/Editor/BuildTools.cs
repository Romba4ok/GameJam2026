using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Тестовая сборка (Development: меню F10 доступно) и релизная (без отладки).
public static class BuildTools
{
    [MenuItem("Thirteenth Hour/Собрать тестовую версию для Windows")]
    public static void BuildWindows() => Build("../build/Windows/TheThirteenthHour.exe", BuildOptions.Development);

    [MenuItem("Thirteenth Hour/Собрать релиз для Windows")]
    public static void BuildRelease() => Build("../build/Release/TheThirteenthHour.exe", BuildOptions.None);

    static void Build(string path, BuildOptions options)
    {
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        var report = BuildPipeline.BuildPlayer(EditorBuildSettings.scenes.Select(s => s.path).ToArray(), path, BuildTarget.StandaloneWindows64, options);
        var ok = report.summary.result == BuildResult.Succeeded;
        Debug.Log("BUILD " + report.summary.result + ", ошибок: " + report.summary.totalErrors);
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }
}
