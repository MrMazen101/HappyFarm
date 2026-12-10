using UnityEngine;

namespace HappyFarm
{
    /// <summary>Smooth three-quarter follow camera.</summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0f, 13f, -10f);
        public float smoothTime = 0.18f;
        public float lookHeight = 1f;

        private Vector3 velocity;

        void Start()
        {
            if (target != null) Snap();
        }

        public void Snap()
        {
            transform.position = target.position + offset;
            transform.LookAt(target.position + Vector3.up * lookHeight);
        }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.unscaledDeltaTime;
            Vector3 desired = target.position + offset;
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime, Mathf.Infinity, dt);
            Quaternion look = Quaternion.LookRotation((target.position + Vector3.up * lookHeight) - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-10f * dt));
        }
    }
}
