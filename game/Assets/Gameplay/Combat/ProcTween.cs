using UnityEngine;

namespace ECDS
{
    /// <summary>Curvas de interpolación procedurales usadas por armas, escudos y VFX.</summary>
    public static class ProcTween
    {
        public static float Clamp01(float t) { return t < 0f ? 0f : (t > 1f ? 1f : t); }

        public static float OutCubic(float t)
        {
            t = Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        public static float InCubic(float t)
        {
            t = Clamp01(t);
            return t * t * t;
        }

        public static float OutQuad(float t)
        {
            t = Clamp01(t);
            return 1f - (1f - t) * (1f - t);
        }

        public static float OutBack(float t, float overshoot = 1.70158f)
        {
            t = Clamp01(t);
            float u = t - 1f;
            return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
        }

        public static float OutElastic(float t)
        {
            t = Clamp01(t);
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;
        }

        public static float OutBounce(float t)
        {
            t = Clamp01(t);
            const float n1 = 7.5625f;
            const float d1 = 2.75f;
            if (t < 1f / d1) return n1 * t * t;
            if (t < 2f / d1) { t -= 1.5f / d1; return n1 * t * t + 0.75f; }
            if (t < 2.5f / d1) { t -= 2.25f / d1; return n1 * t * t + 0.9375f; }
            t -= 2.625f / d1;
            return n1 * t * t + 0.984375f;
        }

        public static float Pulse(float time, float speed)
        {
            return 0.5f + 0.5f * Mathf.Sin(time * speed);
        }

        public static float ExpSmooth(float current, float target, float speed, float dt)
        {
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * dt));
        }

        public static Vector3 ExpSmooth(Vector3 current, Vector3 target, float speed, float dt)
        {
            return Vector3.Lerp(current, target, 1f - Mathf.Exp(-speed * dt));
        }
    }

    /// <summary>Muelle numérico simple (retroceso, escalas, HUD).</summary>
    public struct SpringValue
    {
        public float value;
        public float velocity;

        public float Update(float target, float stiffness, float damping, float dt)
        {
            float force = (target - value) * stiffness - velocity * damping;
            velocity += force * dt;
            value += velocity * dt;
            return value;
        }

        public void Impulse(float dv) { velocity += dv; }
    }
}
