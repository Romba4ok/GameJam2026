using UnityEngine;

// Единственное место, где враги создаются по типу из EnemySpawn.
public static class EnemyFactory
{
    public static readonly string[] Types = { "faceless", "clockwork", "forgotten", "time_eater", "doppelganger" };

    public static Enemy Create(string type, string id, Vector3 position)
    {
        var go = new GameObject("Enemy " + id);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0, 180, 0);
        Enemy enemy;
        switch (type)
        {
            case "clockwork": enemy = go.AddComponent<Clockwork>(); break;
            case "forgotten": enemy = go.AddComponent<Forgotten>(); break;
            case "time_eater": enemy = go.AddComponent<TimeEater>(); break;
            case "doppelganger": enemy = go.AddComponent<Doppelganger>(); break;
            default: enemy = go.AddComponent<Faceless>(); break;
        }
        enemy.Init(id);
        return enemy;
    }
}
