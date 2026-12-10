using UnityEngine;

public class GateController : MonoBehaviour
{
    private bool isOpen = false;

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.G))
        {
            isOpen = !isOpen;
            if (isOpen)
            {
                transform.localEulerAngles = new Vector3(0, 90, 0); 
            }
            else
            {
                transform.localEulerAngles = new Vector3(0, 0, 0); 
            }
        }
    }
}