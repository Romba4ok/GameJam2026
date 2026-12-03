using UnityEngine;

// Место врага в локации. Самого врага создаёт EnemyFactory.
public class EnemySpawn : MonoBehaviour
{
    public string type = "faceless"; // faceless, clockwork, forgotten, time_eater, doppelganger
    public string id = "faceless_1";
}
