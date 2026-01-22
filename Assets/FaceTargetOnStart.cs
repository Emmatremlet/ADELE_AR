using UnityEngine;

public class FaceTargetOnStart : MonoBehaviour
{
    public Transform target; 

    void Start()
    {
        Vector3 direction = target.position - transform.position;
        direction.y = 0f; 
        transform.rotation = Quaternion.LookRotation(direction);
    }
}
