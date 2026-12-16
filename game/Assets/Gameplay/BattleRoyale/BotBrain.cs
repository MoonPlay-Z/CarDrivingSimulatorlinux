using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Decisión de combate del bot (B1): lee el objetivo de la percepción y
    /// escribe el control externo del CombatRig del bot
    /// (botTarget, botAimPoint, botFireHeld). Las transiciones están
    /// limitadas a 2 por segundo (transitionCooldown).
    /// </summary>
    public class BotBrain : MonoBehaviour
    {
        public TrafficCar car;
        public CombatRig rig;
        public BotProfileDef profile;
        public BotPerception perception;
        public float transitionCooldown = 0.5f;

        float cooldownUntil = 0f;

        void Update()
        {
            if (car == null || car.IsDead || rig == null) return;
            // Límite de transiciones: máximo 2 por segundo.
            if (Time.time < cooldownUntil) return;
            cooldownUntil = Time.time + transitionCooldown;

            Damageable target = perception != null ? perception.Target : null;
            if (target != null && target.IsDead) target = null;

            rig.botTarget = target;
            if (target == null)
            {
                rig.botAimPoint = Vector3.zero;
                rig.botFireHeld = false;
                return;
            }

            // Punto de apuntado: posición del objetivo (la predicción de
            // velocidad la hace UpdateExternalBotInput cuando hay input).
            Vector3 aim = target.Center;
            Rigidbody targetBody = target.GetComponentInParent<Rigidbody>();
            if (targetBody != null) aim += targetBody.linearVelocity * 0.25f;
            rig.botAimPoint = aim;

            // Disparo según el perfil: los perfiles con agresividad alta
            // disparan cuando el objetivo está dentro del alcance del arma.
            float dist = Vector3.Distance(car.transform.position, target.Center);
            WeaponDef active = rig.weapons != null ? rig.weapons.ActiveDef : null;
            bool inRange = active != null && dist <= active.range;
            rig.botFireHeld = inRange && profile != null && profile.aggression > 0.5f;
        }
    }
}
