using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>Estadísticas simples de combate para HUD y pruebas automáticas.</summary>
    public static class CombatStats
    {
        public static int Kills;
        public static int EnemyKills;
        public static int ProjectilesFired;
        public static int Interceptions;
        public static int Explosions;
        public static int WallsPlaced;
        public static int SpellsCast;
        public static int ShieldsActivated;
        public static float LastInterceptionTime = -99f;
        public static float LastPlayerHitTime = -99f;
        public static float LastPlayerKillTime = -99f;
        public static float LastPlayerHitAmount;
        public static string LastKillName = "";

        public static void Reset()
        {
            Kills = 0;
            EnemyKills = 0;
            ProjectilesFired = 0;
            Interceptions = 0;
            Explosions = 0;
            WallsPlaced = 0;
            SpellsCast = 0;
            ShieldsActivated = 0;
            LastInterceptionTime = -99f;
            LastPlayerHitTime = -99f;
            LastPlayerKillTime = -99f;
            LastPlayerHitAmount = 0f;
            LastKillName = "";
        }

        public static void NotifyPlayerHit(float amount, bool killed, string targetName)
        {
            LastPlayerHitTime = Time.time;
            LastPlayerHitAmount = amount;
            if (killed)
            {
                LastPlayerKillTime = Time.time;
                LastKillName = string.IsNullOrEmpty(targetName) ? "Objetivo" : targetName;
            }
        }
    }

    /// <summary>
    /// Explosiones unificadas: daño con atenuación y línea de visión, empuje físico,
    /// sacudida de cámara, VFX y detonación en cadena (barriles/proyectiles).
    /// </summary>
    public class ExplosionSystem : MonoBehaviour
    {
        static ExplosionSystem s_instance;
        public static ExplosionSystem Instance
        {
            get
            {
                if (s_instance == null)
                {
                    var go = new GameObject("ECDS_ExplosionSystem");
                    DontDestroyOnLoad(go);
                    s_instance = go.AddComponent<ExplosionSystem>();
                }
                return s_instance;
            }
        }

        struct Pending
        {
            public float time;
            public Vector3 pos;
            public float radius;
            public float damage;
            public float force;
            public Team team;
            public Element element;
            public GameObject source;
        }

        static readonly List<Pending> s_pending = new List<Pending>();
        static int s_depth;
        static readonly List<Damageable> s_buffer = new List<Damageable>();

        void Awake()
        {
            if (s_instance == null) s_instance = this;
        }

        public static void Explode(Vector3 pos, float radius, float damage, float force,
                                   Team sourceTeam, Element element, GameObject source = null)
        {
            ExplodeInternal(pos, radius, damage, force, sourceTeam, element, source, false);
        }

        /// <summary>Agenda una explosión con retardo (detonación en cadena).</summary>
        public static void ExplodeDelayed(Vector3 pos, float radius, float damage, float force,
                                          Team sourceTeam, Element element, float delay, GameObject source = null)
        {
            s_pending.Add(new Pending
            {
                time = Time.time + Mathf.Max(0.02f, delay),
                pos = pos, radius = radius, damage = damage, force = force,
                team = sourceTeam, element = element, source = source
            });
            var sys = Instance; // asegura el Update del sistema
        }

        static void ExplodeInternal(Vector3 pos, float radius, float damage, float force,
                                    Team sourceTeam, Element element, GameObject source, bool chainCall)
        {
            if (radius <= 0.01f) radius = 1f;
            s_depth++;
            if (s_depth > 6) { s_depth--; return; }

            CombatStats.Explosions++;
            Color color = element == Element.Intercept
                ? new Color(1f, 0.88f, 0.4f)
                : (sourceTeam == Team.Enemy ? CombatMaterials.ColEnemy : CombatMaterials.ElementColor(element));
            VfxSystem.Explosion(pos, radius, color);
            CameraShake.ShakeAt(pos, radius, Mathf.Clamp01(force * 0.05f + damage * 0.002f));

            // Instantánea de objetivos para tolerar muertes durante el recorrido.
            s_buffer.Clear();
            for (int i = 0; i < Damageable.All.Count; i++)
            {
                var d = Damageable.All[i];
                if (d != null && !d.IsDead) s_buffer.Add(d);
            }

            for (int i = 0; i < s_buffer.Count; i++)
            {
                var d = s_buffer[i];
                if (d == null || d.IsDead) continue;
                Vector3 center = d.Center;
                float dist = Vector3.Distance(pos, center);
                var col = d.GetComponentInChildren<Collider>();
                if (col != null)
                {
                    Vector3 closest = col.bounds.ClosestPoint(pos);
                    dist = Mathf.Min(dist, Vector3.Distance(pos, closest));
                }
                if (dist > radius) continue;

                // Los coches rivales son enemigos entre sí aunque compartan Team.Enemy.
                bool hostile = Damageable.IsHostile(sourceTeam, source, d);
                if (hostile)
                {
                    if (!HasLineOfSight(pos, center, d, source))
                        continue;
                    float falloff = 1f - Mathf.Clamp01(dist / radius);
                    float finalDamage = damage * Mathf.Lerp(0.3f, 1f, falloff);
                    Vector3 dir = (center - pos);
                    if (dir.sqrMagnitude < 0.001f) dir = Vector3.up;
                    dir.Normalize();
                    if (damage > 0f)
                        d.TakeDamage(finalDamage, element, center, dir, source);
                }

                if (force > 0f)
                {
                    float falloff = 1f - Mathf.Clamp01(dist / radius);
                    Rigidbody rb = d.GetComponentInParent<Rigidbody>();
                    if (hostile && rb != null && !rb.isKinematic)
                    {
                        rb.AddExplosionForce(force * Mathf.Lerp(0.35f, 1f, falloff), pos, radius, 1.4f, ForceMode.Impulse);
                    }
                }
            }

            // Propagación a proyectiles cercanos (detonación en cadena).
            if (s_depth <= 3 && ProjectileManager.HasInstance)
                ProjectileManager.Instance.ChainDetonate(pos, radius * 0.75f);

            // Barriles u otros explosivos secundarios se agendan con un pequeño retardo.
            if (!chainCall)
                CameraShake.ImpulseLocal(0.045f);

            s_depth--;
        }

        static bool HasLineOfSight(Vector3 from, Vector3 to, Damageable target, GameObject source)
        {
            Vector3 origin = from + Vector3.up * 0.45f;
            Vector3 delta = to - origin;
            float dist = delta.magnitude;
            if (dist < 1.6f) return true;
            RaycastHit hit;
            if (!Physics.Linecast(origin, to, out hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return true;
            if (hit.collider == null) return true;
            if (target != null && hit.collider.transform.IsChildOf(target.transform)) return true;
            if (source != null && hit.collider.transform.IsChildOf(source.transform)) return true;
            var hitDam = hit.collider.GetComponentInParent<Damageable>();
            if (hitDam != null && hitDam == target) return true;
            return hit.distance > dist - 0.55f;
        }

        void Update()
        {
            if (s_pending.Count == 0) return;
            float now = Time.time;
            for (int i = s_pending.Count - 1; i >= 0; i--)
            {
                if (now >= s_pending[i].time)
                {
                    var p = s_pending[i];
                    s_pending.RemoveAt(i);
                    ExplodeInternal(p.pos, p.radius, p.damage, p.force, p.team, p.element, p.source, true);
                }
            }
        }

        void OnDestroy()
        {
            s_pending.Clear();
            if (s_instance == this) s_instance = null;
        }

        public static void ClearPending()
        {
            s_pending.Clear();
        }
    }
}
