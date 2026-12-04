using UnityEngine;

// Решётка в проходе: по сюжетному флагу с грохотом уезжает вверх. Открытая раньше — уже поднята.
public class GateLift : MonoBehaviour
{
    public const float Length = 1.6f, Height = 3.4f;
    public string openWhen = "";
    public Transform bars;
    public Collider blocker;

    float share = -1f;

    void Update()
    {
        var main = Main.I;
        if (main == null || !main.Playing || main.Busy) return;
        var open = main.State.Has(openWhen);
        if (share < 0) share = open ? 1f : 0f;
        else if (open && share < 1f)
        {
            if (share == 0f)
            {
                Sounds.Play(Sfx.Metal);
                main.UI.Notify("Решётка поднимается: путь открыт.");
            }
            share = Mathf.MoveTowards(share, 1f, Time.deltaTime / Length);
            if (share >= 1f) Fx.Thud(transform.position + Vector3.up * Height);
        }
        else if (!open) share = 0f;
        bars.localPosition = Vector3.up * Mathf.SmoothStep(0, Height, share);
        blocker.enabled = share < 0.65f;
    }
}
