using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    public class TrafficCar : VehicleHealth
    {
        static readonly float[] SteeringAngles = { 0f, 12f, -12f, 24f, -24f, 36f, -36f, 50f, -50f };
        static readonly RaycastHit[] ObstacleHits = new RaycastHit[16];
        const float ObstacleBraking = 8f;
        const float ObstacleClearance = 2f;

        struct WheelVisualBinding
        {
            public Transform visual;
            public Vector3 localPosition;
            public Quaternion localRotation;
            public Quaternion rotationOffset;
            public float radius;
            public float spin;
        }

        TrafficManager manager;
        Transform player;
        Rigidbody body;
        CombatRig combatRig;
        readonly List<WheelVisualBinding> wheelVisuals = new List<WheelVisualBinding>();
        float targetSpeed;
        float currentSpeed;
        float groundOffset;
        float stuckTime;
        float thinkTimer;
        float desiredSpeed;
        bool hasRoadAhead;
        Vector3 driveDirection;
        Bounds localBounds;
        Damageable target;
        float targetTimer;
        float roamTimer;
        Vector3 roamTarget;
        int spawnId;

        public bool Configure(TrafficManager owner, Transform playerTransform, Vector3 roadPoint,
                              Vector3 direction, float speed, Color paint, GameObject wheelPrefab)
        {
            manager = owner;
            player = playerTransform;
            targetSpeed = speed;
            currentSpeed = speed;
            desiredSpeed = speed;
            team = Team.Enemy;
            displayName = "Vehículo rival " + name;
            maxHealth = 360f;
            health = maxHealth;
            healthRegen = 5f;
            roamTimer = Random.Range(18f, 32f);
            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            driveDirection = direction;

            if (!TryCalculateLocalBounds(out localBounds))
            {
                Debug.LogWarning("[ECDS] El prefab de tráfico no tiene renderers: " + name);
                return false;
            }

            ApplyPaint(paint);
            groundOffset = -localBounds.min.y * Mathf.Abs(transform.lossyScale.y);
            transform.position = new Vector3(roadPoint.x, roadPoint.y + groundOffset, roadPoint.z);

            AttachWheelVisuals(wheelPrefab);
            if (wheelVisuals.Count < 4)
                Debug.LogWarning("[ECDS] " + name + " tiene solo " + wheelVisuals.Count +
                                 " ruedas visuales; prefab de rueda=" + (wheelPrefab != null));
            else
                Debug.Log("[ECDS] Ruedas visuales del rival " + name + ": " + wheelVisuals.Count);
            var oldColliders = GetComponentsInChildren<Collider>(true);
            foreach (var oldCollider in oldColliders)
                oldCollider.enabled = false;

            var bodyParts = GetComponentsInChildren<Rigidbody>(true);
            foreach (var part in bodyParts)
            {
                if (part != null && part.gameObject != gameObject)
                    Destroy(part);
            }

            body = GetComponent<Rigidbody>();
            if (body == null)
                body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = false;
            body.useGravity = true;
            body.mass = 1250f;
            body.maxDepenetrationVelocity = 5f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.constraints = RigidbodyConstraints.None;
            body.linearDamping = 0.1f;
            body.angularDamping = 3.5f;
            body.maxAngularVelocity = 8f;
            body.centerOfMass = new Vector3(0f, -0.45f, 0f);

            var box = gameObject.AddComponent<BoxCollider>();
            box.center = localBounds.center;
            box.size = new Vector3(
                Mathf.Max(1.5f, localBounds.size.x),
                Mathf.Max(1f, localBounds.size.y),
                Mathf.Max(3f, localBounds.size.z));
            if (!manager.TryGetRandomRoadPoint(transform.position, out roamTarget))
                roamTarget = transform.position + transform.forward * 120f;
            return true;
        }

        void AttachWheelVisuals(GameObject wheelPrefab)
        {
            WheelCollider[] colliders = GetComponentsInChildren<WheelCollider>(true);
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            var claimed = new List<Transform>();
            var anchors = new List<(Vector3 position, Quaternion rotation, float radius)>();

            foreach (var wheel in colliders)
            {
                if (wheel == null) continue;
                Vector3 localPosition = transform.InverseTransformPoint(wheel.transform.position);
                bool duplicate = false;
                foreach (var anchor in anchors)
                {
                    if ((anchor.position - localPosition).sqrMagnitude < 0.12f * 0.12f)
                    {
                        duplicate = true;
                        break;
                    }
                }
                if (duplicate) continue;
                anchors.Add((localPosition,
                    Quaternion.Inverse(transform.rotation) * wheel.transform.rotation,
                    wheel.radius));
            }

            if (anchors.Count < 4)
            {
                anchors.Clear();
                float halfWidth = Mathf.Max(0.65f, localBounds.extents.x * 0.78f);
                float halfLength = Mathf.Max(1.15f, localBounds.extents.z * 0.72f);
                float radius = Mathf.Clamp(localBounds.size.y * 0.22f, 0.28f, 0.42f);
                float y = localBounds.min.y + radius * 0.85f;
                anchors.Add((new Vector3(-halfWidth, y, halfLength), Quaternion.identity, radius));
                anchors.Add((new Vector3(halfWidth, y, halfLength), Quaternion.identity, radius));
                anchors.Add((new Vector3(-halfWidth, y, -halfLength), Quaternion.identity, radius));
                anchors.Add((new Vector3(halfWidth, y, -halfLength), Quaternion.identity, radius));
            }

            float prefabRadius = wheelPrefab != null ? MeasureWheelRadius(wheelPrefab) : 0f;
            foreach (var anchor in anchors)
            {
                Vector3 worldPosition = transform.TransformPoint(anchor.position);
                Quaternion worldRotation = transform.rotation * anchor.rotation;
                Transform visual = FindWheelVisual(worldPosition, renderers, claimed);

                if (visual == null && wheelPrefab != null && prefabRadius > Mathf.Epsilon)
                {
                    visual = Instantiate(wheelPrefab, transform, false).transform;
                    visual.gameObject.name = "BattleWheel_" + wheelVisuals.Count;
                    visual.localScale *= Mathf.Clamp(anchor.radius / prefabRadius, 0.25f, 2.5f);
                    MaterialFixer.Fix(visual.gameObject);
                }
                else if (visual != null)
                {
                    float visualRadius = MeasureWheelVisualRadius(visual);
                    if (visualRadius > Mathf.Epsilon)
                        visual.localScale *= Mathf.Clamp(anchor.radius / visualRadius, 0.25f, 2.5f);
                }

                if (visual == null) continue;
                Quaternion rotationOffset = Quaternion.Inverse(worldRotation) * visual.rotation;
                visual.SetPositionAndRotation(worldPosition, worldRotation * rotationOffset);
                wheelVisuals.Add(new WheelVisualBinding
                {
                    visual = visual,
                    localPosition = anchor.position,
                    localRotation = anchor.rotation,
                    rotationOffset = rotationOffset,
                    radius = Mathf.Max(0.1f, anchor.radius)
                });
            }
        }

        Transform FindWheelVisual(Vector3 wheelPosition, Renderer[] renderers, List<Transform> claimed)
        {
            Transform closest = null;
            float bestDistance = Mathf.Max(0.85f, localBounds.size.y * 0.6f);
            bestDistance *= bestDistance;
            foreach (var renderer in renderers)
            {
                if (renderer == null || !IsWheelVisualName(renderer.gameObject.name))
                    continue;

                Transform root = renderer.transform;
                for (Transform parent = root.parent; parent != null && parent != transform; parent = parent.parent)
                    if (IsWheelVisualName(parent.name)) root = parent;

                bool used = false;
                foreach (var item in claimed)
                    if (root == item || root.IsChildOf(item) || item.IsChildOf(root))
                    {
                        used = true;
                        break;
                    }
                if (used) continue;

                float distance = (renderer.bounds.center - wheelPosition).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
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

        static float MeasureWheelRadius(GameObject prefab)
        {
            float radius = 0f;
            foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null) continue;
                Bounds bounds = renderer.localBounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 localCorner = new Vector3(
                        (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                        (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                    Vector3 point = prefab.transform.InverseTransformPoint(
                        renderer.transform.TransformPoint(localCorner));
                    radius = Mathf.Max(radius, Mathf.Max(Mathf.Abs(point.y), Mathf.Abs(point.z)));
                }
            }
            return radius;
        }

        static float MeasureWheelVisualRadius(Transform root)
        {
            float radius = 0f;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null) continue;
                Bounds bounds = renderer.localBounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 localCorner = new Vector3(
                        (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                        (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                    Vector3 point = root.InverseTransformPoint(renderer.transform.TransformPoint(localCorner));
                    radius = Mathf.Max(radius, Mathf.Max(Mathf.Abs(point.y), Mathf.Abs(point.z)));
                }
            }
            return radius;
        }

        public void SetSpawnId(int id)
        {
            spawnId = id;
        }

        public void AttachCombat()
        {
            combatRig = CombatRig.AttachRival(gameObject, null, "rival_" + spawnId);
        }

        bool TryCalculateLocalBounds(out Bounds bounds)
        {
            var renderers = GetComponentsInChildren<Renderer>(true);
            bool found = false;
            bounds = new Bounds();

            foreach (var renderer in renderers)
            {
                if (renderer == null)
                    continue;

                Bounds source = renderer.localBounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 localCorner = new Vector3(
                        (corner & 1) == 0 ? source.min.x : source.max.x,
                        (corner & 2) == 0 ? source.min.y : source.max.y,
                        (corner & 4) == 0 ? source.min.z : source.max.z);
                    Vector3 point = transform.InverseTransformPoint(
                        renderer.transform.TransformPoint(localCorner));
                    if (!found)
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        found = true;
                    }
                    else
                    {
                        bounds.Encapsulate(point);
                    }
                }
            }

            return found;
        }

        void ApplyPaint(Color paint)
        {
            var renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var renderer in renderers)
            {
                if (renderer == null)
                    continue;

                foreach (var material in renderer.sharedMaterials)
                {
                    if (material == null)
                        continue;

                    string name = material.name;
                    if ((name.IndexOf("body", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                         name.IndexOf("paint", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                         name.IndexOf("traffic", System.StringComparison.OrdinalIgnoreCase) < 0) ||
                        name.IndexOf("wheel", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("glass", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("window", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("light", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    if (material.HasProperty("_Color"))
                        material.SetColor("_Color", paint);
                }
            }
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead || player == null)
                return;

            targetTimer -= Time.deltaTime;
            if (targetTimer <= 0f || target == null || target.IsDead)
            {
                targetTimer = Random.Range(0.35f, 0.65f);
                target = Damageable.FindNearestOpponent(transform.position, team, 180f, gameObject);
                if (combatRig != null)
                    combatRig.SetAITarget(target);
            }
        }

        void LateUpdate()
        {
            if (body == null || wheelVisuals.Count == 0)
                return;

            float speed = Vector3.Dot(body.linearVelocity, transform.forward);
            float deltaTime = Time.deltaTime;
            for (int i = 0; i < wheelVisuals.Count; i++)
            {
                var binding = wheelVisuals[i];
                if (binding.visual == null) continue;
                binding.spin += speed / binding.radius * Mathf.Rad2Deg * deltaTime;
                Quaternion baseRotation = transform.rotation * binding.localRotation;
                binding.visual.SetPositionAndRotation(
                    transform.TransformPoint(binding.localPosition),
                    baseRotation * Quaternion.AngleAxis(binding.spin, Vector3.right) *
                    binding.rotationOffset);
                wheelVisuals[i] = binding;
            }
        }

        void FixedUpdate()
        {
            if (IsDead)
                return;

            if (manager == null || player == null || body == null)
            {
                if (manager != null)
                    manager.RemoveVehicle(this);
                else
                    Destroy(gameObject);
                return;
            }

            Vector3 position = body.position;
            thinkTimer -= Time.fixedDeltaTime;
            if (thinkTimer <= 0f)
            {
                thinkTimer = 0.2f;
                Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                roamTimer -= thinkTimer;
                if (target == null && (roamTimer <= 0f ||
                    (roamTarget - position).sqrMagnitude < 30f * 30f))
                {
                    roamTimer = Random.Range(24f, 42f);
                    if (!manager.TryGetRandomRoadPoint(position, out roamTarget))
                        roamTarget = position + forward * Random.Range(100f, 180f);
                }

                Vector3 desiredHeading = forward;
                float targetDistance = float.MaxValue;
                if (target != null && !target.IsDead)
                {
                    Vector3 toTarget = target.Center - position;
                    toTarget.y = 0f;
                    targetDistance = toTarget.magnitude;
                    if (targetDistance > 38f)
                        desiredHeading = toTarget.normalized;
                    else if (targetDistance > 0.1f)
                        desiredHeading = (spawnId % 2 == 0 ? 1f : -1f) *
                                         Vector3.Cross(Vector3.up, toTarget.normalized);
                }
                else
                {
                    Vector3 toRoamTarget = roamTarget - position;
                    toRoamTarget.y = 0f;
                    if (toRoamTarget.sqrMagnitude > 1f)
                        desiredHeading = toRoamTarget.normalized;
                }

                hasRoadAhead = false;
                float bestScore = float.NegativeInfinity;
                float bestObstacleDistance = 0f;

                foreach (float angle in SteeringAngles)
                {
                    Vector3 candidateDirection = Quaternion.AngleAxis(angle, Vector3.up) * forward;
                    Vector3 probe = position + candidateDirection * 8f;
                    if (!manager.TryGetRoadPoint(probe, out _))
                        continue;

                    float obstacleDistance = FindObstacleDistance(position, candidateDirection);
                    float score = Vector3.Dot(candidateDirection, desiredHeading);
                    if (obstacleDistance < 4f)
                        score -= 3f;
                    else if (obstacleDistance < 10f)
                        score -= (10f - obstacleDistance) * 0.35f;
                    if (score <= bestScore)
                        continue;

                    bestScore = score;
                    driveDirection = candidateDirection;
                    bestObstacleDistance = obstacleDistance;
                    hasRoadAhead = true;
                }

                if (hasRoadAhead)
                {
                    float speedScale = target != null && targetDistance < 38f ? 0.55f : 1f;
                    float obstacleSpeed = bestObstacleDistance >= 10f
                        ? targetSpeed
                        : Mathf.Sqrt(2f * ObstacleBraking *
                                     Mathf.Max(0f, bestObstacleDistance - ObstacleClearance));
                    desiredSpeed = Mathf.Min(targetSpeed * speedScale, obstacleSpeed);
                }
                else
                {
                    desiredSpeed = 0f;
                }
            }

            currentSpeed = Mathf.MoveTowards(currentSpeed, desiredSpeed,
                (desiredSpeed > currentSpeed ? 2f : 10f) * Time.fixedDeltaTime);
            Vector3 planarVelocity = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
            Vector3 desiredVelocity = hasRoadAhead ? driveDirection * currentSpeed : Vector3.zero;
            Vector3 velocityChange = (desiredVelocity - planarVelocity) / Time.fixedDeltaTime;
            float maxAcceleration = desiredSpeed < currentSpeed ? 10f : 5f;
            body.AddForce(Vector3.ClampMagnitude(velocityChange, maxAcceleration),
                ForceMode.Acceleration);

            if (!hasRoadAhead)
            {
                stuckTime += Time.fixedDeltaTime;
                if (stuckTime > 20f)
                    manager.RemoveVehicle(this);
                return;
            }

            stuckTime = 0f;
            Quaternion desiredRotation = Quaternion.LookRotation(driveDirection, Vector3.up);
            if (currentSpeed > 1f)
                body.MoveRotation(Quaternion.RotateTowards(body.rotation, desiredRotation,
                    32f * Time.fixedDeltaTime));
        }

        float FindObstacleDistance(Vector3 position, Vector3 direction)
        {
            Vector3 origin = position + Vector3.up * Mathf.Max(0.7f, localBounds.size.y * 0.55f);
            int hitCount = Physics.SphereCastNonAlloc(origin, 0.65f, direction, ObstacleHits,
                12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            float closest = float.MaxValue;
            for (int i = 0; i < hitCount; i++)
            {
                var collider = ObstacleHits[i].collider;
                if (collider == null || collider.attachedRigidbody == body ||
                    collider.transform == transform || collider.transform.IsChildOf(transform) ||
                    TrafficManager.IsRoadColliderForVehicle(collider))
                    continue;
                closest = Mathf.Min(closest, ObstacleHits[i].distance);
            }

            return closest;
        }

        void OnCollisionEnter(Collision collision)
        {
            if (IsDead || collision == null)
                return;

            var other = collision.collider.GetComponentInParent<Damageable>();
            var otherCar = other as TrafficCar;
            if (otherCar == this || (otherCar != null && GetInstanceID() > otherCar.GetInstanceID()))
                return;

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < 4f)
                return;

            float damage = Mathf.Clamp((impactSpeed - 3.5f) * 5.2f, 0f, 110f);
            if (damage <= 0f)
                return;

            Vector3 point = collision.contactCount > 0
                ? collision.GetContact(0).point
                : transform.position;
            Vector3 direction = collision.relativeVelocity.sqrMagnitude > 0.001f
                ? collision.relativeVelocity.normalized
                : transform.forward;

            TakeDamage(damage, Element.Physical, point, direction,
                otherCar != null ? (GameObject)otherCar.gameObject : collision.gameObject);

            if (other != null && Damageable.IsHostile(team, gameObject, other))
            {
                Vector3 otherDirection = -direction;
                other.TakeDamage(damage, Element.Physical, point, otherDirection, gameObject);
            }
        }

        protected override void Die(Element element, Vector3 point, Vector3 direction, GameObject source)
        {
            Vector3 center = Center;
            VfxSystem.Explosion(center, 4.5f, CombatMaterials.ColEnemy);
            ExplosionSystem.Explode(center, 5f, 70f, 9f, team, Element.Fire, gameObject);
            CameraShake.ShakeAt(center, 5f, 0.35f);

            CombatRig sourceRig = source != null ? source.GetComponentInParent<CombatRig>() : null;
            if (sourceRig != null && sourceRig.combatTeam == Team.Player)
            {
                CombatStats.Kills++;
                CombatStats.EnemyKills++;
            }

            if (manager != null)
                manager.VehicleDestroyed(this);

            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
            foreach (var collider in GetComponentsInChildren<Collider>(true))
                collider.enabled = false;

            Debug.Log("[ECDS] Rival destruido: " + displayName + " | rivales restantes=" +
                      (TrafficManager.Active != null ? TrafficManager.Active.AliveRivals : 0));
            Destroy(gameObject, 0.8f);
        }
    }
}
