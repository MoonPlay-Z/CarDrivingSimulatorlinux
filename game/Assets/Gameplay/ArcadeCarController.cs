using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Physics-based arcade car controller using WheelCollider.
    /// Aplica leyes de la física realistas: transferencia de peso,
    /// fricción Pacejka aproximada, resistencia aerodinámica,
    /// curva de torque del motor, freno motor y balanceo de carrocería.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ArcadeCarController : MonoBehaviour
    {
        [Header("Motor")]
        public float maxMotorTorque = 2600f;     // Torque máximo a 0 RPM
        public float maxEngineRPM = 6500f;       // RPM rojo
        public float idleRPM = 800f;           // RPM al ralentí
        public float maxSpeed = 55f;            // m/s ~ 198 km/h (limitador)
        public float reverseSpeed = 12f;
        public float brakeTorque = 7000f;
        public float handbrakeTorque = 9000f;

        [Header("Dirección")]
        public float maxSteerAngle = 32f;
        public float steerSpeedFactor = 0.62f;  // cuánto se reduce el giro a alta velocidad
        public float steerSmooth = 6f;

        [Header("Agarre / Fricción")]
        public float sidewaysStiffness = 1.35f;
        public float forwardStiffness = 1.9f;
        // Coeficientes Pacejka aproximados (B, C, extremumSlip)
        public float lateralPacejkaB = 1.35f;
        public float lateralPacejkaC = 1.5f;
        public float lateralPacejkaExtr = 0.45f;
        public float forwardPacejkaB = 1.9f;
        public float forwardPacejkaC = 1.6f;
        public float forwardPacejkaExtr = 0.5f;

        [Header("Agarre")]
        public float downforce = 90f;
        public float antiRollBar = 12000f;     // Anti-roll bar stiffness

        Rigidbody rb;
        WheelCollider[] wheels = new WheelCollider[0];
        bool[] isFront;
        struct WheelVisualBinding
        {
            public WheelCollider collider;
            public Transform visual;
            public Vector3 positionOffset;
            public Quaternion rotationOffset;
        }
        readonly List<WheelVisualBinding> wheelVisuals = new List<WheelVisualBinding>();

        // Estado del motor
        float currentRPM;
        float throttleInput, brakeInput, handbrakeInput, steerInput;
        float currentSteer;
        float lastSpeedKmh;

        // Track para weight transfer
        float totalCarMass;
        Vector3 weightDistribution; // x=front%, y=rear%

        Vector3 respawnPos;
        Quaternion respawnRot = Quaternion.identity;
        bool hasRespawn;

        // Track para controles
        bool loggedInput;
        public bool autopilot;
        float autopilotTime;
        public bool lockInput;
        float shieldUprightTime;
        // Escala del motor (1 = normal). VehicleHealth lo reduce al quedar dañado o destruido.
        [HideInInspector] public float speedFactor = 1f;

        public float SpeedKmh { get { return lastSpeedKmh; } }

        /// <summary>Punto al que vuelve el coche al resetear o si cae del mundo.</summary>
        public void SetRespawn(Vector3 pos, Quaternion rot)
        {
            respawnPos = pos;
            respawnRot = rot;
            hasRespawn = true;
        }

        public int AttachWheelVisuals(GameObject wheelPrefab)
        {
            if (wheelVisuals.Count > 0) return wheelVisuals.Count;
            if (wheels == null || wheels.Length == 0) CollectWheels();
            if (wheels.Length == 0) return 0;

            float prefabRadius = wheelPrefab != null ? MeasureWheelRadius(wheelPrefab) : 0f;
            var renderers = GetComponentsInChildren<Renderer>(true);
            var claimed = new HashSet<Transform>();

            foreach (var wheel in wheels)
            {
                if (wheel == null) continue;
                wheel.GetWorldPose(out Vector3 position, out Quaternion rotation);

                Transform visual = FindExistingWheelVisual(wheel, position, renderers, claimed);
                if (visual == null)
                {
                    if (wheelPrefab == null || prefabRadius <= Mathf.Epsilon) continue;

                    visual = Instantiate(wheelPrefab, transform, false).transform;
                    visual.gameObject.name = "WheelVisual_" + wheel.name;
                    visual.localScale *= Mathf.Clamp(wheel.radius / prefabRadius, 0.25f, 2.5f);
                    visual.SetPositionAndRotation(position, rotation);
                }
                else
                {
                    float visualRadius = MeasureWheelVisualRadius(visual);
                    if (visualRadius > Mathf.Epsilon)
                        visual.localScale *= Mathf.Clamp(wheel.radius / visualRadius, 0.25f, 2.5f);
                    visual.position = position;
                }

                wheelVisuals.Add(new WheelVisualBinding
                {
                    collider = wheel,
                    visual = visual,
                    positionOffset = Quaternion.Inverse(rotation) * (visual.position - position),
                    rotationOffset = Quaternion.Inverse(rotation) * visual.rotation
                });
            }

            return wheelVisuals.Count;
        }

        Transform FindExistingWheelVisual(WheelCollider wheel, Vector3 wheelPosition,
                                          Renderer[] renderers, HashSet<Transform> claimed)
        {
            float maxDistance = Mathf.Max(0.85f, wheel.radius * 2f);
            float closestSqrDistance = maxDistance * maxDistance;
            Transform closest = null;

            foreach (var renderer in renderers)
            {
                if (renderer == null || !IsWheelVisualName(renderer.gameObject.name)) continue;

                Transform root = renderer.transform;
                for (Transform parent = root.parent; parent != null && parent != transform; parent = parent.parent)
                {
                    if (IsWheelVisualName(parent.name)) root = parent;
                }

                bool alreadyClaimed = false;
                foreach (var used in claimed)
                {
                    if (root == used || root.IsChildOf(used) || used.IsChildOf(root))
                    {
                        alreadyClaimed = true;
                        break;
                    }
                }
                if (alreadyClaimed) continue;

                float distance = (renderer.bounds.center - wheelPosition).sqrMagnitude;
                if (distance < closestSqrDistance)
                {
                    closestSqrDistance = distance;
                    closest = root;
                }
            }

            if (closest != null) claimed.Add(closest);
            return closest;
        }

        static bool IsWheelVisualName(string name)
        {
            string lower = name.ToLowerInvariant();
            return !lower.Contains("collider") && !lower.Contains("steering") &&
                   (lower.Contains("wheel") || lower.Contains("tire") ||
                    lower.Contains("tyre") || lower.Contains("rim") ||
                    lower.Contains("rueda"));
        }

        static float MeasureWheelRadius(GameObject wheelPrefab)
        {
            float radius = 0f;
            Matrix4x4 rootInverse = wheelPrefab.transform.worldToLocalMatrix;

            foreach (var filter in wheelPrefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                radius = Mathf.Max(radius, MeasureRadialBounds(
                    filter.sharedMesh.bounds,
                    rootInverse * filter.transform.localToWorldMatrix));
            }

            foreach (var renderer in wheelPrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.sharedMesh == null) continue;
                radius = Mathf.Max(radius, MeasureRadialBounds(
                    renderer.sharedMesh.bounds,
                    rootInverse * renderer.transform.localToWorldMatrix));
            }

            return radius;
        }

        static float MeasureWheelVisualRadius(Transform wheelRoot)
        {
            float radius = 0f;
            foreach (var renderer in wheelRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null) continue;
                Bounds bounds = renderer.localBounds;
                for (int x = 0; x < 2; x++)
                for (int y = 0; y < 2; y++)
                for (int z = 0; z < 2; z++)
                {
                    Vector3 corner = new Vector3(
                        x == 0 ? bounds.min.x : bounds.max.x,
                        y == 0 ? bounds.min.y : bounds.max.y,
                        z == 0 ? bounds.min.z : bounds.max.z);
                    Vector3 point = wheelRoot.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                    radius = Mathf.Max(radius, Mathf.Max(Mathf.Abs(point.y), Mathf.Abs(point.z)));
                }
            }
            return radius;
        }

        static float MeasureRadialBounds(Bounds bounds, Matrix4x4 localToRoot)
        {
            float radius = 0f;
            for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
            for (int z = 0; z < 2; z++)
            {
                Vector3 corner = new Vector3(
                    x == 0 ? bounds.min.x : bounds.max.x,
                    y == 0 ? bounds.min.y : bounds.max.y,
                    z == 0 ? bounds.min.z : bounds.max.z);
                Vector3 point = localToRoot.MultiplyPoint3x4(corner);
                radius = Mathf.Max(radius, Mathf.Max(Mathf.Abs(point.y), Mathf.Abs(point.z)));
            }
            return radius;
        }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.mass = Mathf.Max(rb.mass, 1400f);
            rb.linearDamping = 0.2f;
            rb.angularDamping = 0.4f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.centerOfMass = new Vector3(0f, -0.45f, 0.1f);

            // Inicializar peso y distribución
            totalCarMass = rb.mass;
            weightDistribution = new Vector3(0.55f, 0.45f, 1f);

            CollectWheels();
            SetupSuspension();
        }

        void CollectWheels()
        {
            var found = new List<WheelCollider>(GetComponentsInChildren<WheelCollider>(true));

            if (found.Count < 4)
            {
                // Sin WheelCollider utilizables: se generan a partir de los bounds del modelo.
                Bounds b = new Bounds(Vector3.zero, Vector3.zero);
                bool has = false;
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                {
                    string rn = r.gameObject.name.ToLower();
                    if (rn.Contains("shadow") || rn.Contains("projector")) continue;
                    if (r.GetComponent<Projector>() != null) continue;
                    Bounds source = r.localBounds;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        Vector3 localCorner = new Vector3(
                            (corner & 1) == 0 ? source.min.x : source.max.x,
                            (corner & 2) == 0 ? source.min.y : source.max.y,
                            (corner & 4) == 0 ? source.min.z : source.max.z);
                        Vector3 point = transform.InverseTransformPoint(
                            r.transform.TransformPoint(localCorner));
                        if (!has) { b = new Bounds(point, Vector3.zero); has = true; }
                        else b.Encapsulate(point);
                    }
                }
                if (!has) b = new Bounds(Vector3.zero, new Vector3(1.8f, 1.3f, 4.4f));

                float halfW = Mathf.Max(0.75f, b.extents.x * 0.85f);
                float halfL = Mathf.Max(1.3f, b.extents.z * 0.72f);
                float radius = Mathf.Clamp(b.size.y * 0.22f, 0.28f, 0.42f);
                float y = b.min.y + radius + 0.05f;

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
                float localZ = transform.InverseTransformPoint(w.transform.position).z;
                maxZ = Mathf.Max(maxZ, localZ);
                minZ = Mathf.Min(minZ, localZ);
            }
            float mid = (maxZ + minZ) * 0.5f;
            for (int i = 0; i < wheels.Length; i++)
                isFront[i] = transform.InverseTransformPoint(wheels[i].transform.position).z >= mid;

            foreach (var w in wheels)
            {
                w.mass = 24f;
                w.suspensionDistance = 0.28f;
                w.forceAppPointDistance = 0.15f;
                var spring = w.suspensionSpring;
                spring.spring = 50000f;
                spring.damper = 6000f;
                spring.targetPosition = 0.5f;
                w.suspensionSpring = spring;

                var fwd = w.forwardFriction;
                fwd.extremumSlip = 0.5f; fwd.extremumValue = 1f; fwd.asymptoteSlip = 0.95f; fwd.asymptoteValue = 0.5f;
                fwd.stiffness = forwardStiffness;
                w.forwardFriction = fwd;

                var side = w.sidewaysFriction;
                side.extremumSlip = 0.3f; side.extremumValue = 1f; side.asymptoteSlip = 0.7f; side.asymptoteValue = 0.6f;
                side.stiffness = lateralPacejkaB;
                w.sidewaysFriction = side;
            }
        }

        void SetupSuspension()
        {
            // Configurar resorte y amortiguador por cada rueda
            foreach (var w in wheels)
            {
                var spring = w.suspensionSpring;
                spring.spring = 50000f;
                spring.damper = 6000f;
                spring.targetPosition = 0.5f;
                w.suspensionSpring = spring;
            }
        }

        void Update()
        {
            float keyboardThrottle =
                (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) -
                (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            float keyboardSteer =
                (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) -
                (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            throttleInput = ReadAxisOrKeyboard("Vertical", keyboardThrottle);
            steerInput = ReadAxisOrKeyboard("Horizontal", keyboardSteer);

            brakeInput = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.JoystickButton1) ? 1f : 0f;
            handbrakeInput = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ||
                             Input.GetKey(KeyCode.JoystickButton0) ? 1f : 0f;
            if (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.JoystickButton7)) ResetCar();
            if (!lockInput && Input.GetKeyDown(KeyCode.P))
            {
                autopilot = !autopilot;
                autopilotTime = 0f;
                Debug.Log("[ECDS] Piloto automático " + (autopilot ? "activado." : "desactivado."));
            }

            if (lockInput)
            {
                throttleInput = 0f;
                steerInput = 0f;
                brakeInput = 0f;
                handbrakeInput = 0f;
                autopilot = false;
            }

            // Diagnóstico de controles
            if (!loggedInput && (Mathf.Abs(throttleInput) > 0.01f ||
                                 Mathf.Abs(steerInput) > 0.01f || brakeInput > 0.5f ||
                                 handbrakeInput > 0.5f))
            {
                loggedInput = true;
                Debug.Log("[ECDS] Controles activos: acelerador=" + throttleInput +
                          " dirección=" + steerInput + " freno=" + brakeInput +
                          " freno de mano=" + handbrakeInput);
            }

            if (autopilot)
            {
                bool userInput = Mathf.Abs(throttleInput) > 0.01f ||
                                 Mathf.Abs(steerInput) > 0.01f || brakeInput > 0.5f ||
                                 handbrakeInput > 0.5f;
                if (userInput)
                {
                    autopilot = false;
                }
                else
                {
                    autopilotTime += Time.deltaTime;
                    throttleInput = autopilotTime < 7f ? 1f : 0f;
                    steerInput = 0f;
                    brakeInput = 0f;
                    if (autopilotTime > 7.5f) autopilot = false;
                }
            }
        }

        static float ReadAxisOrKeyboard(string axisName, float keyboardValue)
        {
            float axisValue = Input.GetAxisRaw(axisName);
            return Mathf.Abs(axisValue) > 0.01f ? axisValue : keyboardValue;
        }

        void UpdateDynamicWeight(float speed)
        {
            float totalWeight = totalCarMass * Physics.gravity.magnitude;
            float longitudinalInput = throttleInput;
            if (brakeInput > 0.5f)
                longitudinalInput = -Mathf.Sign(speed) * brakeInput;

            float transfer = Mathf.Clamp(longitudinalInput, -1f, 1f) * 0.08f;
            float frontShare = Mathf.Clamp(weightDistribution.x - transfer, 0.35f, 0.75f);
            float frontWeight = totalWeight * frontShare;
            float rearWeight = totalWeight - frontWeight;

            for (int i = 0; i < wheels.Length; i++)
            {
                WheelCollider w = wheels[i];
                bool front = isFront[i];
                float wheelLoad = front ? frontWeight / 2f : rearWeight / 2f;
                float stiffnessMultiplier = Mathf.Clamp(wheelLoad / (totalWeight / 4f), 0.7f, 1.3f);
                var side = w.sidewaysFriction;
                side.stiffness = lateralPacejkaB * stiffnessMultiplier;
                w.sidewaysFriction = side;
                var fwd = w.forwardFriction;
                fwd.stiffness = forwardPacejkaB * stiffnessMultiplier;
                w.forwardFriction = fwd;
            }
        }

        void FixedUpdate()
        {
            // Si se cae del mundo, vuelve al punto de aparición.
            if (hasRespawn && transform.position.y < respawnPos.y - 20f)
            {
                ResetCar();
                return;
            }

            float speed = Vector3.Dot(rb.linearVelocity, transform.forward);
            lastSpeedKmh = Mathf.Abs(speed) * 3.6f;

            // --- CÁLCULO DE RPM ---
            // Relacionar velocidad del motor con velocidad del coche
            // Aproximación: a 198 km/h (55 m/s) el motor está en rojo
            float speedNormalized = Mathf.Clamp01(Mathf.Abs(speed) / maxSpeed);
            currentRPM = Mathf.Lerp(idleRPM, maxEngineRPM, speedNormalized);

            // --- RESISTENCIA AERODINÁMICA ---
            // Fdrag = 0.5 * rho * Cd * A * v²
            // Para UHD 630: approx 1.2 kg/m³ rho, Cd*A ~ 0.7 m²
            float airDensity = 1.2f;
            float dragCoeffArea = 0.7f;
            Vector3 velocity = rb.linearVelocity;
            if (velocity.sqrMagnitude > 0.01f)
            {
                float dragForce = 0.5f * airDensity * dragCoeffArea * velocity.sqrMagnitude;
                rb.AddForce(-velocity.normalized * dragForce);
            }

            UpdateDynamicWeight(speed);

            // --- MOTOR CON CURVA DE TORQUE ---
            float factor = Mathf.Clamp01(Mathf.Abs(speed) / maxSpeed);
            float targetSteer = maxSteerAngle * steerInput * (1f - steerSpeedFactor * factor);
            currentSteer = Mathf.Lerp(currentSteer, targetSteer, Time.fixedDeltaTime * steerSmooth);

            bool wantBrake = brakeInput > 0.5f;
            bool holding = !wantBrake && handbrakeInput < 0.5f &&
                           Mathf.Abs(throttleInput) < 0.05f;

            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                if (isFront[i]) w.steerAngle = currentSteer;

                float motor = 0f;
                if (!wantBrake)
                {
                    if (throttleInput > 0.05f && speed < maxSpeed)
                    {
                        // Curva de torque: máximo al bajo régimen, caída al alto régimen
                        float rpmFactor = 1f - Mathf.Clamp01((currentRPM - idleRPM) / (maxEngineRPM - idleRPM));
                        motor = maxMotorTorque * throttleInput * rpmFactor * (1f - 0.65f * factor);
                    }
                    else if (throttleInput < -0.05f)
                    {
                        // Freno motor: solo si velocidad > 0.5 m/s
                        if (speed > 0.5f) motor = 0f;                 // frenar con motor
                        else if (speed > -reverseSpeed)
                            motor = maxMotorTorque * 0.45f * throttleInput;
                    }
                }

                float brake = 0f;
                if (wantBrake) brake = brakeTorque;
                else if (throttleInput < -0.05f && speed > 0.5f) brake = brakeTorque * 0.8f;

                if (handbrakeInput > 0.5f && !isFront[i])
                    brake = handbrakeTorque;

                if (holding) brake = Mathf.Max(brake, brakeTorque);

                // Vehículo dañado/destruido: el motor pierde fuerza y frena.
                motor *= Mathf.Clamp01(speedFactor);
                if (speedFactor < 0.999f)
                    brake = Mathf.Max(brake, brakeTorque * (1f - Mathf.Clamp01(speedFactor)) *
                                             Mathf.Clamp01(Mathf.Abs(speed) / 2f));

                // Aplicar motor y freno al WheelCollider
                w.motorTorque = motor;
                w.brakeTorque = brake;

                // --- SUSPENSIÓN: fuerzas verticales ---
                // Leer información del suspension
                WheelFrictionCurve fc = w.forwardFriction;
                // Nothing special needed here - the suspension spring handles vertical movement
            }

            // Anti-roll bar: fuerza opuesta al balanceo
            // Leer compresión de cada suspensión
            float frontCompression = 0f, rearCompression = 0f;
            for (int i = 0; i < wheels.Length; i++)
            {
                WheelCollider w = wheels[i];
                bool front = isFront[i];
                // La compression es 1.0 - targetPosition (0=extendido, 1=comprimido)
                float compress = 1f - w.suspensionSpring.targetPosition;
                if (front) frontCompression = compress;
                else rearCompression = compress;
            }

            // Fuerza anti-roll bar proporcional a la diferencia de compresión
            float rollDiff = frontCompression - rearCompression;
            float rollForce = antiRollBar * rollDiff * Time.fixedDeltaTime;
            rb.AddTorque(transform.up * rollForce);

            // Anti-roll: evita que el coche vuelque en curvas fuertes.
            Vector3 localAng = transform.InverseTransformDirection(rb.angularVelocity);
            localAng.z *= 0.85f;
            if (shieldUprightTime > 0f)
            {
                shieldUprightTime = Mathf.Max(0f, shieldUprightTime - Time.fixedDeltaTime);
                Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                if (flatForward.sqrMagnitude > 0.01f)
                {
                    Quaternion upright = Quaternion.LookRotation(flatForward.normalized, Vector3.up);
                    rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, upright,
                        150f * Time.fixedDeltaTime));
                }
                localAng.x *= 0.35f;
                localAng.z *= 0.25f;
            }
            rb.angularVelocity = transform.TransformDirection(localAng);

            // Actualizar medidor de RPM en debug
            // Debug.Log("[ECDS] RPM: " + Mathf.RoundToInt(currentRPM) + " Vel: " + lastSpeedKmh + " Km/h");

            UpdateVisuals();
        }

        public void StabilizeForShield()
        {
            if (rb == null)
                rb = GetComponent<Rigidbody>();
            if (rb == null)
                return;

            shieldUprightTime = Mathf.Max(shieldUprightTime, 1.25f);
            Vector3 localAngularVelocity = transform.InverseTransformDirection(rb.angularVelocity);
            localAngularVelocity.x = 0f;
            localAngularVelocity.z = 0f;
            rb.angularVelocity = transform.TransformDirection(localAngularVelocity);
        }

        void UpdateVisuals()
        {
            foreach (var binding in wheelVisuals)
            {
                if (binding.collider == null || binding.visual == null) continue;
                binding.collider.GetWorldPose(out Vector3 position, out Quaternion rotation);
                binding.visual.SetPositionAndRotation(
                    position + rotation * binding.positionOffset,
                    rotation * binding.rotationOffset);
            }
        }

        public void ResetCar()
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            if (hasRespawn)
            {
                transform.position = respawnPos + Vector3.up * 1.2f;
                transform.rotation = respawnRot;
            }
            else
            {
                transform.position += Vector3.up * 1.5f;
                transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            }
            // Reset RPM al reappear
            currentRPM = idleRPM;
        }
    }
}