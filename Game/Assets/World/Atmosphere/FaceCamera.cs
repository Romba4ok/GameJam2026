using UnityEngine;

// Надпись в мире всегда повёрнута к камере: читается с любой стороны, а не зеркально со спины.
public class FaceCamera : MonoBehaviour
{
    void LateUpdate()
    {
        var eye = Camera.main;
        if (!eye) return;
        var away = transform.position - eye.transform.position;
        away.y = 0;
        if (away.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(away);
    }
}
