using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    public class TrafficManager : MonoBehaviour
    {
        const int InitialVehicles = 6;
        const float RespawnDelay = 8f;
        const float RoadGradeSpacing = 8f;
        const float MaxRoadHeightStep = 1.8f;
        static readonly RaycastHit[] RoadHits = new RaycastHit[48];
        static readonly Vector2Int[] RoadLinkDirections =
        {
            Vector2Int.right, Vector2Int.up
        };
        static readonly Color[] TrafficPaints =
        {
            new Color(0.68f, 0.10f, 0.07f),
            new Color(0.09f, 0.25f, 0.56f),
            new Color(0.48f, 0.50f, 0.52f),
            new Color(0.12f, 0.13f, 0.15f),
            new Color(0.65f, 0.47f, 0.12f),
            new Color(0.16f, 0.39f, 0.22f)
        };
        static bool roadHitBufferWarningLogged;

        public static TrafficManager Active { get; private set; }

        sealed class RoadNode
        {
            public Vector3 point;
            public Collider surface;
            public Vector2Int cell;
            public readonly List<int> links = new List<int>(4);
        }

        readonly List<TrafficCar> vehicles = new List<TrafficCar>();
        readonly Queue<int> respawnQueue = new Queue<int>();
        readonly List<RoadNode> roadNodes = new List<RoadNode>();
        readonly Dictionary<Vector2Int, List<int>> roadCells = new Dictionary<Vector2Int, List<int>>();
        Transform player;
        GameObject[] prefabs;
        GameObject wheelPrefab;
        int nextPrefab;
        int nextVehicleId;
        float respawnAt;
        Bounds roadBounds;
        bool hasRoadBounds;
        bool roadGraphReady;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        bool roadMapVisible;
#endif

        public int AliveRivals
        {
            get
            {
                int alive = 0;
                for (int i = 0; i < vehicles.Count; i++)
                    if (vehicles[i] != null && !vehicles[i].IsDead) alive++;
                return alive;
            }
        }

        public void Configure(Transform playerTransform, GameObject[] trafficPrefabs, GameObject battleWheelPrefab)
        {
            Active = this;
            player = playerTransform;
            prefabs = trafficPrefabs;
            wheelPrefab = battleWheelPrefab;
            if (player == null || prefabs == null || prefabs.Length == 0)
                return;

            CollectRoadBounds();
            StartCoroutine(BuildRoadGraphAndSpawn());
        }

        void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Input.GetKeyDown(KeyCode.F7))
                roadMapVisible = !roadMapVisible;
            if (roadMapVisible)
                DrawRoadGraph();
