using UnityEngine;
using Unity.XR.CoreUtils; // pour XROrigin
using UnityEngine.XR;

public class XRSpawnAlign : MonoBehaviour
{
    public XROrigin xrOrigin;
    public Transform startPoint;

    void Start()
    {
        if (!xrOrigin || !startPoint) return;

        // 1) Rotation (yaw uniquement) : aligner la direction du regard sur le forward du StartPoint
        var head = xrOrigin.Camera.transform;
        Vector3 headFwd = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        Vector3 targetFwd = Vector3.ProjectOnPlane(startPoint.forward, Vector3.up).normalized;
        float yaw = Vector3.SignedAngle(headFwd, targetFwd, Vector3.up);
        xrOrigin.RotateAroundCameraUsingOriginUp(yaw);

        // 2) Translation horizontale : mettre la tête exactement sur startPoint (sans toucher la hauteur réelle)
        var headPos = xrOrigin.Camera.transform.position;
        Vector3 horizontalDelta = startPoint.position - headPos;
        horizontalDelta.y = 0f; // ne corrige pas la hauteur, laisse le système de tracking gérer Y
        xrOrigin.MoveCameraToWorldLocation(headPos + horizontalDelta);
    }
}
