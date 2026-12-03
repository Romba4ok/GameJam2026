using System.Linq;
using UnityEngine;

// Объект виден, когда стоит showWhen и не стоит ни один из hideWhen (через запятую).
public class FlagSwitch : MonoBehaviour
{
    public string showWhen = "";
    public string hideWhen = "";

    public void Apply(GameState state) => gameObject.SetActive(
        (showWhen == "" || state.Has(showWhen)) && !hideWhen.Split(',').Any(state.Has));
}
