using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    public enum WallVariant { TierraRecta, TierraArco, TierraRampa, HieloRecta, HieloCupula, FuegoRecta }

    public class WallDef
    {
        public string displayName;
        public string description;
        public WallVariant variant;
        public Element element;
        public float health;
        public float duration;
        public float length;
        public float height;
        public float thickness;
        public float cooldown;
    }

    public static class EarthWallCatalog
    {
        public static readonly List<WallDef> All = new List<WallDef>
        {
            new WallDef
            {
                displayName = "Muro de Tierra", description = "Muro recto de tierra y piedra que bloquea balas y vehículos.",
                variant = WallVariant.TierraRecta, element = Element.Earth, health = 320f, duration = 16f,
                length = 7.5f, height = 2.6f, thickness = 0.9f, cooldown = 1.2f
            },
            new WallDef
            {
                displayName = "Media Luna de Tierra", description = "Barrera curva que cubre el frente del vehículo.",
                variant = WallVariant.TierraArco, element = Element.Earth, health = 380f, duration = 15f,
                length = 8.5f, height = 2.8f, thickness = 0.85f, cooldown = 1.6f
            },
            new WallDef
            {
                displayName = "Rampa de Tierra", description = "Rampa sólida para saltar sobre obstáculos o muros.",
                variant = WallVariant.TierraRampa, element = Element.Earth, health = 260f, duration = 14f,
                length = 6.5f, height = 1.8f, thickness = 5.2f, cooldown = 1.5f
            },
            new WallDef
            {
                displayName = "Muro de Hielo", description = "Barrera de hielo translúcida que ralentiza al contacto.",
                variant = WallVariant.HieloRecta, element = Element.Frost, health = 240f, duration = 13f,
                length = 7.5f, height = 2.9f, thickness = 0.8f, cooldown = 1.4f
            },
            new WallDef
            {
                displayName = "Cúpula de Hielo", description = "Cúpula helada que envuelve y protege una zona.",
                variant = WallVariant.HieloCupula, element = Element.Frost, health = 300f, duration = 12f,
                length = 6.5f, height = 3.2f, thickness = 0.7f, cooldown = 1.8f
            },
            new WallDef
            {
                displayName = "Muro de Fuego", description = "Barrera ardiente que quema a los enemigos cercanos.",
                variant = WallVariant.FuegoRecta, element = Element.Fire, health = 200f, duration = 10f,
                length = 7.5f, height = 2.6f, thickness = 0.7f, cooldown = 1.6f
            }
        };
    }

    /// <summary>Vida del muro mágico; aparece con rebote, parpadea y se disuelve.</summary>
    public class WallHealth : Damageable
    {
        public EarthAbility owner;
        public int index;
        public float remaining;
        Material matA, matB, forceMat;
        readonly List<Material> mats = new List<Material>();
        float dissolve;
        float spawnT;
        float flash;
        float baseEmissionA = 0.4f;
        float baseEmissionB = 1.8f;
        float particleTimer;
        bool dissolving;
        BoxCollider solidBarrier;
        Vector3 solidBarrierBaseSize;

        class WallPiece
        {
            public Transform tr;
            public Vector3 basePos;
            public Vector3 baseScale;
            public Quaternion baseRot;
            public float delay;
            public float rise;
        }

        readonly List<WallPiece> pieces = new List<WallPiece>();

        public void Configure(EarthAbility ability, int idx, WallDef def, Material a, Material b, Material field)
        {
            owner = ability;
            index = idx;
            team = owner != null && owner.rig != null ? owner.rig.combatTeam : Team.Player;
            maxHealth = def.health;
            health = maxHealth;
            remaining = def.duration;
            displayName = def.displayName;
            matA = a;
            matB = b;
            forceMat = field;
            mats.Clear();
            if (a != null) mats.Add(a);
            if (b != null) mats.Add(b);
            if (field != null) mats.Add(field);
            baseEmissionA = a != null ? a.GetFloat("_EmissionStrength") : 0.4f;
            baseEmissionB = b != null ? b.GetFloat("_EmissionStrength") : 1.8f;
            spawnT = 0f;
        }

        public void AddOwnedMat(Material m)
        {
            if (m != null && !mats.Contains(m)) mats.Add(m);
        }

        public void SetSolidBarrier(BoxCollider collider)
        {
            solidBarrier = collider;
            if (solidBarrier == null) return;
            solidBarrierBaseSize = solidBarrier.size;
            solidBarrier.enabled = false;
        }

        public void RegisterPiece(GameObject go, float delay, bool animated = true)
        {
            if (go == null) return;
            pieces.Add(new WallPiece
            {
                tr = go.transform,
                basePos = go.transform.localPosition,
                baseScale = go.transform.localScale,
                baseRot = go.transform.localRotation,
                delay = delay,
                rise = animated ? Random.Range(0.5f, 1.4f) : 0f
            });
            if (animated)
            {
                go.transform.localPosition = go.transform.localPosition - Vector3.up * (0.8f + delay * 1.2f);
                go.transform.localScale = go.transform.localScale * 0.12f;
            }
        }

        void DestroyOwnedMaterials()
        {
            for (int i = 0; i < mats.Count; i++)
                if (mats[i] != null) Destroy(mats[i]);
            mats.Clear();
            matA = matB = forceMat = null;
        }

        protected override void Update()
        {
            base.Update();
            float dt = Time.deltaTime;
            if (surfaceDamageCooldown > 0f) surfaceDamageCooldown -= dt;
            if (!IsDead)
            {
                remaining -= dt;
                if (remaining <= 0f)
                {
                    health = 0f;
                    IsDead = true;
                    Die(Element.Arcane, Center, Vector3.up, null);
                }
            }

            // Aparición escalonada con rebote.
            if (spawnT < 1f)
            {
                spawnT = Mathf.Min(1f, spawnT + dt / 0.34f);
                for (int i = 0; i < pieces.Count; i++)
                {
                    var p = pieces[i];
                    if (p.tr == null) continue;
                    float local = Mathf.Clamp01((spawnT * 1.25f - p.delay) / 0.7f);
                    float e = ProcTween.OutBack(local, 1.9f);
                    float settle = Mathf.Clamp01(local);
                    p.tr.localPosition = p.basePos + Vector3.down * p.rise * (1f - e);
                    p.tr.localScale = p.baseScale * Mathf.Lerp(0.12f, 1f, e);
                    p.tr.localRotation = p.baseRot * Quaternion.Euler(0f, 0f,
                        Mathf.Sin(local * Mathf.PI * 2f) * 3.5f * (1f - settle));
                }
            }

            if (solidBarrier != null)
            {
                float growth = Mathf.Clamp01(ProcTween.OutBack(spawnT, 1.9f));
                solidBarrier.size = new Vector3(solidBarrierBaseSize.x,
                    solidBarrierBaseSize.y * growth, solidBarrierBaseSize.z);
                solidBarrier.center = new Vector3(solidBarrier.center.x,
                    solidBarrierBaseSize.y * growth * 0.5f, solidBarrier.center.z);
                solidBarrier.enabled = !IsDead && !dissolving && growth > 0.02f;
            }

            if (flash > 0f) flash = Mathf.Max(0f, flash - dt * 4f);

            // Parpadeo con poco tiempo restante.
            bool low = !IsDead && remaining < 2.6f;
            float blink = low ? 0.55f + 0.45f * Mathf.Sin(Time.time * 18f) : 1f;
            if (matA != null)
                matA.SetFloat("_EmissionStrength", baseEmissionA + flash * 1.2f);
            if (matB != null)
                matB.SetFloat("_EmissionStrength", (baseEmissionB + flash * 3f) * blink);
            if (forceMat != null)
            {
                forceMat.SetFloat("_FFStrength", (0.65f + 0.25f * Mathf.Sin(Time.time * 4f) + flash * 1.2f) * blink);
                forceMat.SetFloat("_Dissolve", Mathf.Clamp01(dissolve));
            }

            if (dissolving)
            {
                dissolve += dt * 2.4f;
                if (matA != null) matA.SetFloat("_Dissolve", Mathf.Clamp01(dissolve));
                if (matB != null) matB.SetFloat("_Dissolve", Mathf.Clamp01(dissolve));
                particleTimer -= dt;
                if (particleTimer <= 0f)
                {
                    particleTimer = 0.09f;
                    Color pc = GetElementColor();
                    Vector3 at = Center + Random.insideUnitSphere * 1.2f;
                    if (pc != CombatMaterials.ColFrost)
                        VfxSystem.SmokePuff(at, new Color(0.55f, 0.5f, 0.42f), 1.0f);
                    else
                        VfxSystem.Trail(at, pc, 0.6f, false);
                    VfxSystem.Impact(at, Vector3.up, pc, 0.7f);
                }
                if (dissolve >= 1f)
                {
                    if (owner != null) owner.RemoveWall(index);
                    DestroyOwnedMaterials();
                    Destroy(gameObject);
                }
            }
        }

        Color GetElementColor()
        {
            if (name.Contains("Hielo")) return CombatMaterials.ColFrost;
            if (name.Contains("Fuego")) return CombatMaterials.ColFire;
            return CombatMaterials.ColEarth;
        }

        protected override void OnDamaged(float amount, Element element, Vector3 point, Vector3 dir, GameObject source)
        {
            flash = 1f;
            if (surfaceDamageCooldown <= 0f)
            {
                surfaceDamageCooldown = 0.08f;
                VfxSystem.Impact(point, dir.sqrMagnitude > 0.01f ? -dir : Vector3.up,
                    CombatMaterials.ElementColor(element), 0.9f);
                VfxSystem.SmokePuff(point, new Color(0.5f, 0.46f, 0.4f), 0.7f);
            }
        }

        float surfaceDamageCooldown;

        protected override void Die(Element element, Vector3 point, Vector3 dir, GameObject source)
        {
            if (dissolving) return;
            dissolving = true;
            dissolve = 0f;
            surfaceDamageCooldown = 999f;
            VfxSystem.SmokePuff(Center, new Color(0.55f, 0.5f, 0.45f), 1.6f);
            VfxSystem.Shockwave(transform.position, GetElementColor(), 3.5f, 0.35f);
            Collider[] cols = GetComponentsInChildren<Collider>();
            for (int i = 0; i < cols.Length; i++) if (cols[i] != null) Destroy(cols[i]);
            if (owner != null) owner.NotifyBroken(index);
        }

        void OnDestroy()
        {
            DestroyOwnedMaterials();
        }
    }

    /// <summary>
    /// Habilidad de manipulación de tierra/hielo/fuego: colocación por raycast,
    /// máximo 3 muros activos, vida y duración limitadas, H alterna variante.
    /// </summary>
    public class EarthAbility : MonoBehaviour
    {
        public CombatRig rig;
        public int selectedVariant;
        public readonly List<GameObject> activeWalls = new List<GameObject>();
        readonly List<int> activeIds = new List<int>();

        float nextPlaceTime;
        int idCounter;
        float rejectFlash;

        public WallDef CurrentDef { get { return EarthWallCatalog.All[Mathf.Clamp(selectedVariant, 0, EarthWallCatalog.All.Count - 1)]; } }
        public float RejectFlash { get { return rejectFlash; } }
        public int ActiveCount { get { return activeWalls.Count; } }
        public float CooldownRemaining { get { return Mathf.Max(0f, nextPlaceTime - Time.time); } }

        public void Cycle(int dir)
        {
            int n = EarthWallCatalog.All.Count;
            selectedVariant = (selectedVariant + (dir >= 0 ? 1 : n - 1)) % n;
            Debug.Log("[ECDS] Variante de muro: " + CurrentDef.displayName);
        }

        public void Select(int idx)
        {
            selectedVariant = Mathf.Clamp(idx, 0, EarthWallCatalog.All.Count - 1);
        }

        public void ResetState()
        {
            for (int i = 0; i < activeWalls.Count; i++)
                if (activeWalls[i] != null) Destroy(activeWalls[i]);
            activeWalls.Clear();
            activeIds.Clear();
        }

        public bool TryPlace(Vector3 at, Quaternion facing)
        {
            if (Time.time < nextPlaceTime)
            {
                rejectFlash = 1f;
                return false;
            }
            var def = CurrentDef;
            nextPlaceTime = Time.time + def.cooldown;
            if (rig == null || rig.combatTeam == Team.Player)
                CombatStats.WallsPlaced++;

            // Máximo 3 muros activos: se retira el más antiguo.
            while (activeIds.Count >= 3)
            {
                int oldId = activeIds[0];
                activeIds.RemoveAt(0);
                GameObject old = activeWalls[0];
                activeWalls.RemoveAt(0);
                if (old != null) Destroy(old);
            }

            int id = idCounter++;
            GameObject wall = BuildWall(def, at, facing, id);
            activeWalls.Add(wall);
            activeIds.Add(id);
            Color ec = CombatMaterials.ElementColor(def.element);
            if (def.element == Element.Earth)
                VfxSystem.EarthBendingAttack(at + Vector3.up * 1.1f + facing * Vector3.forward * 0.3f,
                    def.length * 0.72f);
            VfxSystem.Rune(at, ec, Mathf.Max(2f, def.length * 0.45f), 0.8f);
            VfxSystem.Shockwave(at, ec, Mathf.Max(2.5f, def.length * 0.55f), 0.35f);
            // Polvo, escarcha o chispas alrededor del muro al materializarse.
            int puffs = def.variant == WallVariant.HieloCupula ? 8 : 5;
            for (int i = 0; i < puffs; i++)
            {
                float t = puffs > 1 ? i / (float)(puffs - 1) - 0.5f : 0f;
                Vector3 side = facing * Vector3.right;
                Vector3 p = at + side * (t * def.length) + Vector3.up * 0.25f;
                if (def.element == Element.Earth)
                    VfxSystem.SmokePuff(p, new Color(0.52f, 0.42f, 0.3f), 1.0f + Random.value * 0.5f);
                else if (def.element == Element.Frost)
                    VfxSystem.Trail(p + Vector3.up * 0.6f, CombatMaterials.ColFrost, 0.55f, false);
                else
                {
                    VfxSystem.Trail(p, CombatMaterials.ColFire, 0.5f, false);
                    VfxSystem.Impact(p, Vector3.up, ec, 0.6f);
                }
            }
            Debug.Log("[ECDS] Muro colocado: " + def.displayName + " en " + at.ToString("F1") +
                      " | activos=" + activeIds.Count);
            return true;
        }

        public void NotifyBroken(int wallId)
        {
            int idx = activeIds.IndexOf(wallId);
            if (idx >= 0)
            {
                activeIds.RemoveAt(idx);
                if (idx < activeWalls.Count) activeWalls.RemoveAt(idx);
            }
        }

        public void RemoveWall(int wallId)
        {
            int idx = activeIds.IndexOf(wallId);
            if (idx >= 0)
            {
                activeIds.RemoveAt(idx);
                if (idx < activeWalls.Count) activeWalls.RemoveAt(idx);
            }
        }

        Material ElementMat(Element element, bool glow)
        {
            Color c = CombatMaterials.ElementColor(element);
            Color baseCol;
            Color emission;
            float em;
            float rim;
            if (element == Element.Earth)
            {
                baseCol = glow ? new Color(0.30f, 0.19f, 0.10f) : new Color(0.46f, 0.31f, 0.17f);
                emission = glow ? new Color(0.55f, 0.38f, 0.2f) : new Color(0.12f, 0.08f, 0.04f);
                em = glow ? 0.35f : 0.05f;
                rim = glow ? 0.6f : 0.3f;
            }
            else if (element == Element.Frost)
            {
                baseCol = glow ? new Color(0.62f, 0.90f, 1f) : new Color(0.30f, 0.62f, 0.86f);
                emission = c;
                em = glow ? 1.15f : 0.35f;
                rim = glow ? 0.9f : 0.6f;
            }
            else
            {
                baseCol = glow ? new Color(1f, 0.55f, 0.16f) : new Color(0.62f, 0.18f, 0.05f);
                emission = c;
                em = glow ? 1.6f : 0.9f;
                rim = glow ? 0.9f : 0.6f;
            }
            var m = CombatMaterials.CreateBaseMaterial(null, baseCol, 1f, 1f, 2f);
            m.SetColor("_EmissionColor", emission);
            m.SetFloat("_EmissionStrength", em);
            m.SetColor("_RimColor", c);
            m.SetFloat("_RimStrength", rim);
            // Los muros de hielo (Frost) se convierten en translúcidos con
            // textura de hielo procedural (grietas + bump).
            if (element == Element.Frost)
                VisualUpgrade.SetupIceMaterial(m);
            return m;
        }

        GameObject BuildWall(WallDef def, Vector3 pos, Quaternion facing, int id)
        {
            var root = new GameObject("Wall_" + def.variant + "_" + id);
            root.transform.SetPositionAndRotation(pos, facing);
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            Material main = ElementMat(def.element, false);
            Material accent = ElementMat(def.element, true);
            Material field = null;
            if (def.variant == WallVariant.HieloCupula)
            {
                field = CombatMaterials.CreateForceFieldMaterial(CombatMaterials.ColFrost, 0.28f, 8f, 0.8f);
                field.renderQueue = 3050;
            }
            // Vapor de hielo en la base del muro.
            if (def.variant == WallVariant.HieloRecta || def.variant == WallVariant.HieloCupula)
                ECDS.IceSteam.Ensure(root);

            var health = root.AddComponent<WallHealth>();
            health.Configure(this, id, def, main, accent, field);

            switch (def.variant)
            {
                case WallVariant.TierraRecta:
                    BuildStraight(root.transform, def, main, accent, false, health);
                    break;
                case WallVariant.TierraArco:
                    BuildArc(root.transform, def, main, accent, 7, 110f, health);
                    break;
                case WallVariant.TierraRampa:
                    BuildRamp(root.transform, def, main, accent, health);
                    break;
                case WallVariant.HieloRecta:
                    BuildStraight(root.transform, def, main, accent, true, health);
                    break;
                case WallVariant.HieloCupula:
                    BuildDome(root.transform, def, main, accent, field, health);
                    break;
                case WallVariant.FuegoRecta:
                    BuildFireWall(root.transform, def, main, accent, health);
                    break;
            }
            return root;
        }

        void BuildStraight(Transform root, WallDef def, Material main, Material accent, bool ice, WallHealth health)
        {
            var barrier = root.gameObject.AddComponent<BoxCollider>();
            barrier.center = new Vector3(0f, def.height * 0.5f, 0f);
            barrier.size = new Vector3(def.length, def.height, def.thickness);
            health.SetSolidBarrier(barrier);

            int blocks = 5;
            float bw = def.length / blocks;
            for (int i = 0; i < blocks; i++)
            {
                float x = (i - (blocks - 1) * 0.5f) * bw;
                float h = def.height * (0.82f + 0.14f * Mathf.Sin(i * 1.7f));
                var block = ProcMesh.Physical(root, PrimitiveType.Cube, "Block" + i,
                    new Vector3(x, h * 0.5f, 0f),
                    new Vector3(bw * 0.96f, h, def.thickness),
                    i % 2 == 0 ? Quaternion.Euler(0f, 0f, 1.5f) : Quaternion.Euler(0f, 0f, -1.5f),
                    i % 3 == 0 ? accent : main);
                health.RegisterPiece(block, i * 0.07f);
            }
            if (!ice)
            {
                var cap = ProcMesh.Physical(root, PrimitiveType.Cube, "Cap", new Vector3(0f, def.height + 0.08f, 0f),
                    new Vector3(def.length * 0.9f, 0.22f, def.thickness * 1.2f), Quaternion.Euler(0f, 0f, 1.2f), main);
                health.RegisterPiece(cap, 0.3f);
            }
            else
            {
                // Carámbanos decorativos en la cresta.
                for (int i = 0; i < 5; i++)
                {
                    float x = (i - 2f) * bw;
                    var spike = ProcMesh.Physical(root, PrimitiveType.Cube, "IceSpike" + i,
                        new Vector3(x, def.height + 0.25f, 0f),
                        new Vector3(bw * 0.32f, 0.75f, def.thickness * 0.55f),
                        Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * 9f), accent);
                    health.RegisterPiece(spike, 0.25f + i * 0.04f);
                }
            }
        }

        void BuildArc(Transform root, WallDef def, Material main, Material accent, int segs, float arcDeg, WallHealth health)
        {
            float radius = def.length * 0.55f;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)(segs - 1) - 0.5f) * arcDeg;
                float rad = a * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Sin(rad) * radius, def.height * 0.5f, Mathf.Cos(rad) * radius - radius * 0.35f);
                float segLen = (def.length / segs) * 1.22f;
                var seg = new GameObject("ArcSeg" + i);
                seg.transform.SetParent(root, false);
                seg.transform.localPosition = p;
                seg.transform.localRotation = Quaternion.Euler(0f, a, 0f);
                var body = ProcMesh.Physical(seg.transform, PrimitiveType.Cube, "Body",
                    Vector3.zero, new Vector3(segLen, def.height, def.thickness),
                    Quaternion.identity, i % 2 == 0 ? main : accent);
                var top = ProcMesh.Physical(seg.transform, PrimitiveType.Cube, "Top",
                    new Vector3(0f, def.height * 0.52f, 0f),
                    new Vector3(segLen * 0.85f, 0.25f, def.thickness * 1.3f), Quaternion.identity, accent);
                health.RegisterPiece(seg, i * 0.055f);
                health.RegisterPiece(top, 0.2f + i * 0.055f);
            }
        }

        void BuildRamp(Transform root, WallDef def, Material main, Material accent, WallHealth health)
        {
            float angle = 17f;
            float len = def.length;
            var ramp = ProcMesh.Physical(root, PrimitiveType.Cube, "Ramp",
                new Vector3(0f, def.length * Mathf.Sin(angle * Mathf.Deg2Rad) * 0.5f + 0.15f, 0f),
                new Vector3(len, 0.55f, def.length),
                Quaternion.Euler(-angle, 0f, 0f), main);
            ramp.name = "RampBody";
            health.RegisterPiece(ramp, 0f);
            for (int i = 0; i < 4; i++)
            {
                float t = i / 3f;
                float y = Mathf.Lerp(0.35f, def.length * Mathf.Sin(angle * Mathf.Deg2Rad), t) + 0.18f;
                float z = Mathf.Lerp(-def.length * 0.35f, def.length * 0.38f, t);
                var grip = ProcMesh.Visual(root, PrimitiveType.Cube, "Grip" + i, new Vector3(0f, y, z),
                    new Vector3(def.length * 0.82f, 0.08f, 0.35f),
                    Quaternion.Euler(-angle, 0f, 0f), accent);
                health.RegisterPiece(grip, 0.15f + i * 0.06f);
            }
            // Bloque de apoyo trasero.
            var support = ProcMesh.Physical(root, PrimitiveType.Cube, "Support",
                new Vector3(0f, 0.45f, -def.length * 0.4f),
                new Vector3(def.length * 0.9f, 0.9f, 1.2f), Quaternion.identity, main);
            health.RegisterPiece(support, 0.12f);
        }

        void BuildDome(Transform root, WallDef def, Material main, Material accent, Material field, WallHealth health)
        {
            float radius = def.length * 0.62f;
            int segs = 10;
            for (int i = 0; i < segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(a) * radius, def.height * 0.45f, Mathf.Sin(a) * radius);
                var seg = ProcMesh.Physical(root, PrimitiveType.Cube, "DomeSeg" + i,
                    p, new Vector3(0.55f, def.height * 0.9f, radius * 1.12f),
                    Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f), i % 2 == 0 ? main : accent);
                health.RegisterPiece(seg, i * 0.045f);
            }
            // Cúpula de campo de fuerza hexagonal con rim.
            var cap = ProcMesh.Visual(root, PrimitiveType.Sphere, "DomeCap",
                new Vector3(0f, def.height * 0.85f, 0f),
                new Vector3(radius * 1.95f, def.height * 0.78f, radius * 1.95f),
                Quaternion.identity, field);
            var capFilter = cap.GetComponent<MeshFilter>();
            if (capFilter != null && capFilter.sharedMesh != null)
            {
                var capCollider = cap.AddComponent<MeshCollider>();
                capCollider.sharedMesh = capFilter.sharedMesh;
                capCollider.convex = true;
            }
            health.RegisterPiece(cap, 0.12f);
            // Aro inferior de hielo.
            var ringMat = CombatMaterials.CreateFxMaterial(CombatMaterials.GetTexture("ring"),
                CombatMaterials.ColFrost, 0.55f);
            ringMat.SetColor("_EmissionColor", CombatMaterials.ColFrost);
            ringMat.SetFloat("_EmissionStrength", 1.2f);
            health.AddOwnedMat(ringMat);
            var ring = ProcMesh.Visual(root, PrimitiveType.Quad, "DomeRing",
                new Vector3(0f, 0.08f, 0f), new Vector3(radius * 2.2f, radius * 2.2f, 1f),
                Quaternion.Euler(90f, 0f, 0f), ringMat);
            health.RegisterPiece(ring, 0.2f);
        }

        void BuildFireWall(Transform root, WallDef def, Material main, Material accent, WallHealth health)
        {
            var barrier = root.gameObject.AddComponent<BoxCollider>();
            barrier.center = new Vector3(0f, def.height * 0.5f, 0f);
            barrier.size = new Vector3(def.length, def.height, def.thickness);
            health.SetSolidBarrier(barrier);

            int blocks = 5;
            float bw = def.length / blocks;
            for (int i = 0; i < blocks; i++)
            {
                float x = (i - (blocks - 1) * 0.5f) * bw;
                float h = def.height * (0.8f + 0.2f * Mathf.Sin(i * 2.1f));
                var block = ProcMesh.Physical(root, PrimitiveType.Cube, "FireBlock" + i,
                    new Vector3(x, h * 0.5f, 0f),
                    new Vector3(bw * 0.94f, h, def.thickness),
                    Quaternion.identity, i % 2 == 0 ? main : accent);
                health.RegisterPiece(block, i * 0.055f);
                var flame = ProcMesh.Visual(root, PrimitiveType.Cube, "Flame" + i,
                    new Vector3(x, def.height + 0.35f + 0.15f * Mathf.Sin(i * 1.3f), 0f),
                    new Vector3(bw * 0.7f, 0.8f, def.thickness * 0.6f),
                    Quaternion.Euler(0f, 0f, 6f * Mathf.Sin(i)), accent);
                health.RegisterPiece(flame, 0.18f + i * 0.06f);
            }
        }

        void Update()
        {
            if (rejectFlash > 0f) rejectFlash = Mathf.Max(0f, rejectFlash - Time.deltaTime * 2.5f);

            // Daño ambiental de muros de fuego/hielo a enemigos cercanos.
            for (int i = 0; i < activeWalls.Count; i++)
            {
                var wall = activeWalls[i];
                if (wall == null) continue;
                var wh = wall.GetComponent<WallHealth>();
                if (wh == null || wh.IsDead) continue;
                // Buscamos la definición según el nombre del muro para no depender del índice seleccionado.
                WallDef wdef = FindDefForWall(wall.name);
                if (wdef == null) continue;
                if (wdef.element != Element.Fire && wdef.element != Element.Frost) continue;
                Vector3 center = wall.transform.position + Vector3.up;
                float r = wdef.length * 0.62f + 1.4f;
                for (int d = 0; d < Damageable.All.Count; d++)
                {
                    var t = Damageable.All[d];
                    if (t == null || t.IsDead || t.team == rig.combatTeam || t.team == Team.Neutral) continue;
                    if ((t.Center - center).sqrMagnitude > r * r) continue;
                    if (wdef.element == Element.Fire)
                        t.TakeDamage(11f * Time.deltaTime, Element.Fire, t.Center, Vector3.up,
                            rig != null ? rig.gameObject : wall);
                    else if (Time.frameCount % 20 == 0)
                        t.ApplyChill(1.2f, 0.4f);
                }
            }
        }

        static WallDef FindDefForWall(string wallName)
        {
            for (int i = 0; i < EarthWallCatalog.All.Count; i++)
                if (wallName.StartsWith("Wall_" + EarthWallCatalog.All[i].variant))
                    return EarthWallCatalog.All[i];
            return null;
        }

        void OnDestroy()
        {
            ResetState();
        }
    }
}
