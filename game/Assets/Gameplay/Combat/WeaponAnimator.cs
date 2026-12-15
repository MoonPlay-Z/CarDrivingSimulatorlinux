using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Animaciones 100% procedurales del arma: retroceso con muelle, balanceo,
    /// giro de minigun, órbitas mágicas, carga del railgun y recarga.
    /// </summary>
    public class WeaponAnimator : MonoBehaviour
    {
        public Transform recoilRoot;
        public Transform muzzle;
        public Transform spinPart;
        public Transform orbiterRoot;
        public Transform chargeIndicator;
        public Vector3 baseLocalPos;
        public Vector3 baseSpinPos;
        public Vector3 baseChargeScale = Vector3.one;
        public Color elementColor;
        public bool isMinigun;
        public bool isRailgun;

        float recoilOffset;
        float recoilVelocity;
        float spinSpeed;
        float reloadT = -1f;
        float charge01;
        float orbitAngle;

        public float RecoilOffset { get { return recoilOffset; } }

        void Awake()
        {
            if (recoilRoot != null) baseLocalPos = recoilRoot.localPosition;
            if (spinPart != null) baseSpinPos = spinPart.localPosition;
            if (chargeIndicator != null) baseChargeScale = chargeIndicator.localScale;
        }

        public void Fire(float strength)
        {
            recoilVelocity += Mathf.Clamp(8f + strength * 38f, 8f, 30f);
        }

        public void SetSpin(float target01, float dt)
        {
            if (!isMinigun) return;
            if (target01 > 0.05f)
                spinSpeed = Mathf.MoveTowards(spinSpeed, 1400f * target01, 1800f * dt);
            else
                spinSpeed = Mathf.MoveTowards(spinSpeed, 0f, 700f * dt);
        }

        public void SetCharge(float value01)
        {
            charge01 = Mathf.Clamp01(value01);
        }

        public void SetReload(float progress01)
        {
            reloadT = progress01 >= 0f ? Mathf.Clamp01(progress01) : -1f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float time = Time.time;

            // Muelle de retroceso.
            float force = -recoilOffset * 240f - recoilVelocity * 20f;
            recoilVelocity += force * dt;
            recoilOffset += recoilVelocity * dt * 0.16f;
            if (recoilOffset < 0f) recoilOffset = 0f;

            if (recoilRoot != null)
            {
                Vector3 pos = baseLocalPos;
                float bob = Mathf.Sin(time * 2.1f + transform.GetInstanceID() * 0.01f) * 0.012f;
                pos += Vector3.up * bob;
                pos += Vector3.back * recoilOffset;
                Quaternion rot = Quaternion.identity;
                if (reloadT >= 0f)
                {
                    float s = Mathf.Sin(reloadT * Mathf.PI);
                    pos += Vector3.down * s * 0.16f;
                    rot = Quaternion.Euler(-reloadT * 35f + s * 20f, 0f, s * 25f);
                }
                else
                {
                    rot = Quaternion.Euler(-recoilOffset * 95f, 0f, bob * 60f);
                }
                recoilRoot.localPosition = pos;
                recoilRoot.localRotation = rot;
            }

            if (spinPart != null && isMinigun)
            {
                spinPart.Rotate(0f, 0f, spinSpeed * dt, Space.Self);
            }

            if (orbiterRoot != null)
            {
                orbitAngle += dt * (70f + (charge01 + 0.2f) * 180f);
                orbiterRoot.localRotation = Quaternion.Euler(0f, orbitAngle, Mathf.Sin(time * 1.7f) * 18f);
            }

            if (chargeIndicator != null)
            {
                float pulse = 1f + Mathf.Sin(time * (4f + charge01 * 20f)) * (0.06f + charge01 * 0.18f);
                chargeIndicator.localScale = baseChargeScale * (pulse + charge01 * 0.65f);
            }
        }
    }
}
