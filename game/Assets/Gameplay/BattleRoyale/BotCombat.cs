using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// BotCombat (B3): decide las habilidades del bot (hechizo, escudo y
    /// muro) usando la API pública de control externo del CombatRig
    /// (BotCastSpell, BotActivateShield, BotPlaceWall, BotReload) y los
    /// umbrales del perfil.
    /// </summary>
    public class BotCombat : MonoBehaviour
    {
        public TrafficCar car;
        public CombatRig rig;
        public BotProfileDef profile;
        public BotPerception perception;
        public float thinkInterval = 0.5f;
        float lastThink = -1f;

        void Update()
        {
            if (car == null || car.IsDead || rig == null) return;
            if (Time.time - lastThink < thinkInterval) return;
            lastThink = Time.time;
            UpdateAbilities();
        }

        void UpdateAbilities()
        {
            // Recarga de armas de fuego: BotReload inicia la recarga si toca.
            if (rig.weapons != null)
            {
                WeaponDef def = rig.weapons.ActiveDef;
                if (def != null && !def.magic && (rig.weapons.ActiveAmmo <= 0 || rig.weapons.Reloading))
                    rig.BotReload();
            }

            Damageable target = perception != null ? perception.Target : null;
            if (target != null && target.IsDead) target = null;

            TryActivateShield(target);
            TryCastSpell(target);
            TryPlaceWall(target);
        }

        void TryActivateShield(Damageable target)
        {
            if (rig.shields == null || target != null &&
                Vector3.Distance(car.transform.position, target.Center) > 80f)
                return;
            if (rig.shields.IsActive) return;
            if (profile == null || rig.health == null || rig.health.Health01 > profile.shieldHealth)
                return;
            if (rig.shields == null) return;
            for (int i = 0; i < ShieldCatalog.All.Count; i++)
            {
                if (rig.shields.CooldownRemaining(i) > 0f) continue;
                if (rig.BotActivateShield(i))
                {
                    Debug.Log("[ECDS] Bot activa escudo: " + ShieldCatalog.All[i].displayName);
                    return;
                }
            }
        }

        void TryCastSpell(Damageable target)
        {
            if (target == null) return;
            if (profile == null || profile.spellChance < 0.5f) return;
            if (Vector3.Distance(car.transform.position, target.Center) > 80f) return;
            if (rig.spells == null || rig.spells.CurrentDef == null) return;
            int idx = rig.spells.selectedIndex;
            if (rig.spells.CooldownRemaining(idx) > 0f) return;
            Vector3 aim = target.Center;
            Rigidbody targetBody = target.GetComponentInParent<Rigidbody>();
            if (targetBody != null) aim += targetBody.linearVelocity * 0.25f;
            if (rig.BotCastSpell(idx, aim))
            {
                Debug.Log("[ECDS] Bot lanza hechizo: " + rig.spells.CurrentDef.displayName);
            }
        }

        void TryPlaceWall(Damageable target)
        {
            if (target == null) return;
            float dist = Vector3.Distance(car.transform.position, target.Center);
            bool bajoPresion = dist < 25f;
            if (rig.health != null && rig.health.Health01 < 0.35f) bajoPresion = true;
            if (!bajoPresion || profile == null || profile.wallChance < 0.5f) return;
            if (rig.earth == null || rig.earth.ActiveCount > 0 || rig.earth.CooldownRemaining > 0f) return;
            Vector3 at = car.transform.position + car.transform.forward * 2f + Vector3.up * 0.5f;
            if (rig.BotPlaceWall(at, Quaternion.LookRotation(car.transform.forward, Vector3.up)))
            {
                Debug.Log("[ECDS] Bot coloca muro");
            }
        }
    }
}
