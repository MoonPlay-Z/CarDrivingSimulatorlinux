using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Prepara la física de un coche instanciado desde los bundles. Los prefabs
    /// originales no siempre traen colliders utilizables (algunos dependen de
    /// MonoBehaviour/EVP que no existe), y sin collider el coche atraviesa el
    /// suelo y cae del mundo. Aquí se garantiza Rigidbody + collider ajustado a
    /// la carrocería, y se evita que el coche aparezca dentro de una estructura.
    /// </summary>
    public static class CarSetup
    {
        /// <summary>Asegura Rigidbody y una colisión de carrocería ajustada al coche.</summary>
        public static void EnsurePhysics(GameObject car)
        {
            if (car == null) return;

            NormalizeScale(car);

            var rb = car.GetComponent<Rigidbody>();
            if (rb == null) rb = car.AddComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.maxDepenetrationVelocity = 4f;

            bool hasRootBodyBox = false;
            foreach (var c in car.GetComponents<Collider>())
            {
                if (c is BoxCollider && c.enabled && !c.isTrigger)
                {
                    hasRootBodyBox = true;
                    break;
                }
            }
            if (hasRootBodyBox) return;

            Bounds b;
            if (!LocalBounds(car, out b))
                b = new Bounds(new Vector3(0f, 0.62f, 0f), new Vector3(1.9f, 1.3f, 4.4f));

            var box = car.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = new Vector3(
                Mathf.Max(1.45f, b.size.x * 0.96f),
                Mathf.Max(0.9f, b.size.y * 0.9f),
                Mathf.Max(2.9f, b.size.z * 0.98f));
            Debug.Log("[ECDS] CarSetup: BoxCollider de carrocería " + box.size +
                      " centro " + box.center);
        }

        /// <summary>Busca un punto con suelo y espacio libre sin elevar el coche sobre estructuras.</summary>
        public static bool EnsureClearSpawn(GameObject car, float groundY)
        {
            if (car == null) return false;
            var box = car.GetComponent<BoxCollider>();
            if (box == null || !LocalBounds(car, out Bounds localBounds))
                return false;

            Transform root = car.transform;
            Vector3 originalPosition = root.position;
            Quaternion originalRotation = root.rotation;
            Vector3 scale = root.lossyScale;
            float groundOffset = -localBounds.min.y * Mathf.Abs(scale.y);

            for (int ring = 0; ring <= 10; ring++)
            {
                float radius = ring * 1.5f;
                int steps = ring == 0 ? 1 : 8;
                for (int step = 0; step < steps; step++)
                {
                    float angle = step * Mathf.PI * 0.25f;
                    Vector3 candidate = originalPosition + new Vector3(
                        Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                    if (!TryFindGround(candidate, groundY, root, out Vector3 groundPoint,
                            out Collider groundCollider))
                        continue;

                    root.SetPositionAndRotation(
                        new Vector3(candidate.x, groundPoint.y + groundOffset + 0.04f, candidate.z),
                        originalRotation);
                    Physics.SyncTransforms();

                    Vector3 halfExtents = Vector3.Scale(box.size,
                        new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))) * 0.48f;
                    Vector3 center = box.transform.TransformPoint(box.center);
                    Collider[] overlaps = Physics.OverlapBox(center, halfExtents, box.transform.rotation,
                        ~0, QueryTriggerInteraction.Ignore);
                    bool blocked = false;
                    foreach (var overlap in overlaps)
                    {
                        if (overlap == null || overlap == groundCollider ||
                            overlap.transform == root || overlap.transform.IsChildOf(root))
                            continue;
                        blocked = true;
                        break;
                    }

                    if (!blocked)
                        return true;
                }
            }

            root.SetPositionAndRotation(originalPosition, originalRotation);
            Debug.LogError("[ECDS] No se encontró un punto de aparición despejado para " + car.name + ".");
            return false;
        }

        static bool TryFindGround(Vector3 candidate, float referenceY, Transform car,
                                  out Vector3 point, out Collider surface)
        {
            point = Vector3.zero;
            surface = null;
            RaycastHit[] hits = Physics.RaycastAll(
                new Vector3(candidate.x, referenceY + 25f, candidate.z), Vector3.down, 55f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float closestDistance = float.MaxValue;
            foreach (var hit in hits)
            {
                if (hit.collider == null || hit.normal.y < 0.65f ||
                    hit.collider.transform == car || hit.collider.transform.IsChildOf(car) ||
                    Mathf.Abs(hit.point.y - referenceY) > 4f || hit.distance >= closestDistance)
                    continue;

                closestDistance = hit.distance;
                point = hit.point;
                surface = hit.collider;
            }
            return surface != null;
        }

        public static float NormalizeScale(GameObject car, float targetLength = 4.5f)
        {
            if (car == null || !LocalBounds(car, out Bounds bounds))
                return 1f;

            float worldLength = bounds.size.z * Mathf.Abs(car.transform.lossyScale.z);
            if (worldLength < 0.1f || targetLength <= 0f)
                return 1f;

            float scaleFactor = Mathf.Clamp(targetLength / worldLength, 0.4f, 2.5f);
            if (Mathf.Abs(scaleFactor - 1f) < 0.02f)
                return 1f;

            car.transform.localScale *= scaleFactor;
            Debug.Log("[ECDS] Escala normalizada: " + car.name + " " +
                      worldLength.ToString("F2") + "m -> " +
                      (worldLength * scaleFactor).ToString("F2") + "m");
            return scaleFactor;
        }

        static bool LocalBounds(GameObject car, out Bounds local)
        {
            local = new Bounds(Vector3.zero, Vector3.zero);
            bool any = false;
            var t = car.transform;
            foreach (var r in car.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.GetComponent<Projector>() != null) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                Bounds source = r.localBounds;
                if (source.size.sqrMagnitude < 0.0001f) continue;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = new Vector3(
                        (i & 1) == 0 ? source.min.x : source.max.x,
                        (i & 2) == 0 ? source.min.y : source.max.y,
                        (i & 4) == 0 ? source.min.z : source.max.z);
                    Vector3 point = t.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!any)
                    {
                        local = new Bounds(point, Vector3.zero);
                        any = true;
                    }
                    else
                    {
                        local.Encapsulate(point);
                    }
                }
            }
            return any;
        }
    }
}
