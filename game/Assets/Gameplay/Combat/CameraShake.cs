using UnityEngine;

namespace ECDS
{
    /// <summary>Sacudida de cámara basada en trauma (estilo Juice) para impactos y explosiones.</summary>
    public static class CameraShake
    {
        public static void ShakeAt(Vector3 pos, float radius, float strength)
        {
            var cam = FollowCamera.Instance;
            if (cam == null) return;
            float dist = Vector3.Distance(pos, cam.transform.position);
            float atten = Mathf.Clamp01(1f - dist / Mathf.Max(6f, radius * 3f + 12f));
            cam.AddTrauma(Mathf.Clamp01(strength) * atten);
        }

        public static void ImpulseLocal(float amount)
        {
            var cam = FollowCamera.Instance;
            if (cam != null) cam.AddTrauma(amount);
        }

        public static void Add(float amount)
        {
            var cam = FollowCamera.Instance;
            if (cam != null) cam.AddTrauma(amount);
        }
    }
}
