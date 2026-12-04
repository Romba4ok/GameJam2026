using UnityEngine;

// Ящичек с патронами: подбирается на ходу и один раз за цикл. Полный запас ящик не тратит.
public class AmmoBox : MonoBehaviour
{
    public const float Near = 1.2f;
    public string rewardId = "";

    Light beacon;
    Transform token;

    // Столб света и парящий патрон над ящиком: видно издалека и в темноте. Создаются в игре, поэтому двигаются.
    void Start()
    {
        var gold = Fx.Hex("FFC24A");
        token = Fx.Pivot(transform, "Token", Vector3.up * 0.75f);
        Fx.Part(token, PrimitiveType.Capsule, Vector3.zero, new Vector3(0.09f, 0.13f, 0.09f), Fx.Mat(gold, true));
        Fx.Part(token, PrimitiveType.Cube, new Vector3(0, -0.17f, 0), new Vector3(0.12f, 0.05f, 0.12f), Fx.Mat(gold, true));
        Fx.Part(transform, PrimitiveType.Cylinder, new Vector3(0, 1.5f, 0), new Vector3(0.025f, 1.3f, 0.025f), Fx.Mat(new Color(gold.r, gold.g, gold.b, 0.3f), true));
        beacon = token.gameObject.AddComponent<Light>();
        beacon.color = gold;
        beacon.range = 3.5f;
        token.gameObject.AddComponent<Halo>();
    }

    void Update()
    {
        var main = Main.I;
        if (main == null || !main.Playing || main.Busy) return;
        if (main.State.Claimed.Contains(rewardId))
        {
            gameObject.SetActive(false);
            return;
        }
        if (token)
        {
            token.localPosition = Vector3.up * (0.75f + 0.08f * Mathf.Sin(Time.time * 3f));
            token.Rotate(0, 90f * Time.deltaTime, 0, Space.World);
            beacon.intensity = 1.6f + 0.9f * Mathf.Sin(Time.time * 4f);
        }
        var hero = PlayerController.Current;
        if (!hero || hero.IsDead || !hero.Armed) return;
        var away = hero.transform.position - transform.position;
        if (new Vector2(away.x, away.z).magnitude > Near || Mathf.Abs(away.y) > 1.5f) return;
        var added = hero.Gun.Take(GameplayConfig.Current.boxRounds);
        if (added == 0) return;
        main.State.Claim(rewardId);
        Sounds.Play(Sfx.Pickup);
        main.UI.Notify("Патроны: +" + added);
        gameObject.SetActive(false);
    }
}
