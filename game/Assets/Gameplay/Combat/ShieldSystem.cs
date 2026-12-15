using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Los 5 escudos/protecciones: energía frontal, burbuja total, blindaje de
    /// chasis, pulso repulsor EMP y égida reparadora. Selección con 1–5 y
    /// activación con Q. Cada uno tiene capacidad, duración y recarga.
    /// Los visuales son compuestos procedurales animados (campo de fuerza con
    /// hexágonos, placas, aros, runas) con aparición, impacto y disolución.
    /// </summary>
    public class ShieldSystem : MonoBehaviour
    {
        public static readonly List<ShieldSystem> All = new List<ShieldSystem>();

        public VehicleHealth owner;
        public ArcadeCarController car;
        public int selectedIndex;
        readonly float[] cooldownUntil = new float[5];

        ShieldDef activeDef;
        ShieldKind activeKind;
        float activeTime;
        float activeDuration;
        float capacity;
        float maxCapacity;
        float damageReduction;
        float hitFlash;
        float rejectFlash;
        float spawnT;
        Color activeColor = CombatMaterials.ColShield;
        Vector3 hitPointLocal;
        Vector3 hitPointWorld;
        bool hasHitPoint;

        // Visual compuesto (raíz con varios renderers y materiales propios).
        GameObject visual;
        readonly List<Material> visualMats = new List<Material>();
        readonly List<Material> forceMats = new List<Material>();
        readonly List<MeshRenderer> visualRendererList = new List<MeshRenderer>();
        readonly List<FieldRing> rings = new List<FieldRing>();
        readonly List<ArmorPlate> plates = new List<ArmorPlate>();
        float fadeT = -1f;
        float fadeDuration = 0.32f;

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        void OnDisable()
        {
            All.Remove(this);
        }

        class FieldRing
        {
            public Transform tr;
            public Vector3 baseScale;
            public Quaternion baseRotation;
            public Vector3 spinAxis;
            public float spinSpeed;
            public float bobAmp;
            public float bobSpeed;
            public float baseY;
        }

        class ArmorPlate
        {
            public Transform tr;
            public Vector3 targetPos;
            public Quaternion targetRot;
            public Vector3 startOffset;
            public Vector3 startEuler;
            public float delay;
            public float bobPhase;
        }

        public ShieldDef CurrentDef { get { return ShieldCatalog.All[Mathf.Clamp(selectedIndex, 0, ShieldCatalog.All.Count - 1)]; } }
        public bool IsActive { get { return activeTime > 0f; } }
        public ShieldKind ActiveKind { get { return activeKind; } }
        public float Capacity01 { get { return maxCapacity > 0.001f ? Mathf.Clamp01(capacity / maxCapacity) : 0f; } }
        public float ActiveRemaining { get { return Mathf.Max(0f, activeTime); } }
        public float RejectFlash { get { return rejectFlash; } }

        public void Configure(VehicleHealth health, ArcadeCarController controller)
        {
            owner = health;
            car = controller;
            for (int i = 0; i < cooldownUntil.Length; i++) cooldownUntil[i] = 0f;
        }

        public void SelectIndex(int i)
        {
            selectedIndex = Mathf.Clamp(i, 0, ShieldCatalog.All.Count - 1);
        }

        public void Cycle()
        {
            selectedIndex = (selectedIndex + 1) % ShieldCatalog.All.Count;
        }

        public float CooldownRemaining(int i)
        {
            return Mathf.Max(0f, cooldownUntil[Mathf.Clamp(i, 0, 4)] - Time.time);
        }

        public float Cooldown01(int i)
        {
            var def = ShieldCatalog.All[Mathf.Clamp(i, 0, 4)];
            if (def.cooldown <= 0.01f) return 0f;
            return Mathf.Clamp01(CooldownRemaining(i) / def.cooldown);
        }

        public bool TryActivate()
        {
            var def = CurrentDef;
            if (def == null) return false;
            if (Time.time < cooldownUntil[selectedIndex])
            {
                rejectFlash = 1f;
                return false;
            }
            if (car != null)
                car.StabilizeForShield();
            if (activeTime > 0f) CancelActiveShield(false);

            activeDef = def;
            activeKind = def.kind;
            activeTime = activeDuration = Mathf.Max(0.2f, def.duration);
            cooldownUntil[selectedIndex] = Time.time + def.cooldown;

            activeColor = def.kind == ShieldKind.RepairAegis ? CombatMaterials.ColHeal
                : (def.kind == ShieldKind.ChassisArmor ? CombatMaterials.ColFire
                    : (def.kind == ShieldKind.Repulsor ? CombatMaterials.ColLightning : CombatMaterials.ColShield));

            if (def.kind == ShieldKind.ChassisArmor)
            {
                damageReduction = def.damageReduction;
                capacity = maxCapacity = 0f;
                SpawnComposite(ShieldKind.ChassisArmor, activeColor);
                VfxSystem.SmokePuff(transform.position + Vector3.up, new Color(0.35f, 0.3f, 0.28f), 1.4f);
                VfxSystem.Shockwave(transform.position, CombatMaterials.ColFire, 4f, 0.45f);
            }
            else if (def.kind == ShieldKind.Repulsor)
            {
                activeTime = 0.05f;
                capacity = maxCapacity = 0f;
                SpawnComposite(ShieldKind.Repulsor, activeColor);
                ApplyRepulsor(def);
            }
            else
            {
                capacity = maxCapacity = Mathf.Max(1f, def.capacity);
                damageReduction = 0f;
                Color c = activeColor;
                if (def.kind == ShieldKind.RepairAegis && def.healAmount > 0f)
                {
                    if (owner != null) owner.Heal(def.healAmount);
                    VfxSystem.HealPulse(transform.position + Vector3.up, CombatMaterials.ColHeal);
                }
                SpawnComposite(def.kind, c);
                Color burst = def.kind == ShieldKind.FrontEnergy ? CombatMaterials.ColShield : c;
                VfxSystem.Shockwave(transform.position, burst, 2.6f, 0.35f);
                VfxSystem.Rune(transform.position + Vector3.up * 0.08f, burst, 3.2f, 0.55f);
            }
            Debug.Log("[ECDS] Escudo activado: " + def.displayName);
            if (owner == null || owner.team == Team.Player)
                CombatStats.ShieldsActivated++;
            return true;
        }

        void ApplyRepulsor(ShieldDef def)
        {
            Vector3 pos = transform.position + Vector3.up * 0.5f;
            VfxSystem.Shockwave(transform.position, CombatMaterials.ColLightning, def.radius, 0.55f);
            VfxSystem.Shockwave(transform.position, CombatMaterials.ColShield, def.radius * 0.6f, 0.4f);
            VfxSystem.Shockwave(transform.position + Vector3.up * 1.2f, CombatMaterials.ColShield, def.radius * 0.35f, 0.3f);
            // Arcos de descarga radiales.
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0.18f, Mathf.Sin(a));
                Vector3 end = transform.position + dir * Mathf.Min(def.radius, 9f) + Vector3.up * 0.6f;
                MagicVfxFactory.LightningArc(pos, end, CombatMaterials.ColLightning, 0.10f);
            }
            CameraShake.Add(0.4f);
            for (int i = 0; i < Damageable.All.Count; i++)
            {
                var d = Damageable.All[i];
                if (d == null || d.IsDead || d == owner ||
                    !Damageable.IsHostile(owner.team, owner.gameObject, d)) continue;
                float dist = Vector3.Distance(pos, d.Center);
                if (dist > def.radius) continue;
                Vector3 dir = d.Center - pos;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.up;
                dir.Normalize();
                d.TakeDamage(30f, Element.Lightning, d.Center, dir, owner != null ? owner.gameObject : gameObject);
                d.ApplyChill(4f, 0.85f);
                Rigidbody rb = d.GetComponentInParent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                    rb.AddExplosionForce(def.force, pos, def.radius, 1.5f, ForceMode.Impulse);
            }
        }

        // ------------------------------------------------------------------
        // Construcción de visuales compuestos
        // ------------------------------------------------------------------
        Material NewField(Color color, float alpha, float hexScale, float strength)
        {
            Material m = CombatMaterials.CreateForceFieldMaterial(color, alpha, hexScale, strength);
            m.SetColor("_EmissionColor", color);
            m.SetFloat("_EmissionStrength", 0.4f);
            m.SetColor("_RimColor", color);
            m.SetFloat("_RimStrength", 0.5f);
            visualMats.Add(m);
            forceMats.Add(m);
            return m;
        }

        Material NewSolid(Color color, Color emission, float emissionStrength, float rim)
        {
            Material m = CombatMaterials.CreateBaseMaterial(null, color, 1f, 1f, 2f);
            m.SetColor("_EmissionColor", emission);
            m.SetFloat("_EmissionStrength", emissionStrength);
            m.SetColor("_RimColor", emission);
            m.SetFloat("_RimStrength", rim);
            m.renderQueue = 2000;
            visualMats.Add(m);
            return m;
        }

        Material NewSprite(string texKind, Color color, float alpha, float emission)
        {
            Material m = CombatMaterials.CreateFxMaterial(CombatMaterials.GetTexture(texKind), color, alpha);
            m.SetColor("_EmissionColor", color);
            m.SetFloat("_EmissionStrength", emission);
            m.SetFloat("_Cull", 0f);
            m.renderQueue = 3050;
            visualMats.Add(m);
            return m;
        }

        GameObject AddVisual(Transform parent, PrimitiveType type, string name, Vector3 pos,
                             Vector3 scale, Quaternion rot, Material mat)
        {
            var go = ProcMesh.Visual(parent, type, name, pos, scale, rot, mat);
            visualRendererList.Add(go.GetComponent<MeshRenderer>());
            return go;
        }

        void AddRing(Transform parent, Vector3 pos, float size, Color color, float emissionStrength,
                     Vector3 spinAxis, float spinSpeed, float bobAmp)
        {
            var mat = NewSprite("ring", color, 0.62f, emissionStrength);
            var go = AddVisual(parent, PrimitiveType.Quad, "FieldRing",
                pos, new Vector3(size, size, 1f), Quaternion.Euler(90f, 0f, 0f), mat);
            rings.Add(new FieldRing
            {
                tr = go.transform,
                baseScale = new Vector3(size, size, 1f),
                baseRotation = Quaternion.Euler(90f, 0f, 0f),
                spinAxis = spinAxis,
                spinSpeed = spinSpeed,
                bobAmp = bobAmp,
                bobSpeed = 1.6f + rings.Count * 0.35f,
                baseY = pos.y
            });
        }

        void SpawnComposite(ShieldKind kind, Color color)
        {
            DestroyVisual();
            spawnT = 0f;
            fadeT = -1f;
            hasHitPoint = false;
            visual = new GameObject("ShieldVisual");
            visual.layer = ProcMesh.VisualLayer;
            visual.transform.SetParent(transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;

            switch (kind)
            {
                case ShieldKind.FrontEnergy:
                {
                    // Doble capa curva + marco energético.
                    var inner = NewField(color, 0.34f, 7.5f, 1.1f);
                    AddVisual(visual.transform, PrimitiveType.Sphere, "FrontDish",
                        new Vector3(0f, 0.95f, 2.35f), new Vector3(3.9f, 2.7f, 1.35f), Quaternion.identity, inner);
                    var outer = NewField(Color.Lerp(color, Color.white, 0.35f), 0.16f, 11f, 0.6f);
                    AddVisual(visual.transform, PrimitiveType.Sphere, "FrontEcho",
                        new Vector3(0f, 0.95f, 2.55f), new Vector3(4.25f, 3.05f, 1.55f), Quaternion.identity, outer);
                    var frameMat = NewSprite("ring", color, 0.55f, 2.4f);
                    AddVisual(visual.transform, PrimitiveType.Quad, "FrontFrame",
                        new Vector3(0f, 0.95f, 2.95f), new Vector3(4.1f, 2.85f, 1f), Quaternion.identity, frameMat);
                    // Costillas horizontales de energía.
                    var ribMat = NewSolid(new Color(0.1f, 0.28f, 0.42f), color, 1.8f, 1.2f);
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 0.28f + i * 0.62f;
                        AddVisual(visual.transform, PrimitiveType.Cube, "FrontRib" + i,
                            new Vector3(0f, y, 2.35f + 0.35f * (1f - i * 0.9f)),
                            new Vector3(3.1f - Mathf.Abs(i - 1) * 0.5f, 0.06f, 0.08f), Quaternion.identity, ribMat);
                    }
                    break;
                }
                case ShieldKind.Bubble:
                {
                    var shell = NewField(color, 0.30f, 9f, 0.95f);
                    AddVisual(visual.transform, PrimitiveType.Sphere, "BubbleShell",
                        new Vector3(0f, 0.85f, 0f), new Vector3(4.1f, 3.3f, 5.3f), Quaternion.identity, shell);
                    var inner = NewField(Color.Lerp(color, Color.white, 0.3f), 0.14f, 5.5f, 0.55f);
                    AddVisual(visual.transform, PrimitiveType.Sphere, "BubbleInner",
                        new Vector3(0f, 0.85f, 0f), new Vector3(3.82f, 3.05f, 4.98f), Quaternion.identity, inner);
                    AddRing(visual.transform, new Vector3(0f, 0.92f, 0f), 4.35f, color, 2.0f,
                        new Vector3(0f, 1f, 0f), 26f, 0.06f);
                    AddRing(visual.transform, new Vector3(0f, 2.15f, 0f), 3.55f, Color.Lerp(color, Color.white, 0.35f), 1.6f,
                        new Vector3(0f, -1f, 0f), -18f, 0.09f);
                    break;
                }
                case ShieldKind.ChassisArmor:
                {
                    var plateMat = NewSolid(new Color(0.28f, 0.15f, 0.09f), CombatMaterials.ColFire, 0.9f, 1.6f);
                    var trimMat = NewSolid(new Color(0.5f, 0.22f, 0.06f), CombatMaterials.ColFire, 2.4f, 1.4f);
                    AddPlate(visual.transform, "FrontPlate", new Vector3(0f, 0.72f, 2.45f),
                        new Vector3(3.0f, 0.28f, 0.34f), Quaternion.Euler(-12f, 0f, 0f),
                        new Vector3(0f, 0.6f, 2.2f), 0f, plateMat);
                    AddPlate(visual.transform, "FrontTrim", new Vector3(0f, 0.5f, 2.62f),
                        new Vector3(2.6f, 0.07f, 0.12f), Quaternion.Euler(-12f, 0f, 0f),
                        new Vector3(0f, 0.5f, 2.2f), 0.05f, trimMat);
                    AddPlate(visual.transform, "RearPlate", new Vector3(0f, 0.75f, -2.5f),
                        new Vector3(2.9f, 0.3f, 0.34f), Quaternion.Euler(10f, 0f, 0f),
                        new Vector3(0f, 0.5f, -2.3f), 0.06f, plateMat);
                    AddPlate(visual.transform, "LeftSide", new Vector3(-1.55f, 0.72f, 0.1f),
                        new Vector3(0.24f, 0.72f, 3.2f), Quaternion.Euler(0f, 0f, 8f),
                        new Vector3(-1.8f, 0.4f, 0f), 0.10f, plateMat);
                    AddPlate(visual.transform, "RightSide", new Vector3(1.55f, 0.72f, 0.1f),
                        new Vector3(0.24f, 0.72f, 3.2f), Quaternion.Euler(0f, 0f, -8f),
                        new Vector3(1.8f, 0.4f, 0f), 0.14f, plateMat);
                    AddPlate(visual.transform, "LeftTrim", new Vector3(-1.70f, 0.35f, 0.1f),
                        new Vector3(0.10f, 0.10f, 2.9f), Quaternion.identity,
                        new Vector3(-1.4f, 0.2f, 0f), 0.16f, trimMat);
                    AddPlate(visual.transform, "RightTrim", new Vector3(1.70f, 0.35f, 0.1f),
                        new Vector3(0.10f, 0.10f, 2.9f), Quaternion.identity,
                        new Vector3(1.4f, 0.2f, 0f), 0.2f, trimMat);
                    AddPlate(visual.transform, "RoofPlate", new Vector3(0f, 1.7f, -0.15f),
                        new Vector3(2.35f, 0.14f, 2.9f), Quaternion.identity,
                        new Vector3(0f, 1.1f, 0f), 0.24f, plateMat);
                    AddPlate(visual.transform, "RoofTrim", new Vector3(0f, 1.78f, 0.55f),
                        new Vector3(1.8f, 0.05f, 0.12f), Quaternion.identity,
                        new Vector3(0f, 1.3f, 0f), 0.26f, trimMat);
                    // Pequeño campo de energía bajo las placas.
                    var under = NewField(color, 0.10f, 7f, 0.4f);
                    AddVisual(visual.transform, PrimitiveType.Sphere, "ArmorField",
                        new Vector3(0f, 0.85f, 0f), new Vector3(3.6f, 2.7f, 4.6f), Quaternion.identity, under);
                    break;
                }
                case ShieldKind.RepairAegis:
                {
                    var shell = NewField(color, 0.28f, 8f, 0.85f);
                    AddVisual(visual.transform, PrimitiveType.Sphere, "AegisShell",
                        new Vector3(0f, 0.85f, 0f), new Vector3(3.7f, 3.0f, 4.85f), Quaternion.identity, shell);
                    AddRing(visual.transform, new Vector3(0f, 0.9f, 0f), 4.05f, color, 2.2f,
                        new Vector3(0f, 1f, 0f), 34f, 0.05f);
                    AddRing(visual.transform, new Vector3(0f, 2.0f, 0f), 3.15f, new Color(0.7f, 1f, 0.75f), 1.8f,
                        new Vector3(0f, -1f, 0f), -22f, 0.08f);
                    var runeMat = NewSprite("rune", color, 0.6f, 2.2f);
                    var floor = AddVisual(visual.transform, PrimitiveType.Quad, "AegisRune",
                        new Vector3(0f, 0.07f, 0f), new Vector3(5.4f, 5.4f, 1f), Quaternion.Euler(90f, 0f, 0f), runeMat);
                    rings.Add(new FieldRing
                    {
                        tr = floor.transform,
                        baseScale = new Vector3(5.4f, 5.4f, 1f),
                        baseRotation = Quaternion.Euler(90f, 0f, 0f),
                        spinAxis = Vector3.forward,
                        spinSpeed = 18f,
                        bobAmp = 0f,
                        bobSpeed = 0f,
                        baseY = 0.07f
                    });
                    break;
                }
                case ShieldKind.Repulsor:
                {
                    var shell = NewField(color, 0.22f, 12f, 1.5f);
                    int r = Mathf.RoundToInt(Mathf.Clamp((activeDef != null ? activeDef.radius : 12f) * 1.5f, 16f, 24f));
                    AddVisual(visual.transform, PrimitiveType.Sphere, "RepulsorShell",
                        new Vector3(0f, 0.8f, 0f), new Vector3(r, r * 0.75f, r), Quaternion.identity, shell);
                    fadeDuration = 0.36f;
                    // El pulso se desvanece en seguida: empieza la disolución tras 0.05 s.
                    spawnT = 0.999f;
                    fadeT = 0.05f;
                    break;
                }
            }
        }

        void AddPlate(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot,
                      Vector3 startOffset, float delay, Material mat)
        {
            var go = AddVisual(parent, PrimitiveType.Cube, name, pos, scale, rot, mat);
            plates.Add(new ArmorPlate
            {
                tr = go.transform,
                targetPos = pos,
                targetRot = rot,
                startOffset = startOffset,
                startEuler = new Vector3(Random.Range(-70f, 70f), Random.Range(-90f, 90f), Random.Range(-50f, 50f)),
                delay = delay,
                bobPhase = delay * 10f
            });
            go.transform.localPosition = pos + startOffset;
        }

        void DestroyVisual()
        {
            if (visual != null) Destroy(visual);
            for (int i = 0; i < visualMats.Count; i++)
                if (visualMats[i] != null) Destroy(visualMats[i]);
            visualMats.Clear();
            forceMats.Clear();
            visualRendererList.Clear();
            rings.Clear();
            plates.Clear();
            visual = null;
            fadeT = -1f;
        }

        void BeginFade()
        {
            if (visual == null) return;
            fadeT = 0f;
            fadeDuration = activeKind == ShieldKind.Repulsor ? 0.36f : 0.32f;
        }

        public void CancelActiveShield() { CancelActiveShield(true); }

        public void CancelActiveShield(bool allowFade)
        {
            activeTime = 0f;
            activeDef = null;
            capacity = 0f;
            maxCapacity = 0f;
            damageReduction = 0f;
            if (allowFade && visual != null) BeginFade();
            else DestroyVisual();
        }

        public void ResetCooldowns()
        {
            for (int i = 0; i < cooldownUntil.Length; i++) cooldownUntil[i] = 0f;
        }

        /// <summary>Devuelve el daño restante tras aplicar la protección activa.</summary>
        public float AbsorbDamage(float amount, Vector3 sourcePos, Vector3 dir)
        {
            if (amount <= 0f) return 0f;
            if (activeTime <= 0f) return amount;

            if (activeKind == ShieldKind.ChassisArmor)
            {
                return amount * (1f - damageReduction);
            }

            if (activeKind == ShieldKind.FrontEnergy)
            {
                Vector3 toSource = sourcePos - transform.position;
                toSource.y = 0f;
                if (toSource.sqrMagnitude > 0.01f)
                {
                    float dot = Vector3.Dot(transform.forward, toSource.normalized);
                    if (dot < -0.15f) return amount; // por detrás no protege
                }
            }

            if (activeKind == ShieldKind.Bubble || activeKind == ShieldKind.FrontEnergy ||
                activeKind == ShieldKind.RepairAegis)
            {
                float absorbed = Mathf.Min(capacity, amount);
                capacity = Mathf.Max(0f, capacity - absorbed);
                amount -= absorbed;
                hitFlash = 1f;
                if (absorbed > 0.5f)
                {
                    Vector3 at = owner != null ? owner.Center : transform.position;
                    Vector3 contact = Vector3.Lerp(at, sourcePos, 0.5f);
                    if (activeKind == ShieldKind.FrontEnergy)
                        contact = transform.position + transform.forward * 2.4f + Vector3.up * 0.95f;
                    hitPointWorld = contact;
                    hitPointLocal = transform.InverseTransformPoint(contact);
                    hasHitPoint = true;
                    VfxSystem.Impact(contact, dir.sqrMagnitude > 0.01f ? -dir.normalized : Vector3.up,
                        CombatMaterials.ColShield, 1.1f);
                    // Chispas del impacto sobre el campo.
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 d = (Random.onUnitSphere + (sourcePos - at).normalized).normalized;
                        VfxSystem.Trail(at + Vector3.up + d * 1.5f, CombatMaterials.ColShield, 0.35f, false);
                    }
                }
                if (capacity <= 0.001f)
                {
                    VfxSystem.Shockwave(transform.position, CombatMaterials.ColShield, 3f, 0.35f);
                    VfxSystem.SmokePuff(transform.position + Vector3.up, new Color(0.6f, 0.8f, 1f), 1.3f);
                    CancelActiveShield(true);
                }
                return Mathf.Max(0f, amount);
            }
            return amount;
        }

        public bool TryFindProjectileIntersection(Projectile projectile, Vector3 from, Vector3 to,
                                                 out float distance, out Vector3 point, out Vector3 normal)
        {
            distance = 0f;
            point = Vector3.zero;
            normal = Vector3.up;
            if (projectile == null || !IsActive || owner == null ||
                !Damageable.IsHostile(projectile.team, projectile.owner, owner))
                return false;

            Vector3 center;
            Vector3 radii;
            float visualScale = visual != null ? Mathf.Max(0.1f, visual.transform.localScale.x) : 1f;
            switch (activeKind)
            {
                case ShieldKind.FrontEnergy:
                    center = new Vector3(0f, 0.95f, 2.4f);
                    radii = new Vector3(2.12f, 1.53f, 0.78f) * visualScale;
                    Vector3 incomingFrom = transform.InverseTransformPoint(from);
                    if (incomingFrom.z <= center.z) return false;
                    break;
                case ShieldKind.Bubble:
                    center = new Vector3(0f, 0.85f, 0f);
                    radii = new Vector3(2.05f, 1.65f, 2.65f) * visualScale;
                    break;
                case ShieldKind.ChassisArmor:
                    center = new Vector3(0f, 0.85f, 0f);
                    radii = new Vector3(1.8f, 1.4f, 2.6f) * visualScale;
                    break;
                case ShieldKind.RepairAegis:
                    center = new Vector3(0f, 0.85f, 0f);
                    radii = new Vector3(1.85f, 1.5f, 2.43f) * visualScale;
                    break;
                case ShieldKind.Repulsor:
                    center = new Vector3(0f, 0.5f, 0f);
                    float radius = activeDef != null ? activeDef.radius : 14f;
                    radii = Vector3.one * Mathf.Max(1f, radius);
                    break;
                default:
                    return false;
            }

            Vector3 scale = transform.lossyScale;
            radii.x += projectile.radius / Mathf.Max(0.01f, Mathf.Abs(scale.x));
            radii.y += projectile.radius / Mathf.Max(0.01f, Mathf.Abs(scale.y));
            radii.z += projectile.radius / Mathf.Max(0.01f, Mathf.Abs(scale.z));

            Vector3 localStart = transform.InverseTransformPoint(from) - center;
            Vector3 localEnd = transform.InverseTransformPoint(to) - center;
            Vector3 origin = new Vector3(localStart.x / radii.x, localStart.y / radii.y, localStart.z / radii.z);
            Vector3 deltaLocal = localEnd - localStart;
            Vector3 delta = new Vector3(deltaLocal.x / radii.x, deltaLocal.y / radii.y, deltaLocal.z / radii.z);
            float c = Vector3.Dot(origin, origin) - 1f;
            float t;
            if (c <= 0f)
            {
                Vector3 startNormal = new Vector3(localStart.x / (radii.x * radii.x),
                    localStart.y / (radii.y * radii.y), localStart.z / (radii.z * radii.z));
                Vector3 worldStartNormal = transform.TransformDirection(startNormal).normalized;
                if (Vector3.Dot(to - from, worldStartNormal) >= 0f) return false;
                t = 0f;
            }
            else
            {
                float a = Vector3.Dot(delta, delta);
                if (a < 0.000001f) return false;
                float b = 2f * Vector3.Dot(origin, delta);
                float discriminant = b * b - 4f * a * c;
                if (discriminant < 0f) return false;
                t = (-b - Mathf.Sqrt(discriminant)) / (2f * a);
                if (t < 0f || t > 1f) return false;
            }

            point = Vector3.Lerp(from, to, t);
            distance = Vector3.Distance(from, point);
            Vector3 localPoint = Vector3.Lerp(localStart, localEnd, t);
            Vector3 localNormal = new Vector3(localPoint.x / (radii.x * radii.x),
                localPoint.y / (radii.y * radii.y), localPoint.z / (radii.z * radii.z));
            normal = transform.TransformDirection(localNormal).normalized;
            return normal.sqrMagnitude > 0.5f;
        }

        public bool DeflectProjectile(Projectile projectile, Vector3 point, Vector3 normal)
        {
            if (projectile == null || !IsActive || owner == null ||
                !Damageable.IsHostile(projectile.team, projectile.owner, owner)) return false;

            float originalDamage = projectile.damage;
            if (activeKind == ShieldKind.Bubble || activeKind == ShieldKind.FrontEnergy ||
                activeKind == ShieldKind.RepairAegis)
            {
                float remainingDamage = AbsorbDamage(originalDamage, point, projectile.velocity);
                if (remainingDamage >= originalDamage - 0.001f) return false;
                if (remainingDamage > 0.001f)
                {
                    float remaining01 = remainingDamage / Mathf.Max(0.001f, originalDamage);
                    projectile.damage = remainingDamage;
                    projectile.explosionDamage *= remaining01;
                    projectile.explosionForce *= remaining01;
                    return false;
                }
            }
            else
            {
                hitFlash = 1f;
                hitPointWorld = point;
                hitPointLocal = transform.InverseTransformPoint(point);
                hasHitPoint = true;
            }

            Vector3 incoming = projectile.velocity.sqrMagnitude > 0.001f
                ? projectile.velocity.normalized : projectile.dir;
            Vector3 reflected = Vector3.Reflect(incoming, normal).normalized;
            if (reflected.sqrMagnitude < 0.5f) return false;

            projectile.team = owner.team;
            projectile.owner = owner.gameObject;
            projectile.velocity = reflected * Mathf.Max(0.1f, projectile.velocity.magnitude);
            projectile.dir = reflected;
            projectile.pos = point + normal * (projectile.radius + 0.04f);
            projectile.prevPos = projectile.pos;
            projectile.color = activeColor;
            if (projectile.hitIds != null) projectile.hitIds.Clear();
            VfxSystem.Impact(point, normal, activeColor, 1.2f);
            return true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (rejectFlash > 0f) rejectFlash = Mathf.Max(0f, rejectFlash - dt * 2.5f);
            if (hitFlash > 0f) hitFlash = Mathf.Max(0f, hitFlash - dt * 3.5f);

            if (activeTime > 0f)
            {
                activeTime -= dt;
                if (activeTime <= 0f)
                {
                    // El pulso repulsor ya tiene su propia disolución en fadeT.
                    if (activeKind == ShieldKind.Repulsor) CancelActiveShield(true);
                    else CancelActiveShield(true);
                }
            }

            if (visual == null) return;
            UpdateVisual(dt);
        }

        void UpdateVisual(float dt)
        {
            spawnT = Mathf.Min(1f, spawnT + dt / 0.28f);
            float t = Time.time;
            float pulse = ProcTween.Pulse(t, 5f);
            float capacity01 = Capacity01;
            bool low = activeTime > 0f && maxCapacity > 0.001f && capacity01 < 0.35f;
            float flicker = low ? (0.55f + 0.45f * Mathf.Sin(t * 28f)) : 1f;

            // Escala de aparición con rebote.
            float spawnScale = Mathf.Lerp(0.25f, 1f, ProcTween.OutBack(spawnT, 1.4f));
            visual.transform.localScale = Vector3.one * Mathf.Max(0.05f, spawnScale);

            // Fade/disolución.
            float fade01 = 0f;
            if (fadeT >= 0f)
            {
                fadeT += dt;
                fade01 = Mathf.Clamp01(fadeT / Mathf.Max(0.05f, fadeDuration));
                if (fade01 >= 1f)
                {
                    DestroyVisual();
                    return;
                }
            }
            float fadeAlpha = 1f - ProcTween.OutCubic(fade01);
            float dissolve = fade01;

            // Aros animados.
            for (int i = 0; i < rings.Count; i++)
            {
                var r = rings[i];
                if (r.tr == null) continue;
                if (r.spinSpeed != 0f)
                    r.tr.Rotate(r.spinAxis * (r.spinSpeed * dt), Space.World);
                if (r.bobAmp > 0f)
                {
                    Vector3 p = r.tr.localPosition;
                    p.y = r.baseY + Mathf.Sin(t * r.bobSpeed + i * 1.7f) * r.bobAmp;
                    r.tr.localPosition = p;
                }
                r.tr.localScale = r.baseScale * (1f + 0.04f * pulse + hitFlash * 0.08f) *
                                  Mathf.Max(0.01f, fadeAlpha * flicker);
            }

            // Placas de blindaje que se acoplan con escalonado.
            for (int i = 0; i < plates.Count; i++)
            {
                var p = plates[i];
                if (p.tr == null) continue;
                float local = Mathf.Clamp01((spawnT * 1.35f - p.delay) / 0.55f);
                float e = ProcTween.OutBack(local, 1.6f);
                Vector3 pos = Vector3.Lerp(p.targetPos + p.startOffset, p.targetPos, e);
                if (local >= 0.98f)
                {
                    pos.y += Mathf.Sin(t * 2.6f + p.bobPhase) * 0.035f;
                    pos.x += Mathf.Sin(t * 2.1f + p.bobPhase * 1.3f) * 0.02f;
                }
                p.tr.localPosition = pos;
                p.tr.localRotation = p.targetRot * Quaternion.Euler(Vector3.Lerp(p.startEuler, Vector3.zero, e));
            }

            // Materiales: campo de fuerza, emisión, impacto y disolución.
            Color c = activeColor;
            Vector3 hitWorld = hasHitPoint ? transform.TransformPoint(hitPointLocal) : Vector3.zero;

            for (int i = 0; i < forceMats.Count; i++)
            {
                var m = forceMats[i];
                if (m == null) continue;
                m.SetColor("_FFColor", c);
                m.SetFloat("_FFStrength", (0.75f + 0.35f * pulse + hitFlash * 1.2f) * fadeAlpha * flicker);
                m.SetFloat("_Dissolve", dissolve * 1.1f);
                m.SetVector("_HitPos", new Vector4(hitWorld.x, hitWorld.y, hitWorld.z, 0f));
                m.SetFloat("_HitStrength", hitFlash * 1.4f * fadeAlpha);
                m.SetFloat("_EmissionStrength", 0.4f + pulse * 0.5f + hitFlash * 2f);
                Color ff = c;
                ff.a = Mathf.Clamp01(0.32f + hitFlash * 0.35f) * fadeAlpha * flicker;
                m.SetColor("_Color", ff);
            }
            // Los materiales opacos (placas) y sprites también se disuelven.
            for (int i = 0; i < visualMats.Count; i++)
            {
                var m = visualMats[i];
                if (m == null || forceMats.Contains(m)) continue;
                m.SetFloat("_Dissolve", dissolve);
            }
        }

        void OnDestroy()
        {
            DestroyVisual();
        }
    }
}
