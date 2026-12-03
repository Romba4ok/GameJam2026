using UnityEngine;

public class Spinner : MonoBehaviour
{
    public Vector3 speed = new Vector3(0, 0, 30);

    void Update()
    {
        var scale = TimeController.Stopped ? 0f : TimeController.Slowed ? GameplayConfig.Current.slowFactor : 1f;
        transform.Rotate(speed * (Time.deltaTime * scale), Space.Self);
    }
}
