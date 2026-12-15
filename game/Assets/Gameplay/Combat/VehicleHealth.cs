using System.Collections;
using UnityEngine;

namespace ECDS
{
    /// <summary>Vida del vehículo del jugador; delega absorción en ShieldSystem y resurge al morir.</summary>
    public class VehicleHealth : Damageable
    {
        public ArcadeCarController car;
        public ShieldSystem shields;
        public CombatRig rig;
        public int deaths;

        public void Configure(ArcadeCarController controller, ShieldSystem shieldSystem,
                             CombatRig combatRig, Team vehicleTeam = Team.Player)
        {
            car = controller;
            shields = shieldSystem;
            rig = combatRig;
            team = vehicleTeam;
            displayName = vehicleTeam == Team.Player ? "Mi vehículo" : "Vehículo rival";
            maxHealth = vehicleTeam == Team.Player ? 600f : 420f;
            health = maxHealth;
            healthRegen = vehicleTeam == Team.Player ? 2f : 5f;
        }

        protected override float ModifyIncomingDamage(float amount, Element element, Vector3 point,
                                                     Vector3 dir, GameObject source)
        {
            if (shields != null)
                amount = shields.AbsorbDamage(amount, source != null ? source.transform.position : point, dir);
            return Mathf.Max(0f, amount);
        }

        protected override void OnDamaged(float amount, Element element, Vector3 point, Vector3 dir, GameObject source)
        {
            if (team == Team.Player)
                CameraShake.Add(Mathf.Clamp(amount * 0.012f, 0.02f, 0.4f));
        }

        protected override void Die(Element element, Vector3 point, Vector3 dir, GameObject source)
        {
            deaths++;
            VfxSystem.Explosion(transform.position + Vector3.up * 0.7f, 5.2f, new Color(1f, 0.5f, 0.15f));
            CameraShake.Add(0.65f);
            Debug.Log("[ECDS] Vehículo destruido; reaparece en el punto de inicio. Muertes=" + deaths);
            StartCoroutine(RespawnRoutine());
        }

        IEnumerator RespawnRoutine()
        {
            if (car != null) car.speedFactor = 0.35f;
            yield return new WaitForSecondsRealtime(0.9f);
            if (car != null)
            {
                car.ResetCar();
                car.speedFactor = 1f;
            }
            burnTime = 0f;
            burnDps = 0f;
            chillTime = 0f;
            ChillFactor = 1f;
            Revive(maxHealth);
            if (shields != null) shields.CancelActiveShield();
        }
    }
}
