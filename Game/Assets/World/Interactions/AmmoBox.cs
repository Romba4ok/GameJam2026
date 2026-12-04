using UnityEngine;

// Ящичек с патронами: подбирается на ходу и один раз за цикл. Полный запас ящик не тратит.
public class AmmoBox : MonoBehaviour
{
    public const float Near = 1.2f;
    public string rewardId = "";

    void Update()
    {
        var main = Main.I;
        if (main == null || !main.Playing || main.Busy) return;
        if (main.State.Claimed.Contains(rewardId))
        {
            gameObject.SetActive(false);
            return;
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
