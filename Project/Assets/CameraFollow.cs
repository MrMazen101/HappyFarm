using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Transform target;

    
    public Vector3 offset = new Vector3(0f, 3f, -2f);

    void LateUpdate()
    {
        if (target != null)
        {
           
            transform.position = target.position + target.TransformDirection(offset);

           
            transform.LookAt(target.position + Vector3.up * 1.5f);
        }
    }
}