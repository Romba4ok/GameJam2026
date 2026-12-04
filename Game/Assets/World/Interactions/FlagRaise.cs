using UnityEngine;

// По флагу вещь плавно уезжает вверх и остаётся там: пройденная шестерня больше не крутится на дороге.
public class FlagRaise : MonoBehaviour
{
    public string flag = "";
    public float height = 3f;
    Vector3 home;
    float share = -1f;

    void Awake() => home = transform.localPosition;

    void Update()
    {
        var main = Main.I;
        if (main == null || !main.Playing || main.Busy) return;
        var up = main.State.Has(flag);
        if (share < 0) share = up ? 1f : 0f;
        else if (up && share == 0f) Sounds.Play(Sfx.Metal);
        share = Mathf.MoveTowards(share, up ? 1f : 0f, Time.deltaTime / 1.6f);
        transform.localPosition = home + Vector3.up * Mathf.SmoothStep(0, height, share);
    }
}
