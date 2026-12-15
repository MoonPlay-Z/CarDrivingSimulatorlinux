using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Cámara de persecución y vistas alternativas (capó, parachoques e interior).
    /// Calcula los offsets a partir de las cotas reales del coche para evitar que
    /// la cámara quede dentro de la carrocería o del habitáculo.
    /// </summary>
    public class FollowCamera : MonoBehaviour
    {
        public static FollowCamera Instance { get; private set; }

        public Transform target;
        public Vector3 offset = new Vector3(0f, 2.1f, -5.6f);
        public float lookAhead = 6f;
        public float height = 1.1f;
        public float positionSmooth = 0.12f;
        public float rotationSmooth = 8f;
        public float fovBase = 62f;
        public float fovSpeed = 12f;
        public bool aimZoom;

        Camera cam;
        Vector3 velocity;
        float trauma;
        float shakeSeed;
        float aimBlend;
        int viewMode;
        int argViewMode = -1;
        bool modeApplied;

        // Cotas locales del coche (sin armas, escudos ni geometría procedural).
        Transform boundsTarget;
        bool hasBounds;
        Bounds localBounds;
        bool hasAuthoredInteriorCamera;
        Quaternion interiorCameraRotation = Quaternion.identity;

        public int CurrentViewMode { get { return viewMode; } }

        public string ModeLabel
        {
            get
            {
                switch (viewMode)
                {
                    case 1: return "Capó";
                    case 2: return "Parachoques";
                    case 3: return "Volante";
                    default: return "Persecución";
                }
            }
        }

        void Awake()
        {
            Instance = this;
            shakeSeed = Random.value * 100f;
            cam = GetComponent<Camera>();
            if (cam == null) cam = gameObject.AddComponent<Camera>();
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-cammode")
                {
                    int parsed;
                    if (int.TryParse(args[i + 1], out parsed))
                        argViewMode = ((parsed % 4) + 4) % 4;
                }
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Añade trauma (0..1) a la sacudida; decae con el tiempo.</summary>
        public void AddTrauma(float amount)
        {
            trauma = Mathf.Clamp01(trauma + Mathf.Max(0f, amount));
        }

        /// <summary>Recalcula las cotas del coche (llamar tras instanciar/reemplazar el prefab).</summary>
        public void RefreshBounds()
        {
            hasBounds = false;
            boundsTarget = null;
            modeApplied = false;
            EnsureBounds();
        }

        void EnsureBounds()
        {
            if (hasBounds && boundsTarget == target) return;
            boundsTarget = target;
            hasBounds = false;
            if (target == null) return;

            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            bool any = false;
            Bounds b = new Bounds();
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                // Solo malla del cuerpo: partículas, trails, proyectores y VFX procedurales
                // pueden tener bounds enormes o centrados en el origen del mundo.
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (r.gameObject.layer == ProcMesh.VisualLayer) continue;
                string n = r.gameObject.name.ToLowerInvariant();
                if (n.Contains("shadow") || n.Contains("weapon") || n.Contains("shield") ||
                    n.Contains("watersplash") || n.Contains("waterwake") ||
                    n.Contains("muzzle") || n.Contains("fx") || n.Contains("vfx")) continue;
                Bounds rb = r.bounds;
                if (rb.size.sqrMagnitude < 0.0001f) continue;
                if (rb.size.x > 6f || rb.size.y > 5f || rb.size.z > 10f) continue;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = new Vector3(
                        (c & 1) == 0 ? rb.min.x : rb.max.x,
                        (c & 2) == 0 ? rb.min.y : rb.max.y,
                        (c & 4) == 0 ? rb.min.z : rb.max.z);
                    Vector3 lp = target.InverseTransformPoint(corner);
                    if (!any)
                    {
                        b = new Bounds(lp, Vector3.zero);
                        any = true;
                    }
                    else b.Encapsulate(lp);
                }
            }
            if (any)
            {
                localBounds = b;
                hasBounds = true;
            }
        }

        void GetCarMetrics(out float minY, out float maxY, out float centerZ,
                            out float sizeZ, out float sizeX, out float frontZ)
        {
            if (hasBounds)
            {
                minY = localBounds.min.y;
                maxY = localBounds.max.y;
                centerZ = localBounds.center.z;
                sizeZ = Mathf.Clamp(localBounds.size.z, 3.2f, 6.5f);
                sizeX = Mathf.Clamp(localBounds.size.x, 1.5f, 2.8f);
                // Si el origen no está centrado, usamos el centro real de la caja.
                float spanY = Mathf.Clamp(maxY - minY, 1.0f, 2.6f);
                if (maxY > 2.8f) maxY = minY + spanY;
                if (maxY - minY < 0.9f) maxY = minY + 1.35f;
                frontZ = centerZ + sizeZ * 0.5f;
            }
            else
            {
                minY = 0f; maxY = 1.45f; centerZ = 0f; sizeZ = 4.4f; sizeX = 1.8f; frontZ = 2.2f;
            }
        }

        public void SetViewMode(int mode)
        {
            viewMode = ((mode % 4) + 4) % 4;
            ApplyModeOffsets();
            SnapBehind();
            modeApplied = true;
        }

        void ApplyModeOffsets()
        {
            EnsureBounds();
            float minY, maxY, centerZ, sizeZ, sizeX, frontZ;
            GetCarMetrics(out minY, out maxY, out centerZ, out sizeZ, out sizeX, out frontZ);
            hasAuthoredInteriorCamera = false;
            float nearClip = 0.2f;

            switch (viewMode)
            {
                case 1:
                    // Capó: cámara sobre el morro, por delante del parabrisas;
                    // deja ver una franja del capó para dar referencia de altura.
                    offset = new Vector3(0f,
                        maxY - 0.11f,
                        frontZ - sizeZ * 0.21f);
                    lookAhead = 13f;
                    height = Mathf.Lerp(minY, maxY, 0.72f);
                    fovBase = 68f;
                    nearClip = 0.08f;
                    break;
                case 2:
                    // Parachoques: delante del paragolpes, mirando la carretera.
                    offset = new Vector3(0f,
                        Mathf.Lerp(minY, maxY, 0.42f),
                        frontZ + 0.36f);
                    lookAhead = 16f;
                    height = Mathf.Lerp(minY, maxY, 0.46f);
                    fovBase = 72f;
                    nearClip = 0.10f;
                    break;
                case 3:
                    Transform interiorCamera = target != null
                        ? target.Find("Cameras/New_Interior_Cam")
                        : null;
                    if (interiorCamera != null)
                    {
                        offset = target.InverseTransformPoint(interiorCamera.position) +
                                 new Vector3(0f, -0.025f, -sizeZ * 0.05f);
                        interiorCameraRotation = Quaternion.Inverse(target.rotation) *
                                                 interiorCamera.rotation;
                        hasAuthoredInteriorCamera = true;
                        Camera sourceCamera = interiorCamera.GetComponent<Camera>();
                        if (sourceCamera != null)
                        {
                            sourceCamera.enabled = false;
                            fovBase = sourceCamera.fieldOfView;
                            nearClip = sourceCamera.nearClipPlane;
                        }
                        else
                        {
                            fovBase = 75f;
                            nearClip = 0.1f;
                        }
                    }
                    else
                    {
                        // Prefabs sin cámara interior conservan una vista estimada.
                        offset = new Vector3(-sizeX * 0.185f,
                            Mathf.Lerp(minY, maxY, 0.87f),
                            centerZ + sizeZ * 0.01f);
                        fovBase = 70f;
                        nearClip = 0.05f;
                    }
                    lookAhead = 14f;
                    height = Mathf.Lerp(minY, maxY, 0.78f);
                    break;
                default:
                    // Persecución: detrás del coche y algo por encima del techo.
                    offset = new Vector3(0f,
                        maxY + 0.82f,
                        centerZ - sizeZ * 0.5f - 4.0f);
                    lookAhead = 6f;
                    height = Mathf.Lerp(minY, maxY, 0.62f);
                    fovBase = 62f;
                    nearClip = 0.2f;
                    break;
            }
            if (cam != null) cam.nearClipPlane = nearClip;
        }

        public void SnapBehind()
        {
            if (target == null) return;
            velocity = Vector3.zero;
            transform.position = target.TransformPoint(offset);
            if (viewMode == 3 && hasAuthoredInteriorCamera)
            {
                transform.rotation = target.rotation * interiorCameraRotation;
                return;
            }
            Vector3 lookAt = target.position + target.forward * (lookAhead * 0.4f) + Vector3.up * height;
            Vector3 delta = lookAt - transform.position;
            if (delta.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(delta);
        }

        void CycleMode()
        {
            SetViewMode(viewMode + 1);
        }

        void LateUpdate()
        {
            if (target == null) return;

            if (!modeApplied || boundsTarget != target)
            {
                if (boundsTarget != target) hasBounds = false;
                if (argViewMode >= 0)
                {
                    viewMode = argViewMode;
                    argViewMode = -1;
                }
                ApplyModeOffsets();
                SnapBehind();
                modeApplied = true;
            }

            if (Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.JoystickButton4))
                CycleMode();

            var car = target.GetComponent<ArcadeCarController>();
            float speed01 = car != null ? Mathf.Clamp01(car.SpeedKmh / 160f) : 0f;

            float speedOffset = viewMode == 0 ? speed01 * 0.35f : 0f;
            aimBlend = Mathf.MoveTowards(aimBlend, aimZoom ? 1f : 0f, Time.deltaTime * 6f);
            Vector3 localOffset = offset + Vector3.up * speedOffset;
            // ADS: en persecución pasa a una vista sobre el hombro, más alta y
            // alejada para no quedar pegada al maletero; en el resto de vistas
            // mantiene la posición y solo reduce el FOV.
            Vector3 zoomOffset = offset;
            if (viewMode == 0)
                zoomOffset = new Vector3(0.9f, offset.y + 0.42f, offset.z + 0.95f);
            else if (viewMode == 3)
                zoomOffset = offset + new Vector3(0f, 0.06f, -0.04f);
            Vector3 desired = target.TransformPoint(Vector3.Lerp(localOffset, zoomOffset, aimBlend));
            float ahead = lookAhead * (0.4f + speed01);
            bool onboard = viewMode != 0;
            Vector3 lookAt;
            Quaternion desiredRot;
            if (onboard)
            {
                // Capó, parachoques y volante van rígidos al coche: sin suavizado
                // en espacio de mundo, que a velocidad dejaba la cámara atrás.
                transform.position = desired;
                velocity = Vector3.zero;
                lookAt = target.TransformPoint(new Vector3(0f, height, ahead));
                Vector3 upVec = target.up;
                Vector3 viewDir = lookAt - transform.position;
                desiredRot = viewDir.sqrMagnitude > 0.0001f
                    ? Quaternion.LookRotation(viewDir, upVec)
                    : target.rotation;
                if (viewMode == 3 && hasAuthoredInteriorCamera)
                    desiredRot = target.rotation * interiorCameraRotation;
                transform.rotation = desiredRot;
            }
            else
            {
                transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity,
                                                        positionSmooth + speed01 * 0.04f);
                lookAt = target.position + target.forward * ahead + Vector3.up * height;
                if (aimBlend > 0.001f)
                    lookAt += target.forward * (4f * aimBlend);
                desiredRot = Quaternion.LookRotation(lookAt - transform.position);
                float rotationFactor = 1f - Mathf.Exp(-rotationSmooth * Time.deltaTime);
                transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, rotationFactor);
            }

            // Sacudida por trauma: intensidad = trauma², ruido Perlin en posición y giro.
            if (trauma > 0.0001f)
            {
                float dtShake = Time.unscaledDeltaTime;
                float shake = trauma * trauma * (1f - aimBlend * 0.3f);
                float t = Time.unscaledTime * 28f + shakeSeed;
                Vector3 offsetShake = new Vector3(
                    Mathf.PerlinNoise(t, 0.13f) - 0.5f,
                    Mathf.PerlinNoise(0.47f, t) - 0.5f,
                    Mathf.PerlinNoise(t, 7.31f) - 0.5f) * (shake * 0.75f);
                transform.position += transform.TransformDirection(offsetShake);
                transform.rotation *= Quaternion.Euler(
                    (Mathf.PerlinNoise(t, 3.71f) - 0.5f) * shake * 5f,
                    (Mathf.PerlinNoise(5.17f, t) - 0.5f) * shake * 5f,
                    (Mathf.PerlinNoise(t, 9.43f) - 0.5f) * shake * 6f);
                trauma = Mathf.Max(0f, trauma - dtShake * 1.35f);
            }

            if (cam != null)
            {
                float fovFactor = 1f - Mathf.Exp(-3f * Time.deltaTime);
                float targetFov = fovBase + fovSpeed * speed01;
                targetFov = Mathf.Lerp(targetFov, Mathf.Min(46f, targetFov), aimBlend);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, fovFactor);
            }
        }
    }
}
