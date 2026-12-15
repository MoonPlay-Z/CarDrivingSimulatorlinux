using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Orquestador del sistema de combate del jugador: entrada clásica,
    /// apuntado con asistencia suave, armas, magia, escudos, muros y pruebas
    /// automáticas por línea de comandos.
    /// </summary>
    public class CombatRig : MonoBehaviour
    {
        public static CombatRig Active { get; private set; }

        public ArcadeCarController car;
        public Rigidbody rb;
        public VehicleHealth health;
        public ShieldSystem shields;
        public ManaPool mana;
        public WeaponController weapons;
        public SpellCaster spells;
        public EarthAbility earth;
        public EnemyManager enemies;
        public Transform weaponMount;
        public string carId = "car_043";
        public Team combatTeam = Team.Player;
        public bool aiControlled;

        public Damageable AimedEnemy { get; private set; }
        public Vector3 AimPoint { get; private set; }
        public float lastCombatTime = -99f;
        public float damageTakenFlash;
        public bool adsActive { get; private set; }
        public bool MouseAimActive { get; private set; }

        Camera aimCamera;
        FollowCamera followCam;
        GameObject aimPreview;
        MeshRenderer aimPreviewRenderer;
        Material aimPreviewMat;
        float aimPreviewPulse;
        Damageable aiTarget;
        float aiWeaponTimer;
        float aiSpellTimer;
        float aiShieldTimer;
        float aiWallTimer;

        // Pruebas automáticas por flags.
        enum TestKind { None, Combat, Magic, Projectile, Fx }
        TestKind testKind = TestKind.None;
        float testTimer;
        float testLogTimer;
        int testWeaponIndex;
        int testShieldIndex;
        int testSpellIndex;
        int testWallIndex;
        int testStage;
        int lastLogInterceptions = -1;
        int lastLogKills = -1;
        int lastLoggedInterceptionCount;

        static WeaponDef s_testPlayerBoltDef;
        static WeaponDef s_testPlayerOrbDef;
        static WeaponDef s_testEnemyBoltDef;

        public static CombatRig Attach(GameObject carGo, ArcadeCarController controller, string vehicleId)
        {
            if (carGo == null) return null;
            var existing = carGo.GetComponent<CombatRig>();
            if (existing != null) return existing;

            ProjectileManager.ClearAll();
            VfxSystem.ClearAll();
            ExplosionSystem.ClearPending();
            CombatStats.Reset();

            var rig = carGo.AddComponent<CombatRig>();
            rig.car = controller;
            rig.rb = carGo.GetComponent<Rigidbody>();
            rig.carId = string.IsNullOrEmpty(vehicleId) ? "car_043" : vehicleId;
            rig.ParseTestArgs();
            rig.Build(vehicleId);
            Active = rig;
            Debug.Log("[ECDS] Combate inicializado para " + rig.carId + " | armas=" +
                      rig.weapons.slots[0].displayName + " + " + rig.weapons.slots[1].displayName +
                      " | escudo=" + rig.shields.CurrentDef.displayName +
                      " | hechizo=" + rig.spells.CurrentDef.displayName +
                      " | muro=" + rig.earth.CurrentDef.displayName);
            return rig;
        }

        public static CombatRig AttachRival(GameObject carGo, ArcadeCarController controller, string vehicleId)
        {
            if (carGo == null) return null;
            var existing = carGo.GetComponent<CombatRig>();
            if (existing != null) return existing;

            var rig = carGo.AddComponent<CombatRig>();
            rig.car = controller;
            rig.rb = carGo.GetComponent<Rigidbody>();
            rig.carId = string.IsNullOrEmpty(vehicleId) ? "rival" : vehicleId;
            rig.combatTeam = Team.Enemy;
            rig.aiControlled = true;
            rig.aiWeaponTimer = Random.Range(3f, 6f);
            rig.aiSpellTimer = Random.Range(2f, 5f);
            rig.aiShieldTimer = Random.Range(3f, 7f);
            rig.aiWallTimer = Random.Range(4f, 9f);
            rig.Build(vehicleId);
            return rig;
        }

        void ParseTestArgs()
        {
            foreach (string a in System.Environment.GetCommandLineArgs())
            {
                if (a == "-combattest") { testKind = TestKind.Combat; break; }
                if (a == "-magictest") { testKind = TestKind.Magic; break; }
                if (a == "-projectiletest") { testKind = TestKind.Projectile; break; }
                if (a == "-fxtest") { testKind = TestKind.Fx; break; }
            }
            if (testKind != TestKind.None)
                Debug.Log("[ECDS] Modo de prueba de combate: " + testKind);
        }

        void Build(string vehicleId)
        {
            WeaponDef defA;
            WeaponDef defB;
            SpellDef initialSpell;
            CarLoadout loadout = null;
            if (aiControlled)
            {
                defA = PickRandomWeapon(false);
                defB = PickRandomWeapon(true);
                initialSpell = SpellCatalog.All[Random.Range(0, SpellCatalog.All.Count)];
            }
            else
            {
                loadout = LoadoutStore.Load(vehicleId);
                defA = WeaponCatalog.Get(loadout.weaponA);
                if (defA == null) defA = WeaponCatalog.GetOrFallback("assault_rifle");
                defB = WeaponCatalog.Get(loadout.weaponB);
                if (defB == null) defB = WeaponCatalog.GetOrFallback("fire_staff", true);
                initialSpell = SpellCatalog.Get(loadout.spell);
            }

            shields = gameObject.GetComponent<ShieldSystem>();
            if (shields == null) shields = gameObject.AddComponent<ShieldSystem>();
            health = gameObject.GetComponent<VehicleHealth>();
            if (health == null) health = gameObject.AddComponent<VehicleHealth>();
            health.Configure(car, shields, this, combatTeam);
            shields.Configure(health, car);
            shields.SelectIndex(aiControlled
                ? Random.Range(0, ShieldCatalog.All.Count)
                : ShieldCatalog.IndexOf(loadout.shield));

            mana = gameObject.GetComponent<ManaPool>();
            if (mana == null) mana = gameObject.AddComponent<ManaPool>();
            mana.Refill();

            weaponMount = new GameObject("WeaponMount").transform;
            weaponMount.SetParent(transform, false);
            weaponMount.localPosition = ComputeMountLocalPos();
            weaponMount.localRotation = Quaternion.identity;

            weapons = gameObject.GetComponent<WeaponController>();
            if (weapons == null) weapons = gameObject.AddComponent<WeaponController>();
            weapons.Configure(this, defA, defB);

            spells = gameObject.GetComponent<SpellCaster>();
            if (spells == null) spells = gameObject.AddComponent<SpellCaster>();
            spells.Configure(this, initialSpell);

            earth = gameObject.GetComponent<EarthAbility>();
            if (earth == null) earth = gameObject.AddComponent<EarthAbility>();
            earth.rig = this;
            earth.selectedVariant = aiControlled
                ? Random.Range(0, EarthWallCatalog.All.Count)
                : Mathf.Clamp(loadout.wallVariant, 0, EarthWallCatalog.All.Count - 1);

            if (!aiControlled)
            {
                var managerGo = new GameObject("ECDS_EnemyManager");
                enemies = managerGo.AddComponent<EnemyManager>();
                enemies.Configure(this, 4, 0, 5);
                BuildAimPreview();
            }

            if (testKind == TestKind.Magic)
            {
                // En modo magia empezamos con un arma mágica equipada.
                weapons.EquipSlot(0, WeaponCatalog.GetOrFallback("fire_staff", true));
            }

        }

        static WeaponDef PickRandomWeapon(bool magic)
        {
            int matches = 0;
            for (int i = 0; i < WeaponCatalog.All.Count; i++)
                if (WeaponCatalog.All[i].magic == magic) matches++;
            if (matches == 0)
                return WeaponCatalog.GetOrFallback(magic ? "fire_staff" : "assault_rifle", magic);

            int selected = Random.Range(0, matches);
            for (int i = 0; i < WeaponCatalog.All.Count; i++)
            {
                WeaponDef def = WeaponCatalog.All[i];
                if (def.magic != magic) continue;
                if (selected-- == 0) return def;
            }
            return WeaponCatalog.All[0];
        }

        void BuildAimPreview()
        {
            if (aimPreview != null) Destroy(aimPreview);
            aimPreview = new GameObject("ECDS_AimPreview");
            aimPreview.layer = ProcMesh.VisualLayer;
            var tex = CombatMaterials.GetTexture("ring");
            aimPreviewMat = CombatMaterials.CreateBaseMaterial(tex, CombatMaterials.ColArcane, 0.7f, 0f, 0f);
            aimPreviewMat.SetColor("_EmissionColor", CombatMaterials.ColArcane);
            aimPreviewMat.SetFloat("_EmissionStrength", 1.8f);
            aimPreviewMat.renderQueue = 3005;
            var quad = ProcMesh.Visual(aimPreview.transform, PrimitiveType.Quad, "Ring",
                Vector3.zero, Vector3.one * 2f, Quaternion.Euler(90f, 0f, 0f), aimPreviewMat);
            aimPreviewRenderer = quad.GetComponent<MeshRenderer>();
            aimPreview.SetActive(false);
        }

        Vector3 ComputeMountLocalPos()
        {
            float maxY = 1.35f;
            float maxZ = 1.6f;
            bool any = false;
            float minY = 0f, minZ = 0f, minX = 0f, maxX = 0f;
            var renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                string n = r.gameObject.name.ToLowerInvariant();
                if (n.Contains("shadow") || n.Contains("wheel")) continue;
                Bounds b = r.bounds;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = new Vector3(
                        (c & 1) == 0 ? b.min.x : b.max.x,
                        (c & 2) == 0 ? b.min.y : b.max.y,
                        (c & 4) == 0 ? b.min.z : b.max.z);
                    Vector3 local = transform.InverseTransformPoint(corner);
                    if (!any)
                    {
                        any = true;
                        minY = maxY = local.y;
                        minZ = maxZ = local.z;
                        minX = maxX = local.x;
                    }
                    else
                    {
                        if (local.y < minY) minY = local.y;
                        if (local.y > maxY) maxY = local.y;
                        if (local.z < minZ) minZ = local.z;
                        if (local.z > maxZ) maxZ = local.z;
                        if (local.x < minX) minX = local.x;
                        if (local.x > maxX) maxX = local.x;
                    }
                }
            }
            float roof = any ? Mathf.Clamp(maxY, 0.9f, 2.4f) : 1.35f;
            float mountZ = any ? Mathf.Clamp(maxZ * 0.12f, 0.15f, 0.55f) : 0.35f;
            return new Vector3(0f, roof + 0.16f, mountZ);
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
            if (enemies != null) Destroy(enemies.gameObject);
            if (aimPreview != null) Destroy(aimPreview);
            if (aimPreviewMat != null) Destroy(aimPreviewMat);
            if (!aiControlled)
            {
                ProjectileManager.ClearAll();
                VfxSystem.ClearAll();
                ExplosionSystem.ClearPending();
            }
        }

        void Update()
        {
            if (car == null && !aiControlled) return;
            float dt = Time.deltaTime;
            if (damageTakenFlash > 0f) damageTakenFlash = Mathf.Max(0f, damageTakenFlash - dt * 1.8f);

            bool manual = !aiControlled && !car.lockInput && !health.IsDead;
            var input = new CombatInputState();
            if (manual)
                ReadManualInput(ref input);

            // Pruebas automáticas.
            if (testKind != TestKind.None)
                TickTest(dt, ref input);

            bool mouseAim = manual && testKind == TestKind.None;
            MouseAimActive = mouseAim;
            adsActive = mouseAim && input.aimHeld;
            if (!aiControlled)
            {
                if (followCam == null) followCam = FindFirstObjectByType<FollowCamera>();
                if (followCam != null) followCam.aimZoom = adsActive;
                if (mouseAim)
                {
                    Cursor.visible = true;
                    Cursor.lockState = CursorLockMode.None;
                }
            }

            if (aiControlled)
                UpdateAICombat(dt, ref input);
            else
                UpdateAim(mouseAim);

            if (health.IsDead)
                input = default(CombatInputState);

            weapons.Tick(dt, input, AimPoint,
                !aiControlled && !manual && testKind == TestKind.None);
            if (weapons.ActiveAmmo > 0 || input.fireHeld)
                lastCombatTime = Time.time;

            if (input.reloadPressed) Debug.Log("[ECDS] Recarga manual");
            if (aiControlled)
                TickAIAbilities(dt);
            else
            {
                TickAbilities(manual, dt);
                UpdateAimPreview(mouseAim, dt);
            }
        }

        public void SetAITarget(Damageable target)
        {
            if (aiControlled)
                aiTarget = target;
        }

        void UpdateAICombat(float dt, ref CombatInputState input)
        {
            if (aiTarget == null || aiTarget.IsDead)
                aiTarget = Damageable.FindNearestOpponent(transform.position, combatTeam, 180f, gameObject);

            AimedEnemy = aiTarget != null && !aiTarget.IsDead ? aiTarget : null;
            if (AimedEnemy == null)
            {
                AimPoint = transform.position + transform.forward * 45f + Vector3.up;
                return;
            }

            Vector3 targetPoint = AimedEnemy.Center;
            Rigidbody targetBody = AimedEnemy.GetComponentInParent<Rigidbody>();
            if (targetBody != null)
                targetPoint += targetBody.linearVelocity * 0.25f;
            AimPoint = targetPoint;

            WeaponDef weapon = weapons.ActiveDef;
            float distance = Vector3.Distance(weaponMount.position, targetPoint);
            input.aimHeld = true;
            input.fireHeld = weapon != null && distance <= weapon.range &&
                             HasLineOfSightTo(weaponMount.position, targetPoint, AimedEnemy);

            aiWeaponTimer -= dt;
            if (aiWeaponTimer <= 0f && WeaponCatalog.All.Count > 0)
            {
                aiWeaponTimer = Random.Range(4f, 8f);
                WeaponDef nextWeapon = WeaponCatalog.All[Random.Range(0, WeaponCatalog.All.Count)];
                int slot = nextWeapon.magic ? 1 : 0;
                weapons.EquipSlot(slot, nextWeapon);
                weapons.SwitchSlot(slot, false);
            }
        }

        void TickAIAbilities(float dt)
        {
            if (AimedEnemy == null || AimedEnemy.IsDead) return;
            float distance = Vector3.Distance(transform.position, AimedEnemy.Center);

            aiSpellTimer -= dt;
            if (aiSpellTimer <= 0f)
            {
                aiSpellTimer = Random.Range(4f, 8f);
                spells.Cycle(1);
                SpellDef spell = spells.CurrentDef;
                if (spell != null &&
                    spells.CooldownRemaining(spells.selectedIndex) <= 0f &&
                    (spell.kind != SpellKind.Blessing || health.Health01 < 0.82f))
                    spells.TryCast(AimPoint);
            }

            aiShieldTimer -= dt;
            if (aiShieldTimer <= 0f && !shields.IsActive &&
                health.Health01 < 0.88f &&
                shields.CooldownRemaining(shields.selectedIndex) <= 0f)
            {
                aiShieldTimer = Random.Range(7f, 12f);
                shields.TryActivate();
                shields.SelectIndex((shields.selectedIndex + 1) % ShieldCatalog.All.Count);
            }

            aiWallTimer -= dt;
            if (aiWallTimer <= 0f && distance < 55f && earth.CooldownRemaining <= 0f)
            {
                aiWallTimer = Random.Range(9f, 15f);
                earth.Cycle(1);
                if (ComputeWallPlacement(out Vector3 position, out Quaternion rotation))
                    earth.TryPlace(position, rotation);
            }
        }

        void ReadManualInput(ref CombatInputState input)
        {
            input.fireHeld = Input.GetMouseButton(0) || Input.GetKey(KeyCode.J);
            input.firePressed = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J);
            input.aimHeld = Input.GetMouseButton(1);
            input.reloadPressed = Input.GetKeyDown(KeyCode.R);
            input.switchPressed = Input.GetKeyDown(KeyCode.Tab);
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f) input.wheel = Mathf.Sign(wheel);

            // Selección de escudo 1–5 y activación con Q.
            for (int i = 0; i < 5; i++)
            {
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)) ||
                    Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1 + i)))
                {
                    shields.SelectIndex(i);
                    Debug.Log("[ECDS] Escudo seleccionado: " + shields.CurrentDef.displayName);
                }
            }
        }

        void TickAbilities(bool manual, float dt)
        {
            if (!manual) return;

            if (Input.GetKeyDown(KeyCode.Q))
            {
                if (shields.TryActivate()) lastCombatTime = Time.time;
            }
            if (Input.GetKeyDown(KeyCode.Z)) spells.Cycle(-1);
            if (Input.GetKeyDown(KeyCode.X)) spells.Cycle(1);
            if (Input.GetKeyDown(KeyCode.F))
            {
                if (spells.TryCast(AimPoint)) lastCombatTime = Time.time;
            }
            if (Input.GetKeyDown(KeyCode.H))
            {
                earth.Cycle(1);
            }
            if (Input.GetKeyDown(KeyCode.G))
            {
                Vector3 placePos;
                Quaternion placeRot;
                if (ComputeWallPlacement(out placePos, out placeRot))
                {
                    if (earth.TryPlace(placePos, placeRot)) lastCombatTime = Time.time;
                }
            }
        }

        bool ComputeWallPlacement(out Vector3 pos, out Quaternion rot)
        {
            Vector3 origin = transform.position;
            Vector3 flat = AimPoint - origin;
            flat.y = 0f;
            if (flat.sqrMagnitude < 1f)
            {
                flat = transform.forward;
                flat.y = 0f;
            }
            if (flat.sqrMagnitude < 0.001f) flat = Vector3.forward;
            Vector3 dir = flat.normalized;
            float dist = Mathf.Clamp(flat.magnitude, 6f, 15f);
            Vector3 spot = origin + dir * dist;
            RaycastHit hit;
            if (Physics.Raycast(spot + Vector3.up * 6f, Vector3.down, out hit, 18f,
                                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !hit.collider.transform.IsChildOf(transform))
            {
                spot = hit.point;
            }
            else
            {
                spot.y = origin.y - 0.6f;
            }
            pos = spot;
            rot = Quaternion.LookRotation(dir, Vector3.up);
            return true;
        }

        void UpdateAim(bool useMouse)
        {
            if (aimCamera == null) aimCamera = Camera.main;
            Vector3 fallback = transform.position + transform.forward * 45f + Vector3.up * 1.2f;
            Vector3 cameraPoint = fallback;
            Damageable assist = null;
            Damageable direct = null;

            if (aimCamera != null)
            {
                Vector3 screenPoint = useMouse
                    ? new Vector3(Input.mousePosition.x, Input.mousePosition.y, 0f)
                    : new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
                Ray ray = aimCamera.ScreenPointToRay(screenPoint);
                RaycastHit[] hits = Physics.RaycastAll(ray, 280f, Physics.DefaultRaycastLayers,
                                                       QueryTriggerInteraction.Ignore);
                if (hits != null && hits.Length > 1)
                    System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                cameraPoint = ray.origin + ray.direction * (useMouse ? 140f : 90f);
                if (hits != null)
                {
                    for (int i = 0; i < hits.Length; i++)
                    {
                        var col = hits[i].collider;
                        if (col == null) continue;
                        if (col.transform.IsChildOf(transform)) continue;
                        cameraPoint = hits[i].point;
                        var dam = col.GetComponentInParent<Damageable>();
                        if (dam != null && !dam.IsDead && dam.team != Team.Player && dam.team != Team.Neutral)
                            direct = dam;
                        break;
                    }
                }

                if (direct == null)
                {
                    float bestScore = float.MaxValue;
                    for (int i = 0; i < Damageable.All.Count; i++)
                    {
                        var d = Damageable.All[i];
                        if (d == null || d.IsDead || d.team == Team.Player || d.team == Team.Neutral) continue;
                        Vector3 center = d.Center;
                        if (useMouse)
                        {
                            // Asistencia suave: solo si el enemigo está muy cerca del cursor en pantalla
                            // y hay línea de visión libre.
                            Vector3 sp = aimCamera.WorldToScreenPoint(center);
                            if (sp.z <= 0.5f) continue;
                            float px = Vector2.Distance(new Vector2(sp.x, sp.y),
                                                        new Vector2(screenPoint.x, screenPoint.y));
                            float allowPx = adsActive ? 18f : 30f;
                            if (px > allowPx) continue;
                            float dist = Vector3.Distance(ray.origin, center);
                            if (dist > 135f) continue;
                            if (!HasLineOfSightTo(ray.origin, center, d)) continue;
                            float score = px + dist * 0.04f;
                            if (score < bestScore)
                            {
                                bestScore = score;
                                assist = d;
                            }
                        }
                        else
                        {
                            Vector3 to = center - ray.origin;
                            float dist = to.magnitude;
                            if (dist < 2f || dist > 115f) continue;
                            float dot = Vector3.Dot(ray.direction, to / dist);
                            if (dot < 0.55f) continue;
                            float perp = Vector3.Cross(ray.direction, to).magnitude;
                            float allow = Mathf.Max(3.2f, dist * 0.11f);
                            if (perp > allow) continue;
                            float score = perp / Mathf.Max(1f, dist) + dist * 0.0015f - dot * 0.02f;
                            if (score < bestScore)
                            {
                                bestScore = score;
                                assist = d;
                            }
                        }
                    }
                }
            }

            if (direct != null)
            {
                AimedEnemy = direct;
                AimPoint = direct.Center;
            }
            else
            {
                AimedEnemy = assist;
                AimPoint = assist != null ? assist.Center : cameraPoint;
            }
        }

        bool HasLineOfSightTo(Vector3 from, Vector3 to, Damageable target)
        {
            Vector3 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 1f) return true;
            RaycastHit[] hits = Physics.RaycastAll(from, delta / dist, dist,
                                                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null) return true;
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                if (col.transform.IsChildOf(transform)) continue;
                if (col.transform.IsChildOf(target.transform)) return true;
                if (hits[i].distance < dist - 0.4f) return false;
            }
            return true;
        }

        Vector3 GroundUnder(Vector3 point)
        {
            RaycastHit[] hits = Physics.RaycastAll(point + Vector3.up * 30f, Vector3.down, 80f,
                                                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null) return point;
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                if (col.transform.IsChildOf(transform)) continue;
                return hits[i].point;
            }
            return point;
        }

        static Color SpellPreviewColor(SpellKind kind)
        {
            switch (kind)
            {
                case SpellKind.ChainLightning: return CombatMaterials.ColLightning;
                case SpellKind.FrostNova: return CombatMaterials.ColFrost;
                case SpellKind.Inferno: return CombatMaterials.ColFire;
                case SpellKind.Blessing: return CombatMaterials.ColHeal;
                default: return CombatMaterials.ColArcane;
            }
        }

        void UpdateAimPreview(bool visible, float dt)
        {
            if (aimPreview == null) return;
            var spells = this.spells;
            var earth = this.earth;
            if (!visible || health == null || health.IsDead || spells == null || earth == null)
            {
                if (aimPreview.activeSelf) aimPreview.SetActive(false);
                return;
            }
            Vector3 pos;
            float radius;
            Color color;
            var spell = spells.CurrentDef;
            if (spell != null && spell.kind != SpellKind.Blessing && spell.kind != SpellKind.Nova &&
                spell.kind != SpellKind.Inferno)
            {
                color = SpellPreviewColor(spell.kind);
                radius = spell.kind == SpellKind.FrostNova ? spell.radius * 0.7f
                    : (spell.kind == SpellKind.Singularity ? 9f
                    : (spell.kind == SpellKind.ChainLightning ? 1.6f : 2f));
                pos = spell.kind == SpellKind.ChainLightning && AimedEnemy != null
                    ? GroundUnder(AimedEnemy.transform.position)
                    : GroundUnder(AimPoint);
                if (spell.kind == SpellKind.FrostNova)
                {
                    Vector3 flat = pos - transform.position;
                    flat.y = 0f;
                    if (flat.magnitude > 26f) pos = GroundUnder(transform.position + flat.normalized * 26f);
                }
                else if (spell.kind == SpellKind.Singularity)
                {
                    Vector3 flat = pos - transform.position;
                    flat.y = 0f;
                    if (flat.magnitude > 48f) pos = GroundUnder(transform.position + flat.normalized * 48f);
                }
            }
            else
            {
                Vector3 wp; Quaternion wr;
                ComputeWallPlacement(out wp, out wr);
                pos = GroundUnder(wp);
                radius = Mathf.Max(2.4f, earth.CurrentDef.length * 0.62f);
                color = CombatMaterials.ElementColor(earth.CurrentDef.element);
            }

            aimPreview.SetActive(true);
            aimPreviewPulse += dt;
            float pulse = 0.92f + 0.08f * Mathf.Sin(Time.time * 5f);
            aimPreview.transform.position = pos + Vector3.up * 0.08f;
            aimPreview.transform.rotation = Quaternion.Euler(90f, Time.time * 24f, 0f);
            aimPreview.transform.localScale = Vector3.one * (radius * 2f * pulse);
            if (aimPreviewMat != null)
            {
                aimPreviewMat.SetColor("_Color", new Color(color.r, color.g, color.b, 0.62f));
                aimPreviewMat.SetColor("_EmissionColor", color);
                aimPreviewMat.SetFloat("_EmissionStrength", 1.6f + 0.4f * Mathf.Sin(Time.time * 5f));
            }
        }

        // ------------------------------------------------------------------
        // Pruebas automáticas
        // ------------------------------------------------------------------
        void TickTest(float dt, ref CombatInputState input)
        {
            testTimer -= dt;
            testLogTimer -= dt;
            float elapsed = Time.time;

            switch (testKind)
            {
                case TestKind.Combat:
                    input.fireHeld = true;
                    input.aimHeld = true;
                    if (AimedEnemy == null)
                    {
                        var nearest = Damageable.FindNearestOpponent(transform.position, Team.Player, 140f);
                        if (nearest != null) AimedEnemy = nearest;
                    }
                    if (testTimer <= 0f)
                    {
                        testTimer = 3.2f;
                        testWeaponIndex = (testWeaponIndex + 1) % WeaponCatalog.All.Count;
                        weapons.EquipSlot(weapons.activeSlot, WeaponCatalog.All[testWeaponIndex]);
                        Debug.Log("[ECDS] CombatTest arma -> " + WeaponCatalog.All[testWeaponIndex].displayName);
                    }
                    TickTestAbilityCycle(dt);
                    break;

                case TestKind.Magic:
                    input.fireHeld = true;
                    if (testTimer <= 0f)
                    {
                        testTimer = 1.5f;
                        TickTestAbilityCycle(dt);
                        // Magia ofensiva continua con el arma mágica equipada.
                        input.fireHeld = true;
                    }
                    break;

                case TestKind.Projectile:
                    input.fireHeld = false;
                    if (testTimer <= 0f)
                    {
                        testTimer = 0.55f;
                        RunProjectileStage(ref input);
                    }
                    break;

                case TestKind.Fx:
                    input.fireHeld = false;
                    if (testTimer <= 0f)
                    {
                        testTimer = 1.3f;
                        RunFxStage();
                    }
                    break;
            }

            if (testLogTimer <= 0f)
            {
                testLogTimer = 5f;
                LogTestStatus();
            }
        }

        void TickTestAbilityCycle(float dt)
        {
            if (testTimer <= 0f) return;
            // Cada llamada programa el siguiente ciclo; las habilidades se escalonan.
            testShieldIndex = (testShieldIndex + 1) % ShieldCatalog.All.Count;
            shields.SelectIndex(testShieldIndex);
            shields.TryActivate();

            testSpellIndex = (testSpellIndex + 1) % SpellCatalog.All.Count;
            spells.Select(testSpellIndex);
            if (mana.mana < spells.CurrentDef.manaCost)
            {
                mana.Refill();
                mana.mana = mana.maxMana;
            }
            spells.TryCast(AimPoint);

            if (earth.CooldownRemaining <= 0f && earth.ActiveCount < 3)
            {
                Vector3 p; Quaternion r;
                if (ComputeWallPlacement(out p, out r))
                {
                    testWallIndex = (testWallIndex + 1) % EarthWallCatalog.All.Count;
                    earth.Select(testWallIndex);
                    earth.TryPlace(p, r);
                }
            }
        }

        void RunProjectileStage(ref CombatInputState input)
        {
            // Punto de cruce en aire libre sobre el coche, lejos de edificios.
            Vector3 mid = transform.position + transform.up * 14f + transform.forward * 2f;
            Vector3 side = transform.right;
            Vector3 fwd = transform.forward;

            if (testStage % 2 == 0)
            {
                // Par jugador vs enemigo: debe interceptarse en el punto medio.
                var pDef = TestPlayerBolt;
                var eDef = TestEnemyBolt;
                Vector3 aOrigin = mid - side * 6f;
                Vector3 aDir = side;
                Vector3 bOrigin = mid + side * 6f;
                Vector3 bDir = -side;
                // Cruce también en profundidad para no salir del mapa.
                bOrigin -= fwd * 0.2f;
                bDir = (mid - bOrigin).normalized;
                aDir = (mid - aOrigin).normalized;
                ProjectileManager.Spawn(pDef, aOrigin, aDir, Team.Player, gameObject, 1f, 1f);
                ProjectileManager.Spawn(eDef, bOrigin, bDir, Team.Enemy, null, 1f, 1f);
                Debug.Log("[ECDS] ProjectileTest: par jugador/enemigo lanzado (esperada intercepción)");
            }
            else
            {
                // Par jugador vs jugador: NO debe interceptarse.
                Vector3 aOrigin = mid + Vector3.up * 1.1f - side * 6f;
                Vector3 bOrigin = mid + Vector3.up * 1.1f + side * 6f;
                ProjectileManager.Spawn(TestPlayerBolt, aOrigin, side, Team.Player, gameObject, 1f, 1f);
                ProjectileManager.Spawn(TestPlayerBolt, bOrigin, -side, Team.Player, gameObject, 1f, 1f);
                Debug.Log("[ECDS] ProjectileTest: par jugador/jugador lanzado (no debe interceptarse)");
            }
            testStage++;
        }

        void RunFxStage()
        {
            Vector3 pos = transform.position + transform.forward * (12f + (testStage % 3) * 4f) + Vector3.up * 1.2f;
            switch (testStage % 5)
            {
                case 0:
                    VfxSystem.Explosion(pos, 4.5f, CombatMaterials.ColFire);
                    break;
                case 1:
                    MagicVfxFactory.FrostNova(pos, 7f);
                    break;
                case 2:
                    MagicVfxFactory.ArcaneNova(pos, 6f);
                    break;
                case 3:
                    MagicVfxFactory.LightningArc(transform.position + Vector3.up * 1.5f, pos, CombatMaterials.ColLightning, 0.18f);
                    break;
                default:
                    VfxSystem.Explosion(pos, 5f, CombatMaterials.ColEnemy);
                    break;
            }
            CameraShake.Add(0.35f);
            testStage++;
        }

        void LogTestStatus()
        {
            int active = ProjectileManager.ActiveCount;
            int inter = CombatStats.Interceptions;
            if (lastLogInterceptions != inter)
            {
                lastLogInterceptions = inter;
                lastLoggedInterceptionCount = inter;
            }
            int fps = Mathf.RoundToInt(1f / Mathf.Max(0.0001f, Time.smoothDeltaTime));
            Debug.Log("[ECDS] " + testKind + "Test t=" + Time.time.ToString("F1") +
                      " fps=" + fps +
                      " arma=" + weapons.ActiveDef.displayName +
                      " disparos=" + CombatStats.ProjectilesFired +
                      " intercepciones=" + inter +
                      " explosiones=" + CombatStats.Explosions +
                      " bajas=" + CombatStats.Kills +
                      " hechizos=" + CombatStats.SpellsCast +
                      " escudos=" + CombatStats.ShieldsActivated +
                      " muros=" + CombatStats.WallsPlaced +
                      " activos=" + active +
                      " enemigos=" + (enemies != null ? enemies.AliveEnemies : 0));
        }

        static WeaponDef TestPlayerBolt
        {
            get
            {
                if (s_testPlayerBoltDef == null)
                    s_testPlayerBoltDef = new WeaponDef
                    {
                        id = "test_player_bolt", displayName = "Bala de prueba", element = Element.Fire,
                        kind = ProjectileKind.Bullet, damage = 4f, fireInterval = 1f,
                        projectileSpeed = 80f, projectileRadius = 0.12f, range = 90f,
                        projectileLifetime = 3f, trailInterval = 0.2f, trailSize = 0.1f
                    };
                return s_testPlayerBoltDef;
            }
        }

        static WeaponDef TestPlayerOrb
        {
            get
            {
                if (s_testPlayerOrbDef == null)
                    s_testPlayerOrbDef = new WeaponDef
                    {
                        id = "test_player_orb", displayName = "Orbe de prueba", magic = true,
                        element = Element.Arcane, kind = ProjectileKind.ArcaneBolt, damage = 4f,
                        fireInterval = 1f, projectileSpeed = 80f, projectileRadius = 0.14f, range = 90f,
                        projectileLifetime = 3f, trailInterval = 0.2f, trailSize = 0.12f
                    };
                return s_testPlayerOrbDef;
            }
        }

        static WeaponDef TestEnemyBolt
        {
            get
            {
                if (s_testEnemyBoltDef == null)
                    s_testEnemyBoltDef = new WeaponDef
                    {
                        id = "test_enemy_bolt", displayName = "Descarga de prueba", element = Element.Enemy,
                        kind = ProjectileKind.EnemyBolt, damage = 4f, fireInterval = 1f,
                        projectileSpeed = 80f, projectileRadius = 0.12f, range = 90f,
                        projectileLifetime = 3f, trailInterval = 0.2f, trailSize = 0.1f
                    };
                return s_testEnemyBoltDef;
            }
        }

        /// <summary>Notifica daño recibido para el flash del HUD.</summary>
        public void NotifyDamaged(float amount)
        {
            damageTakenFlash = Mathf.Clamp01(damageTakenFlash + amount * 0.02f + 0.2f);
       }
    }
}
