using UnityEngine;

public class Spinner : MonoBehaviour
{
    public Vector3 speed = new Vector3(0, 0, 30);

    void Update()
    {
        if (Main.I == null || !Main.I.TimeStopped) transform.Rotate(speed * Time.deltaTime, Space.Self);
    }
}
