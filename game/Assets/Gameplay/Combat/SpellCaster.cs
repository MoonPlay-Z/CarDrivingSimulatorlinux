using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Los 6 hechizos (Nova, Tormenta Encadenada, Ola de Escarcha, Corona de
    /// Fuego, Bendición y Singularidad) con coste de maná y recarga individual.
    /// </summary>
    public class SpellCaster : MonoBehaviour
    {
        public CombatRig rig;
        public int selectedIndex;
        readonly float[] cooldownUntil = new float[6];
        float rejectFlash;
        float castFlash;

        static WeaponDef s_infernoDef;
        static WeaponDef s_singularityDef;

        public SpellDef CurrentDef { get { return SpellCatalog.All[Mathf.Clamp(selectedIndex, 0, SpellCatalog.All.Count - 1)]; } }
        public float RejectFlash { get { return rejectFlash; } }
        public float CastFlash { get { return castFlash; } }

        public void Configure(CombatRig owner, SpellDef initial)
        {
            rig = owner;
            selectedIndex = initial != null ? SpellCatalog.IndexOf(initial.id) : 0;
            for (int i = 0; i < cooldownUntil.Length; i++) cooldownUntil[i] = 0f;
        }

        public void Select(int index)
        {
            int n = SpellCatalog.All.Count;
            selectedIndex = ((index % n) + n) % n;
            Debug.Log("[ECDS] Hechizo seleccionado: " + CurrentDef.displayName);
        }

        public void Cycle(int dir)
        {
            Select(selectedIndex + (dir >= 0 ? 1 : -1));
        }

        public float CooldownRemaining(int i)
        {
            return Mathf.Max(0f, cooldownUntil[Mathf.Clamp(i, 0, 5)] - Time.time);
        }

        public float Cooldown01(int i)
        {
            var def = SpellCatalog.All[Mathf.Clamp(i, 0, 5)];
            if (def.cooldown <= 0.01f) return 0f;
            return Mathf.Clamp01(CooldownRemaining(i) / def.cooldown);
        }

        public void ResetCooldowns()
        {
            for (int i = 0; i < cooldownUntil.Length; i++) cooldownUntil[i] = 0f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (rejectFlash > 0f) rejectFlash = Mathf.Max(0f, rejectFlash - dt * 2.5f);
            if (castFlash > 0f) castFlash = Mathf.Max(0f, castFlash - dt * 2.2f);
        }

        public bool TryCast(Vector3 aimPoint)
        {
            var def = CurrentDef;
            if (def == null) return false;
            if (Time.time < cooldownUntil[selectedIndex])
            {
                rejectFlash = 1f;
                return false;
            }
            if (rig.mana == null || !rig.mana.Spend(def.manaCost))
            {
                rejectFlash = 1f;
                Debug.Log("[ECDS] Maná insuficiente para " + def.displayName);
                return false;
            }
            cooldownUntil[selectedIndex] = Time.time + def.cooldown;
            castFlash = 1f;
            if (rig.combatTeam == Team.Player)
                CombatStats.SpellsCast++;
            // Animación de lanzamiento: retroceso del arma/varita y pulso en el suelo.
            if (rig.weapons != null && rig.weapons.visual != null && rig.weapons.visual.animator != null)
                rig.weapons.visual.animator.Fire(0.9f);
            Color castColor = SpellColor(def.kind);
            VfxSystem.Rune(rig.transform.position + Vector3.up * 0.1f, castColor, 2.2f, 0.55f);
            Execute(def, aimPoint);
            Debug.Log("[ECDS] Hechizo lanzado: " + def.displayName + " | maná=" + Mathf.RoundToInt(rig.mana.mana));
            return true;
        }

        static Color SpellColor(SpellKind kind)
        {
            switch (kind)
            {
                case SpellKind.ChainLightning: return CombatMaterials.ColLightning;
                case SpellKind.FrostNova: return CombatMaterials.ColFrost;
                case SpellKind.Inferno: return CombatMaterials.ColFire;
                case SpellKind.Blessing: return CombatMaterials.ColHeal;
                case SpellKind.Singularity: return CombatMaterials.ColArcane;
                default: return CombatMaterials.ColArcane;
            }
        }

        Vector3 GroundPoint(Vector3 around, float maxRange, bool clampToRange)
        {
            Vector3 carPos = rig.transform.position;
            Vector3 flat = around - carPos;
            flat.y = 0f;
            if (flat.magnitude < 1.5f)
            {
                flat = rig.transform.forward * 6f;
                flat.y = 0f;
            }
            if (clampToRange && flat.magnitude > maxRange)
                flat = flat.normalized * maxRange;
            Vector3 probe = carPos + flat;
            RaycastHit[] hits = Physics.RaycastAll(probe + Vector3.up * 28f, Vector3.down, 70f,
                                                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits != null && hits.Length > 0)
            {
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < hits.Length; i++)
                {
                    var col = hits[i].collider;
                    if (col == null) continue;
                    if (col.transform.IsChildOf(rig.transform)) continue;
                    return hits[i].point;
                }
            }
            probe.y = carPos.y;
            return probe;
        }

        void Execute(SpellDef def, Vector3 aimPoint)
        {
            Vector3 carPos = rig.transform.position;
            Vector3 groundPos = carPos + Vector3.up * 0.35f;
            // El vehículo del jugador nunca recibe sus propias explosiones.
            GameObject owner = rig.gameObject;
            Color elemColor = SpellColor(def.kind);

            // Anillo de objetivo en el suelo antes del efecto principal.
            if (def.kind == SpellKind.FrostNova || def.kind == SpellKind.Singularity)
            {
                Vector3 targetGround = GroundPoint(aimPoint, def.kind == SpellKind.Singularity ? 48f : 26f, true);
                VfxSystem.Rune(targetGround + Vector3.up * 0.06f, elemColor,
                    def.kind == SpellKind.Singularity ? 6f : def.radius * 0.55f, 0.8f);
            }
            else if (def.kind == SpellKind.ChainLightning && rig.AimedEnemy != null)
            {
                VfxSystem.Rune(GroundPoint(rig.AimedEnemy.transform.position, 200f, false) + Vector3.up * 0.06f,
                    elemColor, 2.4f, 0.5f);
            }

            switch (def.kind)
            {
                case SpellKind.Nova:
                {
                    MagicVfxFactory.ArcaneNova(groundPos, def.radius);
                    ExplosionSystem.Explode(groundPos, def.radius, def.damage, def.force, rig.combatTeam, Element.Arcane, owner);
                    ShakePlayer(0.35f);
                    break;
                }
                case SpellKind.ChainLightning:
                {
                    Vector3 from = carPos + Vector3.up * 1.4f;
                    float damage = def.damage;
                    var hit = new HashSet<Damageable>();
                    Damageable next = null;
                    if (rig.AimedEnemy != null && !rig.AimedEnemy.IsDead &&
                        (rig.AimedEnemy.Center - carPos).sqrMagnitude <= 45f * 45f)
                    {
                        next = rig.AimedEnemy;
                    }
                    if (next == null)
                        next = PickChainTarget(from, def.radius, hit, rig.combatTeam);
                    if (next == null)
                    {
                        Vector3 end = aimPoint;
                        if ((end - from).sqrMagnitude < 4f) end = from + rig.transform.forward * 18f;
                        MagicVfxFactory.LightningArc(from, end, CombatMaterials.ColLightning, 0.18f);
                        VfxSystem.LightningFlashPass(from, end);
                        VfxSystem.Impact(end, Vector3.up, CombatMaterials.ColLightning, 0.8f);
                        break;
                    }
                    Vector3 node = from;
                    int jumps = 0;
                    while (next != null && jumps < Mathf.Max(1, def.chains))
                    {
                        Vector3 target = next.Center;
                        if (jumps == 0) VfxSystem.LightningFlashPass(node, target);
                        MagicVfxFactory.LightningArc(node, target, CombatMaterials.ColLightning, 0.20f - jumps * 0.015f);
                        Vector3 hitDir = (target - node).sqrMagnitude > 0.01f ? (target - node).normalized : Vector3.up;
                        next.TakeDamage(damage, Element.Lightning, target, hitDir, owner);
                        VfxSystem.Impact(target, -hitDir, CombatMaterials.ColLightning, 1.0f);
                        hit.Add(next);
                        node = target;
                        damage *= 0.82f;
                        jumps++;
                        next = PickChainTarget(node, 10f + def.radius * 0.4f, hit, rig.combatTeam);
                    }
                    ShakePlayer(0.2f);
                    break;
                }
                case SpellKind.FrostNova:
                {
                    Vector3 center = GroundPoint(aimPoint, 26f, true) + Vector3.up * 0.35f;
                    MagicVfxFactory.FrostNova(center, def.radius);
                    ExplosionSystem.Explode(center, def.radius, def.damage, def.force, rig.combatTeam, Element.Frost, owner);
                    for (int i = 0; i < Damageable.All.Count; i++)
                    {
                        var d = Damageable.All[i];
                        if (d == null || d.IsDead || d.team == rig.combatTeam || d.team == Team.Neutral) continue;
                        if ((d.Center - center).sqrMagnitude <= def.radius * def.radius)
                            d.ApplyChill(Mathf.Max(2f, def.duration), 0.65f);
                    }
                    ShakePlayer(0.25f);
                    break;
                }
                case SpellKind.Inferno:
                {
                    MagicVfxFactory.InfernoBurst(groundPos);
                    var orbDef = GetInfernoDef();
                    int count = 12;
                    Vector3 origin = carPos + Vector3.up * 1.6f;
                    for (int i = 0; i < count; i++)
                    {
                        Vector3 dir = Quaternion.AngleAxis(i * 30f, Vector3.up) * rig.transform.forward;
                        dir = (dir + Vector3.up * 0.10f).normalized;
                        ProjectileManager.Spawn(orbDef, origin + dir * 0.8f, dir, rig.combatTeam, owner, 1f, 1f);
                    }
                    ShakePlayer(0.3f);
                    break;
                }
                case SpellKind.Blessing:
                {
                    if (rig.health != null)
                    {
                        rig.health.Heal(180f);
                        rig.health.burnTime = 0f;
                        rig.health.burnDps = 0f;
                    }
                    MagicVfxFactory.HealAura(groundPos);
                    CameraShake.Add(0.1f);
                    break;
                }
                case SpellKind.Singularity:
                {
                    var orbDef = GetSingularityDef();
                    Vector3 target = GroundPoint(aimPoint, 48f, true);
                    Vector3 origin = carPos + Vector3.up * 1.6f + rig.transform.forward * 2.2f;
                    Vector3 aimAt = target + Vector3.up * 0.6f;
                    Vector3 dir = aimAt - origin;
                    if (dir.sqrMagnitude < 4f)
                    {
                        target = carPos + rig.transform.forward * 10f;
                        dir = target + Vector3.up * 0.6f - origin;
                    }
                    dir.Normalize();
                    float dist = Vector3.Distance(origin, target);
                    float speed = Mathf.Clamp(dist / 1.05f, 18f, 46f);
                    orbDef.projectileSpeed = speed;
                    orbDef.projectileLifetime = 1.2f;
                    MagicVfxFactory.GravityCollapse(carPos + Vector3.up * 0.35f + rig.transform.forward * 1.2f, 3.5f);
                    ProjectileManager.Spawn(orbDef, origin, dir, rig.combatTeam, owner, 1f, 1f, target);
                    ShakePlayer(0.25f);
                    break;
                }
            }
        }

        void ShakePlayer(float intensity)
        {
            if (rig.combatTeam == Team.Player)
                CameraShake.Add(intensity);
        }

        static Damageable PickChainTarget(Vector3 from, float radius, HashSet<Damageable> exclude,
                                          Team sourceTeam)
        {
            Damageable best = null;
            float bestSqr = radius * radius;
            for (int i = 0; i < Damageable.All.Count; i++)
            {
                var d = Damageable.All[i];
                if (d == null || d.IsDead || d.team == sourceTeam ||
                    d.team == Team.Neutral || exclude.Contains(d)) continue;
                float sqr = (d.Center - from).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = d;
                }
            }
            return best;
        }

        static WeaponDef GetInfernoDef()
        {
            if (s_infernoDef != null) return s_infernoDef;
            s_infernoDef = new WeaponDef
            {
                id = "spell_inferno_orb", displayName = "Bola de fuego", magic = true,
                element = Element.Fire, kind = ProjectileKind.Fireball,
                damage = 14f, fireInterval = 0.5f, manaCost = 0f, spread = 0f,
                projectileSpeed = 32f, projectileRadius = 0.28f, range = 60f, recoil = 0f,
                explosive = true, explosionRadius = 3.6f, explosionDamage = 26f, explosionForce = 4f,
                burn = 2.5f, projectileLifetime = 3.2f, trailInterval = 0.6f, trailSize = 0.3f
            };
            return s_infernoDef;
        }

        static WeaponDef GetSingularityDef()
        {
            if (s_singularityDef != null) return s_singularityDef;
            s_singularityDef = new WeaponDef
            {
                id = "spell_singularity_orb", displayName = "Singularidad", magic = true,
                element = Element.Arcane, kind = ProjectileKind.GravityOrb,
                damage = 20f, fireInterval = 1f, manaCost = 0f, spread = 0f,
                projectileSpeed = 17f, projectileRadius = 0.5f, range = 90f, recoil = 0f,
                explosive = true, explosionRadius = 9f, explosionDamage = 120f, explosionForce = 18f,
                gravityPull = 14f, gravityRadius = 10f, projectileLifetime = 1.8f,
                trailInterval = 1.0f, trailSize = 0.5f
            };
            return s_singularityDef;
        }
    }
}
