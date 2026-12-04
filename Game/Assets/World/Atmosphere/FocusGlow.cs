using UnityEngine;

// Золотой контур вещи, на которую сейчас можно нажать «E».
public class FocusGlow : MonoBehaviour
{
    public Interactable target;
    public LineRenderer[] lines = new LineRenderer[0];

    float shown;

    void Update()
    {
        var main = Main.I;
        shown = Mathf.MoveTowards(shown, main != null && main.Playing && main.Focus == target ? 1f : 0f, Time.deltaTime * 5f);
        var pulse = 1f + Mathf.Sin(Time.time * 3.5f) * 0.18f;
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i].enabled = shown > 0.01f;
            lines[i].widthMultiplier = (i == 0 ? 0.016f : 0.075f * pulse) * shown;
        }
    }
}
