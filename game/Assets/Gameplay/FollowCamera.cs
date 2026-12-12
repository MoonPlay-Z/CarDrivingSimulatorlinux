using UnityEngine;

namespace ECDS
{
    /// <summary>Cámara de persecución suave para el coche del jugador.</summary>
    public class FollowCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0f, 2.1f, -5.6f);
        public float lookAhead = 6f;
        public float height = 1.1f;
        public float positionSmooth = 0.12f;
        public float rotationSmooth = 8f;
        public float fovBase = 62f;
        public float fovSpeed = 12f;

        Camera cam;
        Vector3 velocity;

        void Awake()
        {
            cam = GetComponent<Camera>();
            if (cam == null) cam = gameObject.AddComponent<Camera>();
        }

        public void SnapBehind()
        {
            if (target == null) return;
            transform.position = target.TransformPoint(offset);
            transform.rotation = Quaternion.LookRotation(target.position + Vector3.up * height - transform.position);
        }

        void LateUpdate()
        {
            if (target == null) return;

            var car = target.GetComponent<ArcadeCarController>();
            float speed01 = car != null ? Mathf.Clamp01(car.SpeedKmh / 160f) : 0f;

            Vector3 desired = target.TransformPoint(offset + Vector3.up * speed01 * 0.35f);
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, positionSmooth + speed01 * 0.04f);

            Vector3 lookAt = target.position + target.forward * (lookAhead * (0.4f + speed01)) + Vector3.up * height;
            Quaternion desiredRot = Quaternion.LookRotation(lookAt - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, Time.deltaTime * rotationSmooth);

            if (cam != null)
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fovBase + fovSpeed * speed01, Time.deltaTime * 3f);
        }
    }
}
