using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Controlador arcade basado en WheelCollider. Sustituye a EVP.VehicleController
    /// (cuyo código no es recuperable) manteniendo el coche visual original.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ArcadeCarController : MonoBehaviour
    {
        [Header("Motor")]
        public float maxMotorTorque = 2600f;
        public float maxSpeed = 55f;            // m/s ~ 198 km/h
        public float reverseSpeed = 12f;
        public float brakeTorque = 7000f;
        public float handbrakeTorque = 9000f;

        [Header("Dirección")]
        public float maxSteerAngle = 32f;
        public float steerSpeedFactor = 0.62f;  // cuánto se reduce el giro a alta velocidad
        public float steerSmooth = 6f;

        [Header("Agarre")]
        public float downforce = 90f;
        public float sidewaysStiffness = 1.35f;
        public float forwardStiffness = 1.9f;

        Rigidbody rb;
        WheelCollider[] wheels = new WheelCollider[0];
        readonly List<Transform> wheelVisuals = new List<Transform>();
        readonly List<Quaternion> wheelVisualBase = new List<Quaternion>();
        bool[] isFront;

        float steerInput, throttleInput, brakeInput;
        float currentSteer;
        float lastSpeedKmh;

        public float SpeedKmh { get { return lastSpeedKmh; } }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.mass = Mathf.Max(rb.mass, 1200f);
            rb.drag = 0.02f;
            rb.angularDrag = 0.4f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.centerOfMass = new Vector3(0f, -0.30f, 0.05f);

            CollectWheels();
            SetupVisuals();
        }

        void CollectWheels()
        {
            var found = new List<WheelCollider>(GetComponentsInChildren<WheelCollider>(true));

            if (found.Count < 4)
            {
                // Sin WheelCollider utilizables: se generan a partir de los bounds del modelo.
                Bounds b = new Bounds(transform.position, Vector3.zero);
                bool has = false;
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                {
                    string rn = r.gameObject.name.ToLower();
                    if (rn.Contains("shadow") || rn.Contains("projector")) continue;
                    if (r.GetComponent<Projector>() != null) continue;
                    if (!has) { b = r.bounds; has = true; }
                    else b.Encapsulate(r.bounds);
                }
                if (!has) b = new Bounds(transform.position, new Vector3(1.8f, 1.3f, 4.4f));

                float halfW = Mathf.Max(0.75f, b.extents.x * 0.85f);
                float halfL = Mathf.Max(1.3f, b.extents.z * 0.72f);
                float radius = Mathf.Clamp(b.size.y * 0.22f, 0.28f, 0.42f);
                float y = b.min.y + radius + 0.05f - transform.position.y;

                found.Clear();
                float[] xs = { -halfW, halfW };
                float[] zs = { halfL, -halfL };
                for (int i = 0; i < 4; i++)
                {
                    var go = new GameObject("Wheel_" + i);
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = new Vector3(xs[i % 2], y, zs[i / 2]);
                    var wc = go.AddComponent<WheelCollider>();
                    wc.radius = radius;
                    found.Add(wc);
                }
            }

            wheels = found.ToArray();
            isFront = new bool[wheels.Length];
            float maxZ = float.MinValue, minZ = float.MaxValue;
            foreach (var w in wheels)
            {
                maxZ = Mathf.Max(maxZ, w.transform.position.z);
                minZ = Mathf.Min(minZ, w.transform.position.z);
            }
            float mid = (maxZ + minZ) * 0.5f;
            for (int i = 0; i < wheels.Length; i++) isFront[i] = wheels[i].transform.position.z >= mid;

            foreach (var w in wheels)
            {
                w.mass = 24f;
                w.suspensionDistance = 0.24f;
                w.forceAppPointDistance = 0.1f;
                var spring = w.suspensionSpring;
                spring.spring = 42000f;
                spring.damper = 4800f;
                spring.targetPosition = 0.55f;
                w.suspensionSpring = spring;

                var fwd = w.forwardFriction;
                fwd.extremumSlip = 0.45f; fwd.extremumValue = 1f; fwd.asymptoteSlip = 0.9f; fwd.asymptoteValue = 0.5f;
                fwd.stiffness = forwardStiffness;
                w.forwardFriction = fwd;

                var side = w.sidewaysFriction;
                side.extremumSlip = 0.22f; side.extremumValue = 1f; side.asymptoteSlip = 0.6f; side.asymptoteValue = 0.55f;
                side.stiffness = sidewaysStiffness;
                w.sidewaysFriction = side;
            }
        }

        void SetupVisuals()
        {
            var renderers = GetComponentsInChildren<MeshRenderer>(true);
            foreach (var wc in wheels)
            {
                Transform best = null;
                float bestDist = 0.9f;
                foreach (var r in renderers)
                {
                    string n = r.gameObject.name.ToLower();
                    if (!n.Contains("wheel") && !n.Contains("rueda") && !n.Contains("tyre") && !n.Contains("tire")) continue;
                    float d = Vector3.Distance(r.bounds.center, wc.transform.position);
                    if (d < bestDist) { bestDist = d; best = r.transform; }
                }
                wheelVisuals.Add(best);
                wheelVisualBase.Add(best != null ? best.localRotation : Quaternion.identity);
            }
        }

        void Update()
        {
            float up = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) ? 1f : 0f;
            float down = (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) ? 1f : 0f;
            throttleInput = up - down;

            float left = (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) ? 1f : 0f;
            float right = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) ? 1f : 0f;
            steerInput = right - left;

            brakeInput = Input.GetKey(KeyCode.Space) ? 1f : 0f;
            if (Input.GetKeyDown(KeyCode.R)) ResetCar();
        }

        void FixedUpdate()
        {
            float speed = Vector3.Dot(rb.velocity, transform.forward);
            lastSpeedKmh = Mathf.Abs(speed) * 3.6f;

            float factor = Mathf.Clamp01(Mathf.Abs(speed) / maxSpeed);
            float targetSteer = maxSteerAngle * steerInput * (1f - steerSpeedFactor * factor);
            currentSteer = Mathf.Lerp(currentSteer, targetSteer, Time.fixedDeltaTime * steerSmooth);

            bool wantBrake = brakeInput > 0.5f;
            bool reversing = speed < -0.5f;

            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                if (isFront[i]) w.steerAngle = currentSteer;

                float motor = 0f;
                if (!wantBrake)
                {
                    if (throttleInput > 0.05f && speed < maxSpeed)
                        motor = maxMotorTorque * throttleInput * (1f - 0.65f * factor);
                    else if (throttleInput < -0.05f)
                    {
                        if (speed > 0.5f) motor = 0f;                 // frenar con motor
                        else if (speed > -reverseSpeed) motor = maxMotorTorque * 0.45f * throttleInput;
                    }
                }

                float brake = 0f;
                if (wantBrake) brake = brakeTorque;
                else if (throttleInput < -0.05f && speed > 0.5f) brake = brakeTorque * 0.8f;

                // Freno de mano: bloquea el eje trasero para derrapar.
                if (brakeInput > 0.5f && !isFront[i] && Mathf.Abs(currentSteer) > 3f)
                    brake = handbrakeTorque;

                w.motorTorque = motor;
                w.brakeTorque = brake;
            }

            rb.AddForce(-transform.up * downforce * Mathf.Abs(speed));

            // Anti-roll: evita que el coche vuelque en curvas fuertes.
            Vector3 localAng = transform.InverseTransformDirection(rb.angularVelocity);
            localAng.z *= 0.85f;
            rb.angularVelocity = transform.TransformDirection(localAng);

            UpdateVisuals();
        }

        void UpdateVisuals()
        {
            float spin = lastSpeedKmh * Time.fixedDeltaTime * 2.2f;
            for (int i = 0; i < wheelVisuals.Count; i++)
            {
                var t = wheelVisuals[i];
                if (t == null) continue;
                float steer = (isFront != null && i < isFront.Length && isFront[i]) ? currentSteer : 0f;
                t.localRotation = Quaternion.Euler(spin * (i % 2 == 0 ? 1f : 1f), steer, 0f) * wheelVisualBase[i];
            }
        }

        public void ResetCar()
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            transform.position += Vector3.up * 1.5f;
            transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
        }
    }
}