#endif

            if (!roadGraphReady)
                return;
            if (player == null || prefabs == null || prefabs.Length == 0)
                return;

            for (int i = vehicles.Count - 1; i >= 0; i--)
            {
                var vehicle = vehicles[i];
                if (vehicle == null)
                {
                    vehicles.RemoveAt(i);
                    respawnQueue.Enqueue(nextVehicleId++);
                    if (respawnQueue.Count == 1)
                        respawnAt = Time.time + RespawnDelay;
                }
            }

            if (respawnQueue.Count == 0 || Time.time < respawnAt)
                return;

            int vehicleId = respawnQueue.Dequeue();
            if (TrySpawnVehicle(vehicleId, false))
                respawnAt = Time.time + 1.5f;
            else
            {
                respawnQueue.Enqueue(vehicleId);
                respawnAt = Time.time + 3f;
            }
        }

        IEnumerator BuildRoadGraphAndSpawn()
        {
            roadNodes.Clear();
            roadCells.Clear();

            if (hasRoadBounds)
            {
                float spacing = Mathf.Max(RoadGradeSpacing,
                    Mathf.Sqrt(roadBounds.size.x * roadBounds.size.z / 16000f));
                int columns = Mathf.CeilToInt(roadBounds.size.x / spacing) + 1;
                int rows = Mathf.CeilToInt(roadBounds.size.z / spacing) + 1;
                float rayTop = roadBounds.max.y + 20f;
                float rayLength = Mathf.Max(100f, roadBounds.size.y + 80f);

                for (int z = 0; z < rows; z++)
                {
                    float worldZ = roadBounds.min.z + z * spacing;
                    for (int x = 0; x < columns; x++)
                    {
                        float worldX = roadBounds.min.x + x * spacing;
                        Vector2Int cell = new Vector2Int(x, z);
                        int hitCount = Physics.RaycastNonAlloc(
                            new Vector3(worldX, rayTop, worldZ), Vector3.down,
                            RoadHits, rayLength, Physics.DefaultRaycastLayers,
                            QueryTriggerInteraction.Ignore);

                        for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
                        {
                            RaycastHit hit = RoadHits[hitIndex];
                            if (hit.collider == null || hit.normal.y < 0.65f ||
                                !IsRoadColliderForVehicle(hit.collider))
                                continue;
                            AddRoadNode(cell, hit.point, hit.collider);
                        }

                        if ((x + z * columns) % 512 == 0)
                            yield return null;
                    }
                }

                ConnectRoadGraph();
            }

            roadGraphReady = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            roadMapVisible = HasArg("-roadmap");
#endif

            int edgeCount = 0;
            for (int i = 0; i < roadNodes.Count; i++)
                edgeCount += roadNodes[i].links.Count;
            edgeCount /= 2;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log("[ECDS] Grafo vial: " + roadNodes.Count + " nodos, " +
                      edgeCount + " segmentos y alturas separadas por nivel.");
            if (edgeCount == 0)
                Debug.LogWarning("[ECDS] No se pudo formar una red vial conectada; se usarán puntos de carretera detectados por raycast.");
            if (roadMapVisible)
                Debug.Log("[ECDS] Mapa vial de desarrollo activo; F7 muestra/oculta las rutas.");
#endif

            for (int i = 0; i < InitialVehicles; i++)
            {
                int id = nextVehicleId++;
                if (!TrySpawnVehicle(id, true))
                    respawnQueue.Enqueue(id);
            }
            if (respawnQueue.Count > 0)
                respawnAt = Time.time + 3f;

            Debug.Log("[ECDS] Batalla campal: " + vehicles.Count + "/" + InitialVehicles +
                      " rivales activos.");
            if (vehicles.Count == 0)
                Debug.LogWarning("[ECDS] No se pudo encontrar carretera libre para el tráfico.");
        }

        void AddRoadNode(Vector2Int cell, Vector3 point, Collider surface)
        {
            if (!roadCells.TryGetValue(cell, out List<int> cellNodes))
            {
                cellNodes = new List<int>(2);
                roadCells.Add(cell, cellNodes);
            }

            foreach (int nodeIndex in cellNodes)
                if (Mathf.Abs(roadNodes[nodeIndex].point.y - point.y) < 1f)
                    return;

            int index = roadNodes.Count;
            roadNodes.Add(new RoadNode { point = point, surface = surface, cell = cell });
            cellNodes.Add(index);
        }

        void ConnectRoadGraph()
        {
            for (int i = 0; i < roadNodes.Count; i++)
            {
                RoadNode node = roadNodes[i];
                for (int direction = 0; direction < RoadLinkDirections.Length; direction++)
                {
                    Vector2Int neighborCell = node.cell + RoadLinkDirections[direction];
                    if (!roadCells.TryGetValue(neighborCell, out List<int> candidates))
                        continue;

                    int best = -1;
                    float bestHeightDelta = MaxRoadHeightStep;
                    foreach (int candidate in candidates)
                    {
                        float heightDelta = Mathf.Abs(
                            roadNodes[candidate].point.y - node.point.y);
                        if (heightDelta > bestHeightDelta)
                            continue;
                        best = candidate;
                        bestHeightDelta = heightDelta;
                    }

                    if (best < 0)
                        continue;
                    node.links.Add(best);
                    roadNodes[best].links.Add(i);
                }
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void DrawRoadGraph()
        {
            Color[] levelColors =
            {
                new Color(0.08f, 0.75f, 1f),
                new Color(0.15f, 1f, 0.52f),
                new Color(1f, 0.88f, 0.12f),
                new Color(1f, 0.42f, 0.08f),
                new Color(0.95f, 0.2f, 0.8f),
                new Color(0.55f, 0.35f, 1f)
            };

            for (int i = 0; i < roadNodes.Count; i++)
            {
                RoadNode node = roadNodes[i];
                foreach (int neighborIndex in node.links)
                {
                    if (neighborIndex < i)
                        continue;
                    RoadNode neighbor = roadNodes[neighborIndex];
                    int level = Mathf.RoundToInt((node.point.y + neighbor.point.y) * 0.5f / 2f);
                    int colorIndex = ((level % levelColors.Length) + levelColors.Length) %
                                     levelColors.Length;
                    Debug.DrawLine(node.point + Vector3.up * 0.12f,
                        neighbor.point + Vector3.up * 0.12f, levelColors[colorIndex], 0.1f, false);
                }
            }
        }

        static bool HasArg(string argument)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (args[i] == argument)
                    return true;
            return false;
        }
#endif

        void CollectRoadBounds()
        {
            hasRoadBounds = false;
            Collider[] colliders = FindObjectsByType<Collider>(FindObjectsSortMode.None);
            foreach (var collider in colliders)
            {
                if (collider == null || !collider.enabled || !IsRoadColliderForVehicle(collider))
                    continue;

                Bounds bounds = collider.bounds;
                if (bounds.size.x < 1f && bounds.size.z < 1f)
                    continue;
                if (!hasRoadBounds)
                {
                    roadBounds = bounds;
                    hasRoadBounds = true;
                }
                else
                {
                    roadBounds.Encapsulate(bounds);
                }
            }
        }

        public float BattleSearchDistance
        {
            get
            {
                return hasRoadBounds ? Mathf.Max(180f, roadBounds.size.magnitude) : 500f;
            }
        }

        public bool TryGetRandomRoadPoint(Vector3 awayFrom, out Vector3 point)
        {
            if (roadGraphReady && roadNodes.Count > 0)
            {
                for (int attempt = 0; attempt < 48; attempt++)
                {
                    RoadNode node = roadNodes[Random.Range(0, roadNodes.Count)];
                    if (node.links.Count == 0 || node.surface == null ||
                        (node.point - awayFrom).sqrMagnitude < 35f * 35f)
                        continue;
                    point = node.point;
                    return true;
                }
            }

            if (!hasRoadBounds)
                CollectRoadBounds();

            if (hasRoadBounds)
            {
                for (int attempt = 0; attempt < 36; attempt++)
                {
                    Vector3 candidate = new Vector3(
                        Random.Range(roadBounds.min.x, roadBounds.max.x),
                        player != null ? player.position.y : roadBounds.center.y,
                        Random.Range(roadBounds.min.z, roadBounds.max.z));
                    if ((candidate - awayFrom).sqrMagnitude < 35f * 35f)
                        continue;
                    if (TryGetRoadPoint(candidate, out point))
                        return true;
                }
            }

            point = awayFrom;
            return false;
        }

        public bool TryGetRoadPoint(Vector3 position, out Vector3 point)
        {
            return TryGetRoadPoint(position, out point, out _);
        }

        bool TryGetRoadPoint(Vector3 position, out Vector3 point, out Collider roadSurface)
        {
            Vector3 origin = new Vector3(position.x, position.y + 60f, position.z);
            int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, RoadHits, 120f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hitCount == RoadHits.Length && !roadHitBufferWarningLogged)
            {
                Debug.LogWarning("[ECDS] La consulta de carretera llenó su buffer de impactos.");
                roadHitBufferWarningLogged = true;
            }

            bool found = false;
            float closestHeight = float.MaxValue;
            point = position;
            roadSurface = null;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = RoadHits[i];
                if (hit.collider == null || hit.normal.y < 0.65f ||
                    !IsRoadColliderForVehicle(hit.collider))
                    continue;
                float heightDelta = Mathf.Abs(hit.point.y - position.y);
                if (heightDelta >= closestHeight)
                    continue;

                closestHeight = heightDelta;
                point = hit.point;
                roadSurface = hit.collider;
                found = true;
            }

            return found;
        }

        public static bool IsRoadColliderForVehicle(Collider collider)
        {
            for (Transform current = collider.transform; current != null; current = current.parent)
            {
                string name = current.name;
                if (name.IndexOf("road", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("street", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("asphalt", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("calle", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("pavement", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        bool TrySpawnVehicle(int index, bool initialSpawn)
        {
            if (player == null || prefabs == null || prefabs.Length == 0)
                return false;

            if (!TryFindSpawnPoint(out Vector3 roadPoint))
            {
                Debug.LogWarning("[ECDS] No se encontró una carretera libre para el rival " + index + ".");
                return false;
            }

            Vector3 direction = Random.insideUnitSphere;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) direction = Vector3.forward;
            direction.Normalize();

            GameObject prefab = prefabs[nextPrefab % prefabs.Length];
            Color paint = TrafficPaints[nextPrefab % TrafficPaints.Length];
            nextPrefab++;
            var instance = Instantiate(prefab, roadPoint,
                Quaternion.LookRotation(direction, Vector3.up), transform);
            instance.name = "ECDS_BattleCar_" + index;
            CarSetup.NormalizeScale(instance);
            MaterialFixer.Fix(instance);

            var trafficCar = instance.GetComponent<TrafficCar>();
            if (trafficCar == null)
                trafficCar = instance.AddComponent<TrafficCar>();

            if (!trafficCar.Configure(this, player, roadPoint, direction,
                    Random.Range(10f, 16f), paint, wheelPrefab))
            {
                Destroy(instance);
                return false;
            }

            trafficCar.SetSpawnId(index);
            trafficCar.AttachCombat();
            vehicles.Add(trafficCar);
            Debug.Log("[ECDS] Rival desplegado: " + instance.name + " en " + roadPoint.ToString("F0") +
                      (initialSpawn ? " (mapa)" : " (reaparición)"));
            return true;
        }

        bool TryFindSpawnPoint(out Vector3 bestPoint)
        {
            bestPoint = player.position;
            float bestSeparation = -1f;
            bool found = false;

            if (roadGraphNodesReady())
            {
                int graphAttempts = Mathf.Min(600, roadNodes.Count);
                for (int attempt = 0; attempt < graphAttempts; attempt++)
                {
                    RoadNode node = roadNodes[Random.Range(0, roadNodes.Count)];
                    if (node.links.Count == 0 || node.surface == null ||
                        !HasSpawnClearance(node.point, node.surface))
                        continue;

                    float separation = Vector3.Distance(node.point, player.position);
                    if (separation < 28f)
                        continue;
                    for (int i = 0; i < vehicles.Count; i++)
                    {
                        if (vehicles[i] == null) continue;
                        float vehicleSeparation = Vector3.Distance(
                            node.point, vehicles[i].transform.position);
                        if (vehicleSeparation < 16f)
                        {
                            separation = -1f;
                            break;
                        }
                        separation = Mathf.Min(separation, vehicleSeparation);
                    }
                    if (separation < 0f || separation <= bestSeparation)
                        continue;

                    bestSeparation = separation;
                    bestPoint = node.point;
                    found = true;
                }
                if (found)
                    return true;
            }

            int attempts = hasRoadBounds ? 72 : 30;

            for (int attempt = 0; attempt < attempts; attempt++)
            {
                Vector3 candidate;
                if (hasRoadBounds)
                {
                    candidate = new Vector3(
                        Random.Range(roadBounds.min.x, roadBounds.max.x),
                        player.position.y,
                        Random.Range(roadBounds.min.z, roadBounds.max.z));
                }
                else
                {
                    float angle = Random.value * Mathf.PI * 2f;
                    float distance = Random.Range(55f, 180f);
                    candidate = player.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                }

                if (!TryGetRoadPoint(candidate, out Vector3 roadPoint, out Collider roadSurface) ||
                    !HasSpawnClearance(roadPoint, roadSurface))
                    continue;

                float separation = Vector3.Distance(roadPoint, player.position);
                if (separation < 28f)
                    continue;
                for (int i = 0; i < vehicles.Count; i++)
                {
                    if (vehicles[i] != null)
                    {
                        float vehicleSeparation = Vector3.Distance(
                            roadPoint, vehicles[i].transform.position);
                        if (vehicleSeparation < 16f)
                        {
                            separation = -1f;
                            break;
                        }
                        separation = Mathf.Min(separation, vehicleSeparation);
                    }
                }
                if (separation < 0f)
                    continue;
                if (separation > bestSeparation)
                {
                    bestSeparation = separation;
                    bestPoint = roadPoint;
                    found = true;
                }
            }

            return found;
        }

        bool roadGraphNodesReady()
        {
            return roadGraphReady && roadNodes.Count > 0;
        }

        static bool HasSpawnClearance(Vector3 roadPoint, Collider roadSurface)
        {
            Vector3 center = roadPoint + Vector3.up * 1.2f;
            Vector3 halfExtents = new Vector3(2.4f, 1.1f, 2.4f);
            Collider[] overlaps = Physics.OverlapBox(center, halfExtents, Quaternion.identity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var overlap in overlaps)
            {
                if (overlap == null || overlap == roadSurface)
                    continue;
                if (overlap.bounds.max.y <= roadPoint.y + 0.12f)
                    continue;
                return false;
            }
            return true;
        }

        public void RemoveVehicle(TrafficCar vehicle)
        {
            if (vehicle == null)
                return;
            VehicleDestroyed(vehicle);
            Destroy(vehicle.gameObject);
        }

        public void VehicleDestroyed(TrafficCar vehicle)
        {
            if (!vehicles.Remove(vehicle))
                return;
            bool wasEmpty = respawnQueue.Count == 0;
            respawnQueue.Enqueue(nextVehicleId++);
            if (wasEmpty)
                respawnAt = Time.time + RespawnDelay;
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }
    }
}
