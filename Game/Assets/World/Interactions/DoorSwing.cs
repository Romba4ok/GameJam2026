using UnityEngine;

// Створки двери: перед переходом распахиваются в сторону героя.
public class DoorSwing : MonoBehaviour
{
    public const float Length = 0.9f, Angle = 95f;
    public Transform left, right;

    public void Pose(float share)
    {
        var angle = Mathf.SmoothStep(0, Angle, share);
        left.localRotation = Quaternion.Euler(0, -angle, 0);
        right.localRotation = Quaternion.Euler(0, angle, 0);
    }
}
