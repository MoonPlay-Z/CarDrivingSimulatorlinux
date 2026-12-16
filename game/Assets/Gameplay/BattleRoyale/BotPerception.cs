using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Percepción del bot: muestreo periódico (intervalo del perfil) que
    /// detecta el enemigo más cercano visible y retiene el objetivo
    /// (histéresis de reacción según el perfil). Los bots son vehículos:
    /// la percepción sólo decide a quién apuntar y disparar.
    /// </summary>
    public class BotPerception : MonoBehaviour
    {
        public TrafficCar car;
        public BotProfileDef profile;
        public float thinkInterval = 0.3f;

        public bool HasTarget { get { return target != null; } }
        public Damageable Target { get { return target; } }
        public float TargetDistance
        {
            get
            {
                if (target == null || car == null) return 0f;
                return Vector3.Distance(car.transform.position, target.Center);
            }
        }

        Damageable target;
        float lastThink = -1f;
        float holdUntil = 0f;

        void Update()
        {
            if (car == null || car.IsDead) return;
            if (Time.time - lastThink < thinkInterval) return;
            lastThink = Time.time;
            Sample();
        }

        void Sample()
        {
            var best = Damageable.FindNearestOpponent(car.transform.position, Team.Enemy,
                BattleRoyaleConfig.BotPerceptionRange, car.gameObject);
            if (best != null && HasLineOfSight(best))
            {
                target = best;
                holdUntil = 0f;
            }
            else if (target != null && holdUntil <= 0f)
            {
                // El objetivo desapareció: se retiene `profile.reactionTime`
                // para no cambiar de objetivo en fracciones de segundo.
                holdUntil = Time.time + (profile != null ? profile.reactionTime : 0.3f);
            }
            if (target != null && Time.time >= holdUntil)
                target = null;
        }

        /// <summary>Comprueba que el objetivo no está bloqueado por un obstáculo.</summary>
        public bool HasLineOfSight(Damageable target)
        {
            if (target == null || car == null) return false;
            Vector3 from = car.transform.position + Vector3.up * 5f;
            Vector3 to = target.Center;
            float dist = Vector3.Distance(from, to);
            if (dist > BattleRoyaleConfig.BotPerceptionRange) return false;
            Vector3 dir = to - from;
            if (dir.sqrMagnitude < 0.0001f) return true;
            dir.Normalize();
            RaycastHit hit;
            if (!Physics.Raycast(from, dir, out hit, dist,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return true;
            if (hit.collider == null) return true;
            if (IsSelf(hit.collider.transform, car.gameObject)) return false;
            // Si el rayo alcanza el objetivo (o su hijo), hay línea de vista.
            if (hit.collider == target.gameObject ||
                hit.collider.transform.IsChildOf(target.gameObject.transform))
                return true;
            return false;
        }

        static bool IsSelf(Transform t, GameObject root)
        {
            if (t == null) return false;
            while (t != null)
            {
                if (t.gameObject == root) return true;
                t = t.parent;
            }
            return false;
        }
    }
}
