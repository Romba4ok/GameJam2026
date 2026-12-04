using UnityEngine;

// Сюжетная черта на полу: пересёк — флаг поставлен.
public class FlagLine : MonoBehaviour
{
    public float z;
    public string flag = "";

    void Update()
    {
        var main = Main.I;
        if (main == null || !main.Playing || main.Busy || main.State.Has(flag)) return;
        if (main.PlayerObject.transform.position.z > z) main.State.SetFlag(flag);
    }
}
