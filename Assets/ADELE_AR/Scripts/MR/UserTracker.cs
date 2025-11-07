using UnityEngine;

public class MeasureUserHeight : MonoBehaviour
{
    public Camera xrCamera;

    void Update()
    {
        if (xrCamera != null)
        {
            float height = xrCamera.transform.position.y;
            Debug.Log($"Hauteur de l’utilisateur : {height:F2} m");
        }
    }
}
