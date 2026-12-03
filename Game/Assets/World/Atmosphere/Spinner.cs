using UnityEngine;

public class Spinner : MonoBehaviour
{
    public Vector3 speed = new Vector3(0, 0, 30);

    void Update() => transform.Rotate(speed * (Time.deltaTime * WorldClock.Rate), Space.Self);
}
