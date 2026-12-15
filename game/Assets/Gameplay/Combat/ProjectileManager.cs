using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>Proyectil simulado por barrido continuo (sin Rigidbody por bala).</summary>
    public class Projectile
    {
        public bool active;
        public WeaponDef def;
        public Team team;
        public GameObject owner;
        public Element element;
        public ProjectileKind kind;

        public Vector3 pos, prevPos, dir, velocity;
        public float speed, radius, damage, age, life;
        public bool explosive;
        public float explosionRadius, explosionDamage, explosionForce;
        public float trailTimer, trailInterval, trailSize;
        public float homingTurn, burn, chill;
        public float gravity;
        public float gravityPull, gravityRadius;
        public bool piercing;
        public HashSet<int> hitIds;
        public float delay;
        public bool delayed;
        public Vector3 targetPos;
        public Color color;
        public float visualScale;
    }

    /// <summary>
    /// Gestiona todos los proyectiles: armas de fuego, magia, cohetes, granadas,
    /// meteoros, orbes gravitatorios y disparos enemigos. Incluye intercepción
    /// entre proyectiles de equipos distintos mediante distancia segmento-segmento.
    /// </summary>
    public class ProjectileManager : MonoBehaviour
    {
        public const int MaxProjectiles = 256;
        static ProjectileManager s_instance;

        public static bool HasInstance { get { return s_instance != null; } }
        public static int ActiveCount { get { return s_instance != null ? s_instance.activeCount : 0; } }

        public static ProjectileManager Instance
        {
            get
            {
                if (s_instance == null)
                {
                    var go = new GameObject("ECDS_ProjectileManager");
                    DontDestroyOnLoad(go);
                    s_instance = go.AddComponent<ProjectileManager>();
                }
                return s_instance;
            }
        }

        readonly Projectile[] pool = new Projectile[MaxProjectiles];
        readonly List<Projectile> active = new List<Projectile>(MaxProjectiles);
        readonly List<Projectile> updateBuffer = new List<Projectile>(MaxProjectiles);
        int activeCount;

        // Visuales reutilizables (pool creciente).
        class Visual
        {
            public GameObject go;
            public Transform tr;
            public MeshRenderer mr;
            public Material mat;
        }
        readonly List<Visual> visuals = new List<Visual>();
        Mesh sphereMesh;
        Texture2D glowTex, flameTex;
        Camera cachedCam;

        void Awake()
        {
            if (s_instance == null) s_instance = this;
            for (int i = 0; i < MaxProjectiles; i++) pool[i] = new Projectile();
            sphereMesh = ProcMesh.GetPrimitive(PrimitiveType.Sphere);
            glowTex = CombatMaterials.GetTexture("glow");
            flameTex = CombatMaterials.GetTexture("flame");
        }

        void OnDestroy()
        {
            if (s_instance == this) s_instance = null;
        }

        Projectile GetFree()
        {
            for (int i = 0; i < pool.Length; i++)
                if (!pool[i].active) return pool[i];
            return null;
        }

        static Color ProjectileColor(WeaponDef def, Team team)
        {
            if (team == Team.Enemy) return CombatMaterials.ColEnemy;
            if (def.magic) return CombatMaterials.ElementColor(def.element);
            switch (def.kind)
            {
                case ProjectileKind.Railgun: return new Color(0.55f, 0.85f, 1f);
                case ProjectileKind.Rocket: return new Color(1f, 0.65f, 0.25f);
                case ProjectileKind.Grenade: return new Color(0.6f, 0.85f, 0.35f);
                default: return new Color(1f, 0.86f, 0.45f);
            }
        }

        public static Projectile Spawn(WeaponDef def, Vector3 origin, Vector3 direction, Team team,
                                       GameObject owner, float damageScale = 1f, float speedScale = 1f,
                                       Vector3? targetPoint = null, float spreadScale = 1f)
        {
            if (def == null) return null;
            var mgr = Instance;
            return mgr.SpawnInternal(def, origin, direction, team, owner, damageScale, speedScale,
                                     targetPoint, spreadScale);
        }

        Projectile SpawnInternal(WeaponDef def, Vector3 origin, Vector3 direction, Team team,
                                 GameObject owner, float damageScale, float speedScale,
                                 Vector3? targetPoint, float spreadScale)
        {
            if (direction.sqrMagnitude < 0.0001f) direction = Vector3.forward;
            direction.Normalize();

            int count = def.kind == ProjectileKind.Pellet ? Mathf.Max(1, def.pellets) : 1;
            Projectile last = null;
            for (int i = 0; i < count; i++)
            {
                var p = GetFree();
                if (p == null) break;

                Vector3 dir = direction;
                if (def.spread > 0.001f)
                {
                    float halfAngle = def.spread * Mathf.Max(0f, spreadScale) * Mathf.Deg2Rad;
                    Vector2 rnd = Random.insideUnitCircle * Mathf.Tan(halfAngle);
                    dir = (direction + Quaternion.LookRotation(direction) * new Vector3(rnd.x, rnd.y, 0f)).normalized;
                }

                p.active = true;
                p.def = def;
                p.team = team;
                p.owner = owner;
                p.element = def.element;
                p.kind = def.kind;
                p.pos = origin;
                p.prevPos = origin;
                p.dir = dir;
                p.radius = Mathf.Max(0.03f, def.projectileRadius);
                p.damage = def.damage * damageScale;
                p.age = 0f;
                p.life = Mathf.Max(0.5f, def.projectileLifetime);
                p.explosive = def.explosive;
                p.explosionRadius = def.explosionRadius;
                p.explosionDamage = def.explosionDamage * damageScale;
                p.explosionForce = def.explosionForce;
                p.trailInterval = def.magic || def.explosive ? def.trailInterval : 0f;
                p.trailSize = def.trailSize;
                p.trailTimer = 0f;
                p.homingTurn = def.homingTurn;
                p.burn = def.burn;
                p.chill = def.chill;
                p.gravity = 0f;
                p.gravityPull = def.gravityPull;
                p.gravityRadius = def.gravityRadius;
                p.piercing = def.piercing;
                p.hitIds = def.piercing ? new HashSet<int>() : null;
                p.delay = 0f;
                p.delayed = false;
                p.speed = def.projectileSpeed * speedScale;
                p.color = ProjectileColor(def, team);
                p.visualScale = Mathf.Max(0.12f, def.projectileRadius * 2.2f);

                if (def.kind == ProjectileKind.Grenade)
                {
                    p.gravity = 13f;
                    if (targetPoint.HasValue && SolveGrenadeVelocity(origin, targetPoint.Value, p.speed, p.gravity, out Vector3 gv))
                        p.velocity = gv;
                    else
                        p.velocity = dir * p.speed + Vector3.up * 4.5f;
                    p.life = Mathf.Min(p.life, 8f);
                }
                else if (def.kind == ProjectileKind.Rocket)
                {
                    p.velocity = dir * p.speed;
                }
                else if (def.kind == ProjectileKind.Meteor)
                {
                    Vector3 target;
                    if (targetPoint.HasValue)
                    {
                        target = targetPoint.Value;
                    }
                    else
                    {
                        target = origin + dir * Mathf.Min(def.range, 60f);
                        RaycastHit h;
                        if (Physics.Raycast(origin, dir, out h, def.range, Physics.DefaultRaycastLayers,
                                            QueryTriggerInteraction.Ignore) &&
                            (owner == null || !h.collider.transform.IsChildOf(owner.transform)))
                            target = h.point;
                    }
                    RaycastHit gh;
                    if (Physics.Raycast(target + Vector3.up * 25f, Vector3.down, out gh, 70f,
                                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        target = gh.point;
                    p.targetPos = target;
                    p.pos = target;
                    p.prevPos = target;
                    p.delayed = true;
                    p.delay = Mathf.Max(0.1f, def.meteorDelay);
                    p.age = 0f;
                    p.life = 999f;
                    p.velocity = Vector3.zero;
                    p.radius = 0.65f;
                    p.explosive = true;
                    p.visualScale = 1.4f;
                    VfxSystem.Rune(target + Vector3.up * 0.07f, p.color, Mathf.Max(2f, def.explosionRadius * 0.7f), p.delay);
                }
                else
                {
                    p.velocity = dir * p.speed;
                    if (def.kind == ProjectileKind.EnemyBolt) p.life = Mathf.Min(p.life, 6f);
                    if (def.kind == ProjectileKind.GravityOrb && targetPoint.HasValue)
                    {
                        p.targetPos = targetPoint.Value + Vector3.up * 0.5f;
                        float d = Vector3.Distance(origin, targetPoint.Value);
                        if (d > 2f) p.life = Mathf.Clamp(d / Mathf.Max(1f, p.speed), 0.2f, 4.5f) + 0.03f;
                    }
                }

                if (p.kind == ProjectileKind.EnemyRocket)
                {
                    p.explosive = true;
                    p.visualScale = 0.55f;
                }
                if (p.kind == ProjectileKind.Meteor) p.speed = 62f;
                if (p.kind == ProjectileKind.Railgun) p.visualScale = 0.22f;
                if (p.kind == ProjectileKind.Bullet || p.kind == ProjectileKind.Pellet) p.visualScale = 0.11f;
                if (p.kind == ProjectileKind.EnemyBolt) p.visualScale = 0.24f;

                active.Add(p);
                activeCount = active.Count;
                last = p;
            }
            CombatStats.ProjectilesFired += count;
            return last;
        }

        // Velocidad inicial para que una granada con gravedad caiga cerca del punto apuntado.
        static bool SolveGrenadeVelocity(Vector3 origin, Vector3 target, float speed, float gravity,
                                         out Vector3 velocity)
        {
            velocity = Vector3.zero;
            Vector3 delta = target - origin;
            Vector3 flat = new Vector3(delta.x, 0f, delta.z);
            float dist = flat.magnitude;
            if (dist < 3f || speed < 1f || gravity < 0.1f) return false;
            dist = Mathf.Min(dist, 115f);
            float flight = Mathf.Clamp(dist / speed, 0.35f, 4.5f);
            float vy = (delta.y + 0.5f * gravity * flight * flight) / flight;
            Vector3 flatDir = flat.sqrMagnitude > 0.001f ? flat / flat.magnitude : Vector3.forward;
            velocity = flatDir * (dist / flight) + Vector3.up * vy;
            return true;
        }

        /// <summary>Rayo instantáneo con encadenamiento (Bastón de Tormenta).</summary>
        public static void FireHitscan(WeaponDef def, Vector3 origin, Vector3 dir, Team team, GameObject owner)
        {
            if (def == null) return;
            Color color = CombatMaterials.ElementColor(def.element);
            Vector3 end = origin + dir.normalized * def.range;
            RaycastHit hit;
            Damageable primary = null;
            float damage = def.damage;
            var hitSet = new HashSet<Damageable>();
            if (Physics.Raycast(origin, dir, out hit, def.range, Physics.DefaultRaycastLayers,
                                QueryTriggerInteraction.Ignore))
            {
                if (owner != null && hit.collider.transform.IsChildOf(owner.transform))
                {
                    // Ignorar el propio coche: relanzar desde un poco más adelante.
                    Vector3 shifted = origin + dir * 1.6f;
                    if (Physics.Raycast(shifted, dir, out hit, def.range, Physics.DefaultRaycastLayers,
                                        QueryTriggerInteraction.Ignore))
                    {
                        end = hit.point;
                    }
                }
                else
                {
                    end = hit.point;
                }
                var dam = hit.collider.GetComponentInParent<Damageable>();
                if (dam != null && Damageable.IsHostile(team, owner, dam) && !dam.IsDead)
                {
                    primary = dam;
                    dam.TakeDamage(damage, def.element, hit.point, dir, owner);
                    if (def.burn > 0f) dam.ApplyBurn(def.burn, damage * 0.08f);
                    if (def.chill > 0f) dam.ApplyChill(def.chill);
                    hitSet.Add(dam);
                }
                VfxSystem.Impact(hit.point, hit.normal, color, 0.9f);
            }
            VfxSystem.Beam(origin, end, color, 0.16f, 0.2f);

            if (primary != null && def.chainCount > 0)
            {
                Vector3 from = primary.Center;
                int chains = def.chainCount;
                for (int c = 0; c < chains; c++)
                {
                    Damageable best = null;
                    float bestSqr = def.chainRadius * def.chainRadius;
                    for (int i = 0; i < Damageable.All.Count; i++)
                    {
                        var d = Damageable.All[i];
                        if (d == null || d.IsDead || !Damageable.IsHostile(team, owner, d) ||
                            hitSet.Contains(d)) continue;
                        float sqr = (d.Center - from).sqrMagnitude;
                        if (sqr < bestSqr) { bestSqr = sqr; best = d; }
                    }
                    if (best == null) break;
                    damage *= 0.72f;
                    Vector3 targetCenter = best.Center;
                    VfxSystem.Beam(from + Vector3.up * 0.5f, targetCenter, color, 0.11f, 0.18f);
                    Vector3 impactDir = (targetCenter - from).normalized;
                    best.TakeDamage(damage, def.element, targetCenter, impactDir, owner);
                    VfxSystem.Impact(targetCenter, -impactDir, color, 0.8f);
                    hitSet.Add(best);
                    from = targetCenter;
                }
            }
            CombatStats.ProjectilesFired++;
        }

        void Update()
        {
            if (active.Count == 0) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Snapshot: durante el barrido puede haber explosiones en cadena que
            // modifiquen la lista de proyectiles activos.
            updateBuffer.Clear();
            updateBuffer.AddRange(active);
            for (int i = updateBuffer.Count - 1; i >= 0; i--)
            {
                var p = updateBuffer[i];
                if (p == null || !p.active)
                    continue;

                if (p.delayed)
                {
                    p.age += dt;
                    if (p.age >= p.delay)
                    {
                        p.delayed = false;
                        p.age = 0f;
                        p.pos = p.targetPos + Vector3.up * 38f;
                        p.prevPos = p.pos;
                        Vector3 fallDir = (p.targetPos - p.pos).normalized;
                        p.velocity = fallDir * 62f;
                        p.dir = fallDir;
                        p.life = 1.2f;
                        p.trailInterval = Mathf.Max(0.03f, p.def.trailInterval);
                        p.trailTimer = 0f;
                    }
                    continue;
                }

                p.age += dt;
                if (p.age >= p.life)
                {
                    if (p.explosive)
                    {
                        Vector3 at = p.pos;
                        var t = p.team; var e = p.element; var o = p.owner;
                        float er = p.explosionRadius, ed = p.explosionDamage, ef = p.explosionForce;
                        Deactivate(p, i);
                        ExplosionSystem.Explode(at, er, ed, ef, t, e, o);
                    }
                    else
                    {
                        Deactivate(p, i);
                    }
                    continue;
                }

                p.prevPos = p.pos;

                // Orbe gravitatorio: atrae cuerpos cercanos.
                if (p.kind == ProjectileKind.GravityOrb && p.gravityPull > 0f)
                {
                    var cols = Physics.OverlapSphere(p.pos, p.gravityRadius, Physics.DefaultRaycastLayers,
                                                     QueryTriggerInteraction.Ignore);
                    for (int c = 0; c < cols.Length; c++)
                    {
                        var col = cols[c];
                        if (col == null) continue;
                        if (p.owner != null && col.transform.IsChildOf(p.owner.transform)) continue;
                        Rigidbody rb = col.attachedRigidbody;
                        if (rb == null || rb.isKinematic) continue;
                        if (rb.transform.IsChildOf(p.owner.transform)) continue;
                        Vector3 pull = p.pos - rb.worldCenterOfMass;
                        float pullDist = pull.magnitude;
                        if (pullDist < 0.2f || pullDist > p.gravityRadius) continue;
                        rb.AddForce(pull.normalized * p.gravityPull, ForceMode.Acceleration);
                    }
                }

                // Orbe gravitatorio dirigido al punto apuntado.
                if (p.kind == ProjectileKind.GravityOrb && p.targetPos.sqrMagnitude > 0.01f)
                {
                    Vector3 toTarget = p.targetPos - p.pos;
                    float td = toTarget.magnitude;
                    if (td > 0.9f)
                    {
                        Vector3 desired = toTarget / td * p.speed;
                        p.velocity = Vector3.RotateTowards(p.velocity, desired, 4.5f * dt, p.speed * dt * 2f);
                    }
                }

                // Teledirigido (Varita Arcana).
                if (p.homingTurn > 0.01f)
                {
                    Damageable target = Damageable.FindNearestOpponent(p.pos, p.team, 45f, p.owner);
                    if (target != null)
                    {
                        Vector3 desired = (target.Center - p.pos).normalized * p.speed;
                        p.velocity = Vector3.RotateTowards(p.velocity, desired,
                            p.homingTurn * Mathf.Deg2Rad * dt, p.speed * dt);
                        if (p.velocity.sqrMagnitude > 0.01f) p.dir = p.velocity.normalized;
                    }
                }

                if (p.gravity > 0f)
                    p.velocity += Vector3.down * p.gravity * dt;

                Vector3 move = p.velocity * dt;
                float dist = move.magnitude;
                if (dist > 0.0001f)
                {
                    Vector3 moveDir = move / dist;
                    Vector3 newPos = p.pos + move;

                    bool consumed = false;
                    if (dist > 0.00001f)
                        consumed = Sweep(p, p.pos, newPos, moveDir, dist, i);

                    if (!consumed && p.active)
                    {
                        p.pos = newPos;
                        if (p.velocity.sqrMagnitude > 0.01f) p.dir = p.velocity.normalized;
                    }
                }

                if (p.active && p.trailInterval > 0.001f)
                {
                    p.trailTimer -= dt;
                    if (p.trailTimer <= 0f)
                    {
                        p.trailTimer = p.trailInterval;
                        bool smoke = p.kind == ProjectileKind.Rocket || p.kind == ProjectileKind.EnemyRocket ||
                                     p.kind == ProjectileKind.Grenade || p.kind == ProjectileKind.Meteor;
                        VfxSystem.Trail(p.pos, p.color, Mathf.Max(0.16f, p.trailSize > 0f ? p.trailSize : p.radius * 1.4f), smoke);
                    }
                }
            }
            activeCount = active.Count;

            CheckInterceptions();
            SyncVisuals();
        }

        /// <summary>Barrido continuo con esfera contra mundo, coches, muros y torretas.</summary>
        bool Sweep(Projectile p, Vector3 from, Vector3 to, Vector3 dir, float dist, int index)
        {
            float shieldDistance = 0f;
            Vector3 shieldPoint = Vector3.zero, shieldNormal = Vector3.up;
            ShieldSystem shield = null;
            bool shieldHit = false;
            for (int i = 0; i < ShieldSystem.All.Count; i++)
            {
                var candidate = ShieldSystem.All[i];
                if (candidate == null ||
                    !candidate.TryFindProjectileIntersection(p, from, to,
                        out float candidateDistance, out Vector3 candidatePoint, out Vector3 candidateNormal))
                    continue;
                if (shieldHit && candidateDistance >= shieldDistance)
                    continue;
                shield = candidate;
                shieldDistance = candidateDistance;
                shieldPoint = candidatePoint;
                shieldNormal = candidateNormal;
                shieldHit = true;
            }

            var hits = Physics.SphereCastAll(from, p.radius, dir, dist, Physics.DefaultRaycastLayers,
                                             QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
                return shieldHit && shield.DeflectProjectile(p, shieldPoint, shieldNormal);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int h = 0; h < hits.Length; h++)
            {
                var hit = hits[h];
                if (hit.collider == null) continue;
                if (p.owner != null && hit.collider.transform.IsChildOf(p.owner.transform)) continue;
                if (shieldHit && shieldDistance <= hit.distance)
                {
                    if (shield.DeflectProjectile(p, shieldPoint, shieldNormal)) return true;
                    shieldHit = false;
                }
                int id = hit.collider.GetInstanceID();
                if (p.piercing && p.hitIds != null && p.hitIds.Contains(id)) continue;

                var dam = hit.collider.GetComponentInParent<Damageable>();
                if (dam != null)
                {
                    if (dam.IsDead) continue;
                    bool wall = dam is WallHealth;
                    bool allied = !Damageable.IsHostile(p.team, p.owner, dam);
                    if (allied && !wall) continue;
                    p.hitIds?.Add(id);
                    Vector3 impactDir = p.velocity.sqrMagnitude > 0.01f ? p.velocity.normalized : dir;
                    if (!allied)
                    {
                        dam.TakeDamage(p.damage, p.element, hit.point, impactDir, p.owner);
                        if (p.burn > 0f) dam.ApplyBurn(p.burn, Mathf.Max(2f, p.damage * 0.08f));
                        if (p.chill > 0f) dam.ApplyChill(p.chill, 0.55f);
                    }
                    VfxSystem.Impact(hit.point, hit.normal, p.color, p.explosive ? 1.6f : 0.8f);

                    // Los muros detienen cualquier proyectil, también los aliados y perforantes.
                    if (wall)
                    {
                        HandleDestruction(p, hit.point, index);
                        return true;
                    }

                    if (p.piercing)
                    {
                        if (!p.explosive) continue;
                    }
                    HandleDestruction(p, hit.point, index);
                    return true;
                }
                else
                {
                    VfxSystem.Impact(hit.point, hit.normal, p.color, p.explosive ? 1.8f : 0.75f);
                    HandleDestruction(p, hit.point, index);
                    return true;
                }
            }
            if (shieldHit && shield.DeflectProjectile(p, shieldPoint, shieldNormal)) return true;
            return false;
        }

        void HandleDestruction(Projectile p, Vector3 point, int index)
        {
            bool explosive = p.explosive;
            float er = p.explosionRadius, ed = p.explosionDamage, ef = p.explosionForce;
            Team team = p.team; Element element = p.element; GameObject owner = p.owner;
            Vector3 upPoint = point;
            // Ligeramente por encima del impacto para mejor línea de visión.
            if (Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, 1.2f)) upPoint = point;
            Deactivate(p, index);
            if (explosive)
                ExplosionSystem.Explode(upPoint, er, ed, ef, team, element, owner);
        }

        void Deactivate(Projectile p, int index)
        {
            p.active = false;
            // La lista puede haberse modificado por explosiones en cadena; el
            // índice recibido puede estar obsoleto, así que se elimina por referencia.
            active.Remove(p);
            activeCount = active.Count;
        }

        void CheckInterceptions()
        {
            int n = active.Count;
            if (n < 2) return;
            for (int i = 0; i < n; i++)
            {
                var a = active[i];
                if (a == null || !a.active || a.delayed) continue;
                for (int j = i + 1; j < n; j++)
                {
                    var b = active[j];
                    if (b == null || !b.active || b.delayed) continue;
                    if ((a.team != Team.Player && a.team != Team.Enemy) ||
                        (b.team != Team.Player && b.team != Team.Enemy)) continue;
                    if (a.team == b.team)
                    {
                        var ownerA = a.owner != null ? a.owner.GetComponentInParent<TrafficCar>() : null;
                        var ownerB = b.owner != null ? b.owner.GetComponentInParent<TrafficCar>() : null;
                        if (ownerA == null || ownerB == null || ownerA == ownerB) continue;
                    }

                    Vector3 da = a.pos - a.prevPos;
                    Vector3 db = b.pos - b.prevPos;
                    if ((a.pos - b.pos).sqrMagnitude > 400f) continue;

                    float threshold = a.radius + b.radius + 0.14f;
                    Vector3 c1, c2;
                    float segDist = ProcMesh.SegmentSegmentDistance(a.prevPos, a.pos, b.prevPos, b.pos, out c1, out c2);
                    if (segDist > threshold) continue;

                    Vector3 point = (c1 + c2) * 0.5f;
                    bool aExpl = a.explosive;
                    bool bExpl = b.explosive;
                    float radius = 2.4f, damage = 20f, force = 4f;
                    if (aExpl || bExpl)
                    {
                        radius = Mathf.Max(aExpl ? a.explosionRadius : 0f, bExpl ? b.explosionRadius : 0f) + 0.6f;
                        damage = Mathf.Max(aExpl ? a.explosionDamage : 0f, bExpl ? b.explosionDamage : 0f) * 0.7f + 20f;
                        force = Mathf.Max(aExpl ? a.explosionForce : 0f, bExpl ? b.explosionForce : 0f) + 2f;
                    }
                    var element = a.element == Element.Physical ? b.element : a.element;

                    a.active = false;
                    b.active = false;
                    active.Remove(a);
                    active.Remove(b);
                    activeCount = active.Count;
                    CombatStats.Interceptions++;
                    CombatStats.LastInterceptionTime = Time.time;
                    VfxSystem.Beam(c1, c2, new Color(1f, 0.95f, 0.6f), 0.12f, 0.25f);
                    ExplosionSystem.Explode(point, radius, damage, force, Team.Neutral, Element.Intercept, null);
                    return; // listas modificadas; el resto se evalúa en el siguiente frame
                }
            }
        }

        /// <summary>Detona proyectiles activos dentro de una explosión (cadena).</summary>
        public void ChainDetonate(Vector3 pos, float radius)
        {
            if (active.Count == 0) return;
            int chainIndex = 0;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var p = active[i];
                if (p == null || !p.active || p.delayed) continue;
                if ((p.pos - pos).sqrMagnitude > radius * radius) continue;
                if (p.explosive)
                {
                    Vector3 at = p.pos;
                    float er = p.explosionRadius, ed = p.explosionDamage, ef = p.explosionForce;
                    Team team = p.team; Element element = p.element; GameObject owner = p.owner;
                    Deactivate(p, i);
                    ExplosionSystem.ExplodeDelayed(at, er * 0.9f, ed * 0.8f, ef * 0.8f, team, element,
                        0.05f + chainIndex * 0.04f, owner);
                    chainIndex++;
                }
                else
                {
                    VfxSystem.Impact(p.pos, Vector3.up, p.color, 0.7f);
                    Deactivate(p, i);
                }
                if (chainIndex >= 8) break;
            }
        }

        // ------------------------------------------------------------------
        // Visuales
        // ------------------------------------------------------------------
        Visual GetVisual(int index)
        {
            while (visuals.Count <= index)
            {
                var go = new GameObject("ProjectileVisual_" + visuals.Count);
                go.layer = ProcMesh.VisualLayer;
                go.transform.SetParent(transform, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = sphereMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var mat = CombatMaterials.CreateFxMaterial(glowTex, Color.white, 0.95f);
                mr.sharedMaterial = mat;
                go.SetActive(false);
                visuals.Add(new Visual { go = go, tr = go.transform, mr = mr, mat = mat });
            }
            return visuals[index];
        }

        void SyncVisuals()
        {
            int used = 0;
            for (int i = 0; i < active.Count; i++)
            {
                var p = active[i];
                if (p == null || !p.active || p.delayed) continue;
                var v = GetVisual(used);
                used++;
                v.go.SetActive(true);
                v.tr.position = p.pos;
                if (p.velocity.sqrMagnitude > 0.01f)
                    v.tr.rotation = Quaternion.LookRotation(p.velocity);
                float r = p.visualScale;
                float length = r;
                switch (p.kind)
                {
                    case ProjectileKind.Bullet:
                    case ProjectileKind.Pellet:
                        length = r * 5.5f; break;
                    case ProjectileKind.Railgun:
                        length = r * 16f; break;
                    case ProjectileKind.EnemyBolt:
                        length = r * 3.2f; break;
                    case ProjectileKind.Rocket:
                    case ProjectileKind.EnemyRocket:
                        length = r * 2.4f; break;
                    case ProjectileKind.Meteor:
                        length = r; break;
                }
                v.tr.localScale = new Vector3(r, r, length);

                Color c = p.color;
                if (p.kind == ProjectileKind.Grenade) c = new Color(0.55f, 0.9f, 0.35f);
                if (p.kind == ProjectileKind.Meteor) c = new Color(1f, 0.45f, 0.1f);
                float pulse = 0.85f + 0.3f * Mathf.Sin(Time.time * 22f + i);
                v.mat.SetTexture("_MainTex", p.kind == ProjectileKind.Rocket || p.kind == ProjectileKind.Meteor ? flameTex : glowTex);
                v.mat.SetColor("_Color", new Color(c.r, c.g, c.b, 0.96f));
                v.mat.SetColor("_EmissionColor", c);
                v.mat.SetFloat("_EmissionStrength", 2.4f * pulse);
                v.mat.SetFloat("_Dissolve", 0f);
            }
            for (int i = used; i < visuals.Count; i++)
            {
                if (visuals[i].go.activeSelf) visuals[i].go.SetActive(false);
            }
        }

        public static void ClearAll()
        {
            if (s_instance == null) return;
            for (int i = 0; i < s_instance.pool.Length; i++)
                s_instance.pool[i].active = false;
            s_instance.active.Clear();
            s_instance.activeCount = 0;
            for (int i = 0; i < s_instance.visuals.Count; i++)
            {
                var v = s_instance.visuals[i];
                if (v != null && v.go != null) v.go.SetActive(false);
            }
        }

        /// <summary>Conteo de proyectiles activos de cada equipo (pruebas/HUD).</summary>
        public static int CountActive(Team team)
        {
            if (s_instance == null) return 0;
            int c = 0;
            for (int i = 0; i < s_instance.active.Count; i++)
                if (s_instance.active[i] != null && s_instance.active[i].active &&
                    s_instance.active[i].team == team) c++;
            return c;
        }
    }
}
