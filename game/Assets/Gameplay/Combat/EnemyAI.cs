using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    public enum EnemyMode { Turret, Drone }

    /// <summary>
    /// Enemigo/torreta procedural: objetivo dañable, apunta y dispara
    /// proyectiles enemigos (interceptables por el jugador). Los drones
    /// orbitan lentamente alrededor del vehículo.
    /// </summary>
    public class EnemyTurret : Damageable
    {
        public EnemyMode mode;
        public Damageable target;
        public float fireInterval = 2.2f;
        public float range = 88f;
        public float boltSpeed = 46f;
        public float rocketEvery = 4;

        Transform head;
        Transform muzzleL, muzzleR;
        Rigidbody physicsBody;
        Material bodyMat, glowMat, darkMat;
        Vector3 headBasePos;
        float fireTimer;
        float recoilVel, recoilOffset;
        float orbitAngle;
        int shotCount;
        float flashTimer;
        float baseY;
        float groundTimer;
        float spinAngle;

        static WeaponDef s_boltDef;
        static WeaponDef s_rocketDef;

        public static EnemyTurret Create(Transform parent, Vector3 pos, Quaternion rot, EnemyMode mode,
                                         CombatRig rig, int index)
        {
            var root = new GameObject(mode == EnemyMode.Turret ? "EnemyTurret_" + index : "EnemyDrone_" + index);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = rot;
            var physicsBody = root.AddComponent<Rigidbody>();
            physicsBody.isKinematic = true;
            physicsBody.useGravity = false;
            physicsBody.interpolation = RigidbodyInterpolation.Interpolate;

            var e = root.AddComponent<EnemyTurret>();
            e.physicsBody = physicsBody;
            e.mode = mode;
            e.target = rig != null ? rig.health : null;
            e.team = Team.Enemy;
            e.displayName = mode == EnemyMode.Turret ? "Torreta enemiga" : "Dron enemigo";
            e.maxHealth = mode == EnemyMode.Turret ? 190f : 120f;
            e.health = e.maxHealth;
            e.healthRegen = mode == EnemyMode.Turret ? 1.5f : 0f;
            e.fireInterval = mode == EnemyMode.Turret ? UnityEngine.Random.Range(1.9f, 2.7f)
                                                      : UnityEngine.Random.Range(1.3f, 1.9f);
            e.range = mode == EnemyMode.Turret ? 92f : 75f;
            e.boltSpeed = mode == EnemyMode.Turret ? 48f : 42f;
            e.baseY = pos.y;
            e.orbitAngle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            e.fireTimer = UnityEngine.Random.Range(0.8f, 2.4f);
            e.Build();
            return e;
        }

        void Build()
        {
            bodyMat = CombatMaterials.Solid("enemy_body", new Color(0.16f, 0.17f, 0.2f), new Color(0.25f, 0.05f, 0.05f), 0.25f, 0.7f);
            darkMat = CombatMaterials.Solid("enemy_dark", new Color(0.06f, 0.06f, 0.07f), Color.black, 0f, 0.5f);
            glowMat = CombatMaterials.Solid("enemy_glow", new Color(0.95f, 0.16f, 0.14f), CombatMaterials.ColEnemy, 3.2f, 1.2f);

            if (mode == EnemyMode.Turret)
            {
                // Base y pedestal.
                ProcMesh.Physical(transform, PrimitiveType.Cylinder, "Base",
                    new Vector3(0f, 0.22f, 0f), new Vector3(1.55f, 0.22f, 1.55f), Quaternion.identity, darkMat);
                ProcMesh.Visual(transform, PrimitiveType.Cylinder, "BaseGlow",
                    new Vector3(0f, 0.47f, 0f), new Vector3(1.45f, 0.04f, 1.45f), Quaternion.identity, glowMat);
                ProcMesh.Physical(transform, PrimitiveType.Cube, "Pillar",
                    new Vector3(0f, 0.95f, 0f), new Vector3(0.85f, 1.0f, 0.85f), Quaternion.identity, bodyMat);
                ProcMesh.Visual(transform, PrimitiveType.Cube, "PillarTrim",
                    new Vector3(0f, 1.1f, 0.44f), new Vector3(0.6f, 0.18f, 0.06f), Quaternion.identity, glowMat);

                var headGo = new GameObject("Head");
                headGo.transform.SetParent(transform, false);
                headGo.transform.localPosition = new Vector3(0f, 1.75f, 0f);
                head = headGo.transform;
                headBasePos = head.localPosition;

                ProcMesh.Physical(head, PrimitiveType.Sphere, "HeadBody",
                    Vector3.zero, new Vector3(1.15f, 0.85f, 1.15f), Quaternion.identity, bodyMat);
                ProcMesh.Visual(head, PrimitiveType.Sphere, "Eye",
                    new Vector3(0f, 0.05f, 0.42f), new Vector3(0.42f, 0.34f, 0.32f), Quaternion.identity, glowMat);
                ProcMesh.Visual(head, PrimitiveType.Cube, "Visor",
                    new Vector3(0f, 0.16f, 0.46f), new Vector3(0.78f, 0.08f, 0.12f), Quaternion.identity, darkMat);
                // Cañones gemelos.
                ProcMesh.Physical(head, PrimitiveType.Cylinder, "BarrelL",
                    new Vector3(-0.22f, -0.08f, 0.92f), new Vector3(0.15f, 0.52f, 0.15f), Quaternion.Euler(90f, 0f, 0f), darkMat);
                ProcMesh.Physical(head, PrimitiveType.Cylinder, "BarrelR",
                    new Vector3(0.22f, -0.08f, 0.92f), new Vector3(0.15f, 0.52f, 0.15f), Quaternion.Euler(90f, 0f, 0f), darkMat);
                ProcMesh.Visual(head, PrimitiveType.Cylinder, "GlowL",
                    new Vector3(-0.22f, -0.08f, 1.42f), new Vector3(0.11f, 0.05f, 0.11f), Quaternion.Euler(90f, 0f, 0f), glowMat);
                ProcMesh.Visual(head, PrimitiveType.Cylinder, "GlowR",
                    new Vector3(0.22f, -0.08f, 1.42f), new Vector3(0.11f, 0.05f, 0.11f), Quaternion.Euler(90f, 0f, 0f), glowMat);
                muzzleL = FindOrCreate("MuzzleL", head, new Vector3(-0.22f, -0.08f, 1.5f));
                muzzleR = FindOrCreate("MuzzleR", head, new Vector3(0.22f, -0.08f, 1.5f));
            }
            else
            {
                ProcMesh.Physical(transform, PrimitiveType.Sphere, "DroneBody",
                    Vector3.zero, new Vector3(1.35f, 0.85f, 1.35f), Quaternion.identity, bodyMat);
                ProcMesh.Visual(transform, PrimitiveType.Sphere, "DroneEye",
                    new Vector3(0f, 0f, 0.58f), new Vector3(0.52f, 0.36f, 0.36f), Quaternion.identity, glowMat);
                ProcMesh.Physical(transform, PrimitiveType.Cube, "WingL",
                    new Vector3(-0.95f, 0f, 0f), new Vector3(0.85f, 0.12f, 0.55f), Quaternion.Euler(0f, 0f, 14f), darkMat);
                ProcMesh.Physical(transform, PrimitiveType.Cube, "WingR",
                    new Vector3(0.95f, 0f, 0f), new Vector3(0.85f, 0.12f, 0.55f), Quaternion.Euler(0f, 0f, -14f), darkMat);
                ProcMesh.Physical(transform, PrimitiveType.Cube, "FinTop",
                    new Vector3(0f, 0.55f, -0.2f), new Vector3(0.1f, 0.55f, 0.8f), Quaternion.Euler(-18f, 0f, 0f), bodyMat);
                ProcMesh.Physical(transform, PrimitiveType.Cylinder, "GunL",
                    new Vector3(-0.38f, -0.28f, 0.55f), new Vector3(0.16f, 0.46f, 0.16f), Quaternion.Euler(90f, 0f, 0f), darkMat);
                ProcMesh.Physical(transform, PrimitiveType.Cylinder, "GunR",
                    new Vector3(0.38f, -0.28f, 0.55f), new Vector3(0.16f, 0.46f, 0.16f), Quaternion.Euler(90f, 0f, 0f), darkMat);
                ProcMesh.Visual(transform, PrimitiveType.Sphere, "Core",
                    new Vector3(0f, 0f, -0.55f), new Vector3(0.34f, 0.34f, 0.34f), Quaternion.identity, glowMat);
                muzzleL = FindOrCreate("MuzzleL", transform, new Vector3(-0.38f, -0.28f, 1.15f));
                muzzleR = FindOrCreate("MuzzleR", transform, new Vector3(0.38f, -0.28f, 1.15f));
                head = transform;
                headBasePos = Vector3.zero;
            }
        }

        static Transform FindOrCreate(string name, Transform parent, Vector3 localPos)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing;
            var go = new GameObject(name);
            go.layer = ProcMesh.VisualLayer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        static WeaponDef BoltDef
        {
            get
            {
                if (s_boltDef == null)
                    s_boltDef = new WeaponDef
                    {
                        id = "enemy_bolt", displayName = "Descarga enemiga", element = Element.Enemy,
                        kind = ProjectileKind.EnemyBolt, damage = 13f, fireInterval = 2f,
                        projectileSpeed = 46f, projectileRadius = 0.17f, range = 90f,
                        projectileLifetime = 5f, explosive = false, trailInterval = 0.9f, trailSize = 0.16f
                    };
                return s_boltDef;
            }
        }

        static WeaponDef RocketDef
        {
            get
            {
                if (s_rocketDef == null)
                    s_rocketDef = new WeaponDef
                    {
                        id = "enemy_rocket", displayName = "Cohete enemigo", element = Element.Enemy,
                        kind = ProjectileKind.EnemyRocket, damage = 10f, fireInterval = 2f,
                        projectileSpeed = 30f, projectileRadius = 0.24f, range = 90f,
                        projectileLifetime = 6f, explosive = true, explosionRadius = 4.6f,
                        explosionDamage = 34f, explosionForce = 6f, trailInterval = 0.8f, trailSize = 0.3f
                    };
                return s_rocketDef;
            }
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead) return;

            float dt = Time.deltaTime;
            if (flashTimer > 0f) flashTimer = Mathf.Max(0f, flashTimer - dt);
            fireTimer -= dt;

            if (mode == EnemyMode.Drone)
                UpdateDrone(dt);

            UpdateAim(dt);

            if (target == null || target.IsDead ||
                Vector3.Distance(transform.position, target.Center) > range * 1.25f)
                target = Damageable.FindNearestOpponent(transform.position, team, range * 1.25f, gameObject);
            if (target == null) return;

            Vector3 targetPos = target.Center + Vector3.up * 0.25f;
            float dist = Vector3.Distance(transform.position + Vector3.up * 1.2f, targetPos);
            if (dist > range) return;

            if (fireTimer <= 0f)
            {
                fireTimer = fireInterval * Random.Range(0.85f, 1.15f);
                Shoot(targetPos, dist);
            }
        }

        void UpdateAim(float dt)
        {
            if (target == null) return;
            Vector3 aim = target.Center;
            Vector3 origin = head != null ? head.position : transform.position;
            Vector3 dir = aim - origin;
            if (dir.sqrMagnitude < 0.01f) return;
            Vector3 flat = dir;
            // Límite de cabeceo para torretas.
            if (mode == EnemyMode.Turret)
            {
                Vector3 fwd = new Vector3(dir.x, dir.y * 0.75f, dir.z);
                Quaternion desired = Quaternion.LookRotation(fwd.normalized, Vector3.up);
                head.rotation = Quaternion.Slerp(head.rotation, desired, 1f - Mathf.Exp(-4.5f * dt));
            }
            else
            {
                Quaternion desired = Quaternion.LookRotation(dir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, desired, 1f - Mathf.Exp(-4f * dt));
            }
        }

        void UpdateDrone(float dt)
        {
            if (target == null) return;
            const float orbitRadius = 21f;
            orbitAngle += dt * 0.28f;
            Vector3 center = target.transform.position;
            Vector3 desired = center + new Vector3(Mathf.Cos(orbitAngle) * orbitRadius, 0f, Mathf.Sin(orbitAngle) * orbitRadius);
            groundTimer -= dt;
            if (groundTimer <= 0f)
            {
                groundTimer = 0.5f;
                RaycastHit hit;
                if (Physics.Raycast(desired + Vector3.up * 40f, Vector3.down, out hit, 90f,
                                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    baseY = hit.point.y + 4.2f;
                else
                    baseY = 4.2f;
            }
            float hover = baseY + Mathf.Sin(Time.time * 2.2f + orbitAngle) * 0.45f;
            desired.y = hover;
            Vector3 nextPosition = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-1.4f * dt));
            if (physicsBody != null)
                physicsBody.MovePosition(nextPosition);
            else
                transform.position = nextPosition;
        }

        void Shoot(Vector3 targetPos, float dist)
        {
            Vector3 muzzle = (shotCount % 2 == 0 && muzzleL != null) ? muzzleL.position : (muzzleR != null ? muzzleR.position : transform.position + transform.forward);
            Vector3 muzzleAlt = (shotCount % 2 == 0 && muzzleR != null) ? muzzleR.position : (muzzleL != null ? muzzleL.position : muzzle);
            Vector3 from = (muzzle + muzzleAlt) * 0.5f;
            shotCount++;

            bool useRocket = rocketEvery > 0 && shotCount % Mathf.RoundToInt(rocketEvery) == 0 && mode == EnemyMode.Turret;
            var def = useRocket ? RocketDef : BoltDef;
            float speed = def.projectileSpeed;
            Vector3 targetVel = Vector3.zero;
            Rigidbody targetBody = target != null ? target.GetComponentInParent<Rigidbody>() : null;
            if (targetBody != null) targetVel = targetBody.linearVelocity;
            float flight = dist / Mathf.Max(8f, speed);
            Vector3 predicted = targetPos + targetVel * flight * 0.55f;
            Vector3 dir = (predicted - from);
            if (dir.sqrMagnitude < 1f) dir = transform.forward;
            dir.Normalize();

            ProjectileManager.Spawn(def, from, dir, Team.Enemy, gameObject, 1f, speed / 46f);
            VfxSystem.Muzzle(from, dir, CombatMaterials.ColEnemy, useRocket ? 1.6f : 1.0f);
            recoilVel -= useRocket ? 9f : 4.5f;
        }

        protected override void OnDamaged(float amount, Element element, Vector3 point, Vector3 dir, GameObject source)
        {
            flashTimer = Mathf.Min(0.4f, flashTimer + 0.2f);
            if (source != null)
            {
                Damageable attacker = source.GetComponentInParent<Damageable>();
                if (attacker != null && Damageable.IsHostile(team, gameObject, attacker))
                    target = attacker;
            }
        }

        protected override void Die(Element element, Vector3 point, Vector3 dir, GameObject source)
        {
            Vector3 pos = Center;
            CombatStats.Kills++;
            CombatStats.EnemyKills++;
            VfxSystem.Explosion(pos, mode == EnemyMode.Turret ? 4.2f : 3.4f, CombatMaterials.ColEnemy);
            ExplosionSystem.ExplodeDelayed(pos, mode == EnemyMode.Turret ? 4.5f : 3.8f, 42f, 8f,
                                           Team.Neutral, Element.Fire, 0.05f, gameObject);
            Debug.Log("[ECDS] Enemigo destruido: " + displayName + " | bajas=" + CombatStats.Kills);
            Destroy(gameObject, 0.05f);
        }
    }

    /// <summary>Barril explosivo (equipo neutral) que detona en cadena.</summary>
    public class ExplosiveBarrel : Damageable
    {
        public static ExplosiveBarrel Create(Transform parent, Vector3 pos)
        {
            var root = new GameObject("ExplosiveBarrel");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            var barrel = root.AddComponent<ExplosiveBarrel>();
            barrel.team = Team.Neutral;
            barrel.displayName = "Barril explosivo";
            barrel.maxHealth = 35f;
            barrel.health = barrel.maxHealth;
            barrel.Build();
            return barrel;
        }

        void Build()
        {
            var red = CombatMaterials.Solid("barrel_red", new Color(0.65f, 0.12f, 0.08f), Color.black, 0f, 0.5f);
            var dark = CombatMaterials.Solid("barrel_dark", new Color(0.1f, 0.1f, 0.11f), Color.black, 0f, 0.4f);
            var glow = CombatMaterials.Solid("barrel_glow", new Color(1f, 0.55f, 0.12f), CombatMaterials.ColFire, 2.6f, 1f);
            ProcMesh.Physical(transform, PrimitiveType.Cylinder, "Drum",
                new Vector3(0f, 0.6f, 0f), new Vector3(0.66f, 0.6f, 0.66f), Quaternion.identity, red);
            ProcMesh.Visual(transform, PrimitiveType.Cylinder, "BandA",
                new Vector3(0f, 0.38f, 0f), new Vector3(0.70f, 0.06f, 0.70f), Quaternion.identity, dark);
            ProcMesh.Visual(transform, PrimitiveType.Cylinder, "BandB",
                new Vector3(0f, 0.86f, 0f), new Vector3(0.70f, 0.06f, 0.70f), Quaternion.identity, dark);
            ProcMesh.Visual(transform, PrimitiveType.Cylinder, "Core",
                new Vector3(0f, 0.6f, 0f), new Vector3(0.5f, 0.16f, 0.5f), Quaternion.identity, glow);
            ProcMesh.Visual(transform, PrimitiveType.Cube, "Mark",
                new Vector3(0f, 0.62f, 0.34f), new Vector3(0.22f, 0.22f, 0.04f), Quaternion.Euler(0f, 0f, 45f), glow);
        }

        protected override void Die(Element element, Vector3 point, Vector3 dir, GameObject source)
        {
            Vector3 pos = transform.position + Vector3.up * 0.6f;
            VfxSystem.Explosion(pos, 5.2f, CombatMaterials.ColFire);
            ExplosionSystem.ExplodeDelayed(pos, 6.2f, 92f, 15f, Team.Neutral, Element.Fire, 0.06f, gameObject);
            Debug.Log("[ECDS] Barril explosivo detonado");
            Destroy(gameObject, 0.05f);
        }
    }

    /// <summary>
    /// Mantiene una arena de torretas, drones y barriles alrededor del jugador
    /// y los reaparece cuando son destruidos.
    /// </summary>
    public class EnemyManager : MonoBehaviour
    {
        public CombatRig rig;
        public int targetTurrets = 5;
        public int targetDrones = 2;
        public int targetBarrels = 6;
        readonly List<Damageable> tracked = new List<Damageable>();
        readonly List<Collider> rooftops = new List<Collider>();
        readonly List<Collider> namedRooftops = new List<Collider>();
        Transform enemyRoot;
        Transform barrelRoot;
        float respawnTimer;
        int spawnCounter;
        bool seeded;

        public int AliveEnemies { get { return CountAlive(false); } }
        public int AliveBarrels { get { return CountAlive(true); } }
        public int AliveTotal { get { return tracked.Count; } }

        public void Configure(CombatRig owner, int turrets, int drones, int barrels)
        {
            rig = owner;
            targetTurrets = Mathf.Max(0, turrets);
            targetDrones = Mathf.Max(0, drones);
            targetBarrels = Mathf.Max(0, barrels);
            enemyRoot = new GameObject("ECDS_Enemies").transform;
            barrelRoot = new GameObject("ECDS_Barrels").transform;
            CollectRooftops();
            seeded = false;
            Seed(true);
        }

        void CollectRooftops()
        {
            rooftops.Clear();
            namedRooftops.Clear();
            Collider[] colliders = FindObjectsByType<Collider>(FindObjectsSortMode.None);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (collider == null || !collider.enabled ||
                    collider.GetComponentInParent<Damageable>() != null ||
                    TrafficManager.IsRoadColliderForVehicle(collider))
                    continue;

                Bounds bounds = collider.bounds;
                if (bounds.size.y < 8f || bounds.size.x < 5f || bounds.size.z < 5f ||
                    bounds.size.x * bounds.size.z < 40f)
                    continue;
                rooftops.Add(collider);
                if (HasBuildingName(collider.transform))
                    namedRooftops.Add(collider);
            }
            Debug.Log("[ECDS] Superficies elevadas para torretas: " + rooftops.Count +
                      " (" + namedRooftops.Count + " identificadas como edificios).");
        }

        static bool HasBuildingName(Transform item)
        {
            for (Transform current = item; current != null; current = current.parent)
            {
                string name = current.name;
                if (name.IndexOf("building", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("tower", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("skyscraper", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("apartment", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("office", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("edificio", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        int CountAlive(bool barrels)
        {
            int c = 0;
            for (int i = 0; i < tracked.Count; i++)
            {
                var d = tracked[i];
                if (d == null || d.IsDead) continue;
                bool isBarrel = d is ExplosiveBarrel;
                if (isBarrel == barrels) c++;
            }
            return c;
        }

        void Seed(bool initial)
        {
            if (!initial && rig == null) return;
            Vector3 center = rig != null ? rig.transform.position : transform.position;
            int needTurrets = targetTurrets - CountMode(EnemyMode.Turret);
            int needDrones = targetDrones - CountMode(EnemyMode.Drone);
            for (int i = 0; i < needTurrets; i++) SpawnEnemy(EnemyMode.Turret, center, i);
            for (int i = 0; i < needDrones; i++) SpawnEnemy(EnemyMode.Drone, center, i + 20);
            int needBarrels = targetBarrels - CountAlive(true);
            for (int i = 0; i < needBarrels; i++) SpawnBarrel(center, i);
            if (initial)
                Debug.Log("[ECDS] Arena de combate: torretas=" + CountMode(EnemyMode.Turret) +
                          " drones=" + CountMode(EnemyMode.Drone) + " barriles=" + CountAlive(true));
        }

        int CountMode(EnemyMode mode)
        {
            int c = 0;
            for (int i = 0; i < tracked.Count; i++)
            {
                var e = tracked[i] as EnemyTurret;
                if (e == null || e.IsDead) continue;
                if (e.mode == mode) c++;
            }
            return c;
        }

        bool FindSpot(Vector3 center, float minR, float maxR, out Vector3 pos)
        {
            for (int attempt = 0; attempt < 14; attempt++)
            {
                float ang = (spawnCounter * 1.37f + attempt * 0.83f + Random.value) * Mathf.PI * 2f;
                float r = UnityEngine.Random.Range(minR, maxR);
                Vector3 guess = center + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                RaycastHit hit;
                if (!Physics.Raycast(guess + Vector3.up * 35f, Vector3.down, out hit, 80f,
                                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;
                if (hit.collider == null) continue;
                if (hit.collider.GetComponentInParent<Damageable>() != null) continue;
                if (hit.collider.GetComponentInParent<ArcadeCarController>() != null) continue;
                if (hit.normal.y < 0.65f) continue;
                // Evitar el interior de edificios (chequeo de cápsula libre).
                if (Physics.CheckCapsule(hit.point + Vector3.up * 1.2f, hit.point + Vector3.up * 3.2f, 0.65f,
                                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;
                pos = hit.point;
                spawnCounter++;
                return true;
            }
            pos = center + new Vector3(0f, 0.2f, 14f);
            spawnCounter++;
            return false;
        }

        void SpawnEnemy(EnemyMode mode, Vector3 center, int idx)
        {
            Vector3 pos = center;
            bool rooftop = mode == EnemyMode.Turret && FindRooftopSpot(out pos);
            bool ok = rooftop || FindSpot(center,
                mode == EnemyMode.Turret ? 20f : 16f,
                mode == EnemyMode.Turret ? 42f : 34f, out pos);
            if (mode == EnemyMode.Drone)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                pos = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * Random.Range(16f, 28f);
                pos.y = center.y + 4.5f;
            }
            var e = EnemyTurret.Create(enemyRoot, pos, Quaternion.identity, mode, rig, idx);
            tracked.Add(e);
            if (mode == EnemyMode.Turret)
            {
                if (rooftop)
                    Debug.Log("[ECDS] Torreta colocada en edificio: " + e.name + " " + pos.ToString("F0"));
                else if (!ok)
                    Debug.LogWarning("[ECDS] No se encontró una azotea válida para la torreta: " + pos);
            }
        }

        bool FindRooftopSpot(out Vector3 position)
        {
            List<Collider> candidates = namedRooftops.Count > 0 ? namedRooftops : rooftops;
            for (int attempt = 0; attempt < 80 && candidates.Count > 0; attempt++)
            {
                Collider candidate = candidates[Random.Range(0, candidates.Count)];
                if (candidate == null || !candidate.enabled)
                    continue;

                Bounds bounds = candidate.bounds;
                float marginX = Mathf.Min(1.5f, bounds.extents.x * 0.2f);
                float marginZ = Mathf.Min(1.5f, bounds.extents.z * 0.2f);
                float x = Random.Range(bounds.min.x + marginX, bounds.max.x - marginX);
                float z = Random.Range(bounds.min.z + marginZ, bounds.max.z - marginZ);
                Vector3 origin = new Vector3(x, bounds.max.y + 2f, z);
                RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down,
                    Mathf.Max(8f, bounds.size.y + 6f), Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                for (int i = 0; i < hits.Length; i++)
                {
                    if (hits[i].collider != candidate || hits[i].normal.y < 0.72f ||
                        hits[i].point.y < bounds.max.y - Mathf.Max(0.8f, bounds.size.y * 0.04f))
                        continue;

                    bool occupied = false;
                    for (int j = 0; j < tracked.Count; j++)
                    {
                        EnemyTurret existing = tracked[j] as EnemyTurret;
                        if (existing != null && !existing.IsDead &&
                            (existing.transform.position - hits[i].point).sqrMagnitude < 24f * 24f)
                        {
                            occupied = true;
                            break;
                        }
                    }
                    if (occupied) continue;

                    position = hits[i].point + Vector3.up * 0.08f;
                    return true;
                }
            }

            position = Vector3.zero;
            return false;
        }

        void SpawnBarrel(Vector3 center, int idx)
        {
            Vector3 pos;
            if (!FindSpot(center, 8f, 24f, out pos)) return;
            var b = ExplosiveBarrel.Create(barrelRoot, pos);
            tracked.Add(b);
        }

        void Update()
        {
            if (rig == null) return;
            respawnTimer -= Time.deltaTime;
            if (respawnTimer > 0f) return;
            respawnTimer = 1.5f;
            if (CountMode(EnemyMode.Turret) < targetTurrets ||
                CountMode(EnemyMode.Drone) < targetDrones ||
                CountAlive(true) < targetBarrels)
            {
                // Purgar referencias destruidas antes de reponer.
                for (int i = tracked.Count - 1; i >= 0; i--)
                    if (tracked[i] == null) tracked.RemoveAt(i);
                Seed(false);
            }
        }

        void OnDestroy()
        {
            if (enemyRoot != null) Destroy(enemyRoot.gameObject);
            if (barrelRoot != null) Destroy(barrelRoot.gameObject);
        }
    }
}
