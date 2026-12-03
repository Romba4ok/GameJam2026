using UnityEngine;

// Место врага. Самого врага даёт Main.EnemyFactory (разработчик №1 или тестовая заглушка).
public class EnemySpawn : MonoBehaviour
{
    public string type = "faceless"; // faceless, clockwork, forgotten, time_eater, doppelganger
    public string id = "faceless_1";
}
