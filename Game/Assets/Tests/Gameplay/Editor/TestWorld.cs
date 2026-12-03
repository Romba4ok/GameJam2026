using System;
using UnityEditor.SceneManagement;
using UnityEngine;

// Пустая площадка с персонажем. Время двигаем вручную, поэтому проверки повторяемы.
public static class TestWorld
{
    public const float Dt = 0.02f;

    public static PlayerController Create(params string[] abilities)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        TimeController.Clear();
        Box(new Vector3(0, -0.5f, 0), new Vector3(80, 1, 80));
        var player = PlayerController.Create();
        player.SpawnAt(new Vector3(0, 0.05f, 0), Quaternion.identity, true);
        player.SetControlsEnabled(true);
        foreach (var a in abilities) player.UnlockAbility(a);
        return player;
    }

    public static GameObject Box(Vector3 at, Vector3 size)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.transform.position = at;
        box.transform.localScale = size;
        Physics.SyncTransforms();
        return box;
    }

    public static T Enemy<T>(string type, Vector3 at, string id = null) where T : Enemy
    {
        var enemy = (T)EnemyFactory.Create(type, id ?? type + "_test", at);
        Physics.SyncTransforms();
        return enemy;
    }

    // Прокручивает персонажа (вместе с часами мира) и переданные объекты.
    public static void Run(PlayerController player, float seconds, Action<float> each = null)
    {
        for (var t = 0f; t < seconds; t += Dt)
        {
            player.Tick(Dt);
            each?.Invoke(Dt);
            Physics.SyncTransforms();
        }
    }

    public static void Walk(PlayerController player, Vector3 direction, float seconds) =>
        Run(player, seconds, dt => player.Move(direction, false, dt));

    public static void Shoot(PlayerController player, Vector3 at)
    {
        Run(player, GameplayConfig.Current.fireInterval + 0.05f);
        player.Fire(at);
    }
}
