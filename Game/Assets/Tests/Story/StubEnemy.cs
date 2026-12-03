using System.Linq;
using UnityEngine;

// ЗАГЛУШКА врага. Настоящих делает разработчик №1.
public class StubEnemy : MonoBehaviour
{
    public string type, id;
    float health, cooldown;
    bool dead;

    public static GameObject Create(string type, string id, Vector3 position)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = "Enemy (заглушка) " + id;
        var boss = type == "doppelganger";
        go.transform.localScale = boss ? new Vector3(1f, 1.2f, 1f) : new Vector3(0.7f, 1f, 0.7f);
        go.transform.position = position + Vector3.up * go.transform.localScale.y;
        StubPlayer.Paint(go, boss ? new Color(0.46f, 0.18f, 0.21f) :
            type == "clockwork" ? new Color(0.72f, 0.6f, 0.34f) : new Color(0.55f, 0.57f, 0.6f));
        var enemy = go.AddComponent<StubEnemy>();
        enemy.type = type;
        enemy.id = id;
        enemy.health = boss ? 300f : 75f;
        return go;
    }

    void Update()
    {
        var main = Main.I;
        if (!main.Playing || main.Busy || main.TimeStopped || main.UI.Blocking || main.State.Dead) return;
        var player = main.PlayerObject.transform;
        var to = player.position - transform.position;
        to.y = 0;
        cooldown -= Time.deltaTime;
        if (to.magnitude > 10f || Blocked(to.normalized, to.magnitude)) return;
        if (to.magnitude > 1.5f) transform.position += to.normalized * (type == "doppelganger" ? 2.2f : 1.7f) * Time.deltaTime;
        else if (cooldown <= 0)
        {
            cooldown = 1.4f;
            player.GetComponent<StubPlayer>().Damage(type == "doppelganger" ? 15f : 9f);
        }
    }

    bool Blocked(Vector3 direction, float distance) =>
        Physics.RaycastAll(transform.position, direction, distance, ~0, QueryTriggerInteraction.Ignore)
            .Any(h => h.transform != transform && !h.transform.CompareTag("Player"));

    public bool TakeDamage(float amount)
    {
        if (dead) return false;
        var stopped = Main.I.TimeStopped;
        if (type == "clockwork" && !stopped)
        {
            Main.I.UI.Notify("Броня. Уязвимость видна, только пока время стоит.");
            return false;
        }
        if (type == "doppelganger" && !stopped) amount *= 0.4f;
        health -= amount;
        if (health > 0) return true;
        dead = true;
        if (type == "doppelganger") GameEvents.RaiseBossDefeated("doppelganger");
        else
        {
            GameEvents.RaiseMemoryCollected("fragment", 2, "memory:" + id);
            GameEvents.RaiseEnemyDefeated(id);
        }
        Destroy(gameObject);
        return true;
    }
}
