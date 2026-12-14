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
        Vector3 chaseOffset;
        float chaseLookAhead;
        float chaseHeight;
        float chaseFov;
        int viewMode;

        public string ModeLabel
        {
            get
            {
                switch (viewMode)
                {
                    case 1: return "Capó";
                    case 2: return "Parachoques";
                    case 3: return "Interior";
                    default: return "Persecución";
                }
            }
        }

        void Awake()
        {
            cam = GetComponent<Camera>();
            if (cam == null) cam = gameObject.AddComponent<Camera>();
            chaseOffset = offset;
            chaseLookAhead = lookAhead;
            chaseHeight = height;
            chaseFov = fovBase;
        }

        public void SnapBehind()
        {
            if (target == null) return;
            velocity = Vector3.zero;
            transform.position = target.TransformPoint(offset);
            transform.rotation = Quaternion.LookRotation(target.position + Vector3.up * height - transform.position);
        }

        void CycleMode()
        {
            viewMode = (viewMode + 1) % 4;
            switch (viewMode)
            {
                case 1:
                    offset = new Vector3(0f, 1.35f, 0.55f);
                    lookAhead = 10f;
                    height = 0.85f;
                    fovBase = 70f;
                    break;
                case 2:
                    offset = new Vector3(0f, 0.72f, 1.65f);
                    lookAhead = 14f;
                    height = 0.6f;
                    fovBase = 74f;
                    break;
                case 3:
                    offset = new Vector3(0f, 1.12f, 0.12f);
                    lookAhead = 16f;
                    height = 0.95f;
                    fovBase = 72f;
                    break;
                default:
                    offset = chaseOffset;
                    lookAhead = chaseLookAhead;
                    height = chaseHeight;
                    fovBase = chaseFov;
                    break;
            }

            SnapBehind();
        }

        void LateUpdate()
        {
            if (target == null) return;
            if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.JoystickButton4))
                CycleMode();

            var car = target.GetComponent<ArcadeCarController>();
            float speed01 = car != null ? Mathf.Clamp01(car.SpeedKmh / 160f) : 0f;

            float speedOffset = viewMode == 0 ? speed01 * 0.35f : 0f;
            Vector3 desired = target.TransformPoint(offset + Vector3.up * speedOffset);
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, positionSmooth + speed01 * 0.04f);

            Vector3 lookAt = target.position + target.forward * (lookAhead * (0.4f + speed01)) + Vector3.up * height;
            Quaternion desiredRot = Quaternion.LookRotation(lookAt - transform.position);
            float rotationFactor = 1f - Mathf.Exp(-rotationSmooth * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, rotationFactor);

            if (cam != null)
            {
                float fovFactor = 1f - Mathf.Exp(-3f * Time.deltaTime);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fovBase + fovSpeed * speed01, fovFactor);
            }
        }
    }
}
