using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Base de todo objetivo dañable (coche del jugador, enemigos, torretas,
    /// muros mágicos, barriles). Gestiona vida, quemadura, escarcha y registro.
    /// </summary>
    public abstract class Damageable : MonoBehaviour
    {
        public static readonly List<Damageable> All = new List<Damageable>();

        public Team team = Team.Enemy;
        public float maxHealth = 100f;
        public float health = 100f;
        public bool invulnerable;
        public float healthRegen;
        public string displayName = "Objetivo";

        public float burnTime;
        public float burnDps;
        public float chillTime;
        public float chillAmount = 1f;
        public float chillStrength;
        float burnTick;

        public bool IsDead { get; protected set; }
        public float Health01 { get { return maxHealth > 0.001f ? Mathf.Clamp01(health / maxHealth) : 0f; } }
        public float ChillFactor { get; protected set; } = 1f;
        public Vector3 Center
        {
            get
            {
                var col = GetComponentInChildren<Collider>();
                if (col != null) return col.bounds.center;
                return transform.position + Vector3.up;
            }
        }

        protected virtual void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        protected virtual void OnDisable()
        {
            All.Remove(this);
        }

        static int s_synergyDepth;

        static bool IsPlayerSource(GameObject source)
        {
            if (source == null) return false;
            CombatRig rig = source.GetComponentInParent<CombatRig>();
            if (rig != null && rig.combatTeam == Team.Player) return true;
            WallHealth wall = source.GetComponent<Damageable>() as WallHealth;
            return wall != null && wall.team == Team.Player;
        }

        public virtual void TakeDamage(float amount, Element element, Vector3 point, Vector3 dir, GameObject source)
        {
            if (IsDead || invulnerable || amount <= 0f) return;

            // Sinergias elementales: fuego sobre congelado (choque térmico) y
            // rayo sobre quemado (propaga una pequeña descarga).
            if (team != Team.Player)
            {
                if (element == Element.Fire && chillTime > 0f)
                {
                    amount *= 1.35f;
                    chillTime = 0f;
                    chillAmount = 0f;
                    ChillFactor = 1f;
                    VfxSystem.SmokePuff(Center, new Color(0.85f, 0.92f, 1f), 1.5f);
                    VfxSystem.Shockwave(Center, CombatMaterials.ColFrost, 3.2f, 0.32f);
                }
                else if (element == Element.Lightning && burnTime > 0f)
                {
                    amount *= 1.25f;
                    if (s_synergyDepth == 0)
                    {
                        Damageable other = null;
                        float bestSqr = 8f * 8f;
                        for (int i = 0; i < All.Count; i++)
                        {
                            var d = All[i];
                            if (d == null || d == this || d.IsDead || d.team == team || d.team == Team.Player) continue;
                            float sqr = (d.Center - Center).sqrMagnitude;
                            if (sqr < bestSqr) { bestSqr = sqr; other = d; }
                        }
                        if (other != null)
                        {
                            s_synergyDepth++;
                            Vector3 arcDir = (other.Center - Center).normalized;
                            MagicVfxFactory.LightningArc(Center, other.Center, CombatMaterials.ColLightning, 0.12f);
                            other.TakeDamage(amount * 0.25f, Element.Lightning, other.Center, arcDir, source);
                            s_synergyDepth--;
                        }
                    }
                }
            }

            amount = ModifyIncomingDamage(amount, element, point, dir, source);
            if (amount <= 0f) return;

            health -= amount;
            bool killed = health <= 0f;
            if (element == Element.Fire)
                ApplyBurn(2.5f, Mathf.Max(1f, amount * 0.08f));

            if (team == Team.Enemy && IsPlayerSource(source))
                CombatStats.NotifyPlayerHit(amount, killed, displayName);

            OnDamaged(amount, element, point, dir, source);
            if (killed)
            {
                health = 0f;
                IsDead = true;
                Die(element, point, dir, source);
            }
        }

        protected virtual float ModifyIncomingDamage(float amount, Element element, Vector3 point,
                                                     Vector3 dir, GameObject source)
        {
            return amount;
        }

        public virtual void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            health = Mathf.Min(maxHealth, health + amount);
        }

        protected void Revive(float newHealth = -1f)
        {
            IsDead = false;
            health = newHealth > 0f ? Mathf.Min(newHealth, maxHealth) : maxHealth;
            burnTime = 0f;
            burnDps = 0f;
            chillTime = 0f;
            ChillFactor = 1f;
        }

        public void ApplyBurn(float seconds, float dps)
        {
            if (IsDead) return;
            burnTime = Mathf.Max(burnTime, seconds);
            burnDps = Mathf.Max(burnDps, dps);
        }

        public void ApplyChill(float seconds, float strength = 0.45f)
        {
            if (IsDead) return;
            chillTime = Mathf.Max(chillTime, seconds);
            chillAmount = Mathf.Clamp01(strength);
            OnChill(seconds, chillAmount);
        }

        protected virtual void OnChill(float seconds, float strength) { }
        protected virtual void OnDamaged(float amount, Element element, Vector3 point, Vector3 dir, GameObject source) { }
        protected abstract void Die(Element element, Vector3 point, Vector3 dir, GameObject source);

        protected virtual void Update()
        {
            float dt = Time.deltaTime;
            if (healthRegen > 0f && !IsDead && health < maxHealth)
                health = Mathf.Min(maxHealth, health + healthRegen * dt);

            if (burnTime > 0f && !IsDead)
            {
                burnTime -= dt;
                burnTick += dt;
                if (burnTick >= 0.35f)
                {
                    burnTick = 0f;
                    float dmg = burnDps * 0.35f;
                    dmg = ModifyIncomingDamage(dmg, Element.Fire, Center, Vector3.up, null);
                    if (dmg > 0f)
                    {
                        health -= dmg;
                        OnDamaged(dmg, Element.Fire, Center, Vector3.up, null);
                        if (health <= 0f)
                        {
                            health = 0f;
                            IsDead = true;
                            Die(Element.Fire, Center, Vector3.up, null);
                            return;
                        }
                    }
                }
                if (burnTime <= 0f) { burnDps = 0f; burnTick = 0f; }
            }

            if (chillTime > 0f)
            {
                chillTime -= dt;
                ChillFactor = 1f - 0.55f * chillAmount;
                if (chillTime <= 0f)
                {
                    chillTime = 0f;
                    ChillFactor = 1f;
                }
            }
            else
            {
                ChillFactor = 1f;
            }
        }

        /// <summary>Busca un objetivo vivo del equipo indicado más cercano a un punto.</summary>
        public static Damageable FindNearest(Vector3 pos, Team enemyOf, float maxDist)
        {
            Damageable best = null;
            float bestSqr = maxDist * maxDist;
            for (int i = 0; i < All.Count; i++)
            {
                var d = All[i];
                if (d == null || d.IsDead || !d.enabled || d.team == enemyOf) continue;
                float sqr = (d.Center - pos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = d;
                }
            }
            return best;
        }

        public static Damageable FindNearestOpponent(Vector3 pos, Team myTeam, float maxDist)
        {
            return FindNearestOpponent(pos, myTeam, maxDist, null);
        }

        public static Damageable FindNearestOpponent(Vector3 pos, Team myTeam, float maxDist,
                                                      GameObject source)
        {
            Damageable best = null;
            float bestSqr = maxDist * maxDist;
            for (int i = 0; i < All.Count; i++)
            {
                var d = All[i];
                if (d == null || d.IsDead || !d.enabled || d.team == Team.Neutral ||
                    !IsHostile(myTeam, source, d)) continue;
                float sqr = (d.Center - pos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = d;
                }
            }
            return best;
        }

        public static bool IsHostile(Team sourceTeam, GameObject source, Damageable target)
        {
            if (target == null) return false;
            if (sourceTeam == Team.Neutral || target.team != sourceTeam) return true;

            if (sourceTeam == Team.Enemy && target is TrafficCar targetCar)
            {
                var sourceCar = source != null ? source.GetComponentInParent<TrafficCar>() : null;
                return sourceCar != targetCar;
            }

            return false;
        }
    }
}
