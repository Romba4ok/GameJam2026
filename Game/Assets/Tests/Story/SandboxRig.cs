using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// ТЕСТОВАЯ сцена: подставляет заглушки персонажа и врагов, пока нет кода разработчика №1.
// После интеграции убрать Sandbox из списка сцен сборки.
public class SandboxRig : MonoBehaviour
{
    void Awake()
    {
        Main.PlayerFactory = StubPlayer.Create;
        Main.EnemyFactory = StubEnemy.Create;
        Application.runInBackground = true;
        var args = Environment.GetCommandLineArgs();
        var selftest = Array.IndexOf(args, "-selftest");
        if (selftest >= 0 && selftest + 1 < args.Length)
        {
            var pilot = new GameObject("Autopilot").AddComponent<Autopilot>();
            pilot.shots = args[selftest + 1];
            DontDestroyOnLoad(pilot.gameObject);
        }
        SceneManager.LoadScene("Main");
    }
}
