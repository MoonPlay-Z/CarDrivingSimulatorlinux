using UnityEngine;

namespace ECDS
{
    /// <summary>Entrada de disparo calculada por CombatRig cada frame.</summary>
    public struct CombatInputState
    {
        public bool fireHeld;
        public bool firePressed;
        public bool reloadPressed;
        public bool switchPressed;
        public float wheel;
        public bool aimHeld;
    }

    /// <summary>
    /// Dos ranuras de arma (fuego/mágica) con munición, recarga, giro de
    /// minigun, carga de railgun, maná y montaje visual procedural sobre el coche.
    /// </summary>
    public class WeaponController : MonoBehaviour
    {
        public CombatRig rig;
        public WeaponDef[] slots = new WeaponDef[2];
        public int[] ammo = new int[2];
        public int activeSlot;
        public WeaponVisual visual;

        float cooldown;
        float reloadTimer;
        float reloadDuration = 1f;
        float chargeT;
        float spin01;
        float rejectFlash;
        float switchLock;
        float currentSpreadBloom;

        public WeaponDef ActiveDef { get { return slots[Mathf.Clamp(activeSlot, 0, 1)]; } }
        public WeaponDef OtherDef { get { return slots[1 - Mathf.Clamp(activeSlot, 0, 1)]; } }
        public int ActiveAmmo { get { return ammo[Mathf.Clamp(activeSlot, 0, 1)]; } }
        public bool Reloading { get { return reloadTimer > 0f; } }
        public float Reload01
        {
            get
            {
                if (reloadTimer <= 0f || reloadDuration <= 0.01f) return 0f;
                return Mathf.Clamp01(1f - reloadTimer / reloadDuration);
            }
        }
        public float Charge01
        {
            get
            {
                var def = ActiveDef;
                return def != null && def.chargeTime > 0.01f ? Mathf.Clamp01(chargeT / def.chargeTime) : 0f;
            }
        }
        public float Spin01 { get { return spin01; } }
        public float SpreadBloom { get { return currentSpreadBloom; } }
        public float RejectFlash { get { return rejectFlash; } }
        public float Cooldown01
        {
            get
            {
                var def = ActiveDef;
                if (def == null || def.fireInterval <= 0.01f) return 0f;
                return Mathf.Clamp01(cooldown / def.fireInterval);
            }
        }

        public void Configure(CombatRig owner, WeaponDef a, WeaponDef b)
        {
            rig = owner;
            slots[0] = a != null ? a : WeaponCatalog.GetOrFallback("assault_rifle");
            slots[1] = b != null ? b : WeaponCatalog.GetOrFallback("fire_staff", true);
            activeSlot = 0;
            for (int i = 0; i < 2; i++)
            {
                var d = slots[i];
                ammo[i] = d.magic ? 0 : d.magazine;
            }
            cooldown = 0f;
            reloadTimer = 0f;
            chargeT = 0f;
            spin01 = 0f;
            BuildVisual();
        }

        void BuildVisual()
        {
            if (visual != null && visual.root != null) Destroy(visual.root);
            visual = null;
            var def = ActiveDef;
            if (def == null || rig == null || rig.weaponMount == null) return;
            visual = WeaponMeshFactory.Create(def);
            visual.root.transform.SetParent(rig.weaponMount, false);
            visual.root.transform.localPosition = Vector3.zero;
            visual.root.transform.localRotation = Quaternion.identity;
            if (def.magic)
            {
                // Escala ligeramente mayor para que el báculo/varita se lea desde la cámara.
                float s = def.id == "meteor_tome" ? 0.85f : 1.1f;
                visual.root.transform.localScale = Vector3.one * s;
            }
            else
            {
                visual.root.transform.localScale = Vector3.one * (def.id == "pistol" || def.id == "revolver" ? 1.25f : 1.0f);
            }
        }

        public void SwitchSlot(int slot, bool announce = true)
        {
            slot = ((slot % 2) + 2) % 2;
            if (slot == activeSlot && visual != null) return;
            activeSlot = slot;
            cooldown = 0.12f;
            reloadTimer = 0f;
            chargeT = 0f;
            switchLock = 0.15f;
            currentSpreadBloom = 0f;
            if (visual != null && visual.animator != null)
            {
                visual.animator.SetCharge(0f);
                visual.animator.SetSpin(0f, 1f);
                visual.animator.SetReload(-1f);
            }
            BuildVisual();
            if (announce)
            {
                var def = ActiveDef;
                Debug.Log("[ECDS] Arma activa: " + (def != null ? def.displayName : "?") +
                          (def != null && !def.magic ? " (" + ActiveAmmo + "/" + def.magazine + ")" : ""));
            }
        }

        public void CycleSlot(int dir, bool announce = true)
        {
            SwitchSlot(activeSlot + (dir >= 0 ? 1 : -1), announce);
        }

        /// <summary>Equipa un arma concreta en una ranura (usado por pruebas y loadout).</summary>
        public void EquipSlot(int slot, WeaponDef def, bool rebuildIfActive = true)
        {
            slot = ((slot % 2) + 2) % 2;
            if (def == null || slots[slot] == def) return;
            slots[slot] = def;
            ammo[slot] = def.magic ? 0 : def.magazine;
            if (slot == activeSlot && rebuildIfActive)
            {
                reloadTimer = 0f;
                chargeT = 0f;
                cooldown = 0.15f;
                BuildVisual();
                Debug.Log("[ECDS] Arma activa: " + def.displayName);
            }
        }

        public void StartReload()
        {
            var def = ActiveDef;
            if (def == null || def.magic || reloadTimer > 0f) return;
            if (ammo[activeSlot] >= def.magazine) return;
            reloadDuration = Mathf.Max(0.2f, def.reloadTime);
            reloadTimer = reloadDuration;
            chargeT = 0f;
            if (visual != null && visual.animator != null) visual.animator.SetCharge(0f);
            Debug.Log("[ECDS] Recargando " + def.displayName);
        }

        public void RefillAll()
        {
            for (int i = 0; i < 2; i++)
            {
                if (slots[i] != null && !slots[i].magic) ammo[i] = slots[i].magazine;
            }
            reloadTimer = 0f;
            cooldown = 0f;
            chargeT = 0f;
            currentSpreadBloom = 0f;
        }

        public void Tick(float dt, CombatInputState input, Vector3 aimPoint, bool ignoreInput = false)
        {
            var def = ActiveDef;
            if (def == null) return;

            if (rejectFlash > 0f) rejectFlash = Mathf.Max(0f, rejectFlash - dt * 2.4f);
            if (cooldown > 0f) cooldown = Mathf.Max(0f, cooldown - dt);
            if (switchLock > 0f) switchLock = Mathf.Max(0f, switchLock - dt);
            currentSpreadBloom = Mathf.Max(0f, currentSpreadBloom - dt * 1.9f);

            if (!ignoreInput)
            {
                if (input.switchPressed || Mathf.Abs(input.wheel) > 0.05f) CycleSlot(1);
                if (input.reloadPressed) StartReload();
            }

            if (reloadTimer > 0f)
            {
                reloadTimer -= dt;
                float progress = reloadDuration > 0.01f ? 1f - Mathf.Clamp01(reloadTimer / reloadDuration) : 1f;
                if (visual != null && visual.animator != null) visual.animator.SetReload(progress);
                if (reloadTimer <= 0f)
                {
                    ammo[activeSlot] = def.magazine;
                    reloadTimer = 0f;
                    if (visual != null && visual.animator != null) visual.animator.SetReload(-1f);
                    Debug.Log("[ECDS] " + def.displayName + " recargada (" + ammo[activeSlot] + ")");
                }
                spin01 = Mathf.MoveTowards(spin01, 0f, dt * 2.5f);
                UpdateAim(aimPoint, dt);
                return;
            }

            bool wantFire = input.fireHeld || input.firePressed;
            if (ignoreInput) wantFire = false;

            // Giro previo de la minigun.
            if (def.spinUp > 0.001f)
            {
                float target = wantFire ? 1f : 0f;
                float rate = wantFire ? 1f / Mathf.Max(0.08f, def.spinUp) : 2.4f;
                spin01 = Mathf.MoveTowards(spin01, target, dt * rate);
                if (visual != null && visual.animator != null) visual.animator.SetSpin(spin01, dt);
            }
            else
            {
                spin01 = 0f;
            }

            // Carga del cañón de riel.
            if (def.chargeTime > 0.001f)
            {
                if (wantFire && cooldown <= 0f && (def.magic || ammo[activeSlot] > 0))
                {
                    chargeT += dt;
                    if (visual != null && visual.animator != null)
                        visual.animator.SetCharge(Mathf.Clamp01(chargeT / def.chargeTime));
                    if (chargeT >= def.chargeTime)
                    {
                        chargeT = def.chargeTime;
                        TryFire(def, aimPoint, input);
                        chargeT = 0f;
                        if (visual != null && visual.animator != null) visual.animator.SetCharge(0f);
                    }
                }
                else
                {
                    chargeT = 0f;
                    if (visual != null && visual.animator != null) visual.animator.SetCharge(0f);
                }
                UpdateAim(aimPoint, dt);
                return;
            }

            if (wantFire && cooldown <= 0f && switchLock <= 0f)
            {
                if (def.spinUp > 0.001f && spin01 < 0.82f)
                {
                    // aún girando
                }
                else
                {
                    TryFire(def, aimPoint, input);
                }
            }

            UpdateAim(aimPoint, dt);
        }

        void UpdateAim(Vector3 aimPoint, float dt)
        {
            if (visual == null) return;
            Transform root = visual.root.transform;
            Vector3 origin = root.position;
            Vector3 dir = aimPoint - origin;
            // Si el punto está pegado al coche, usar el frente del vehículo.
            if (dir.sqrMagnitude < 1.5f)
                dir = rig != null && rig.car != null ? rig.car.transform.forward : root.forward;
            if (dir.sqrMagnitude < 0.001f) return;
            Quaternion desired = Quaternion.LookRotation(dir.normalized, rig != null && rig.transform != null
                ? Vector3.up : Vector3.up);
            // Limitamos la inclinación vertical para que el arma no apunte hacia atrás.
            Vector3 e = desired.eulerAngles;
            float pitch = e.x > 180f ? e.x - 360f : e.x;
            pitch = Mathf.Clamp(pitch, -28f, 34f);
            desired = Quaternion.Euler(pitch, e.y, 0f);
            root.rotation = Quaternion.Slerp(root.rotation, desired, 1f - Mathf.Exp(-16f * dt));
        }

        void TryFire(WeaponDef def, Vector3 aimPoint, CombatInputState input)
        {
            if (def.magic)
            {
                if (rig.mana == null || !rig.mana.Spend(def.manaCost))
                {
                    rejectFlash = 1f;
                    cooldown = 0.2f;
                    Debug.Log("[ECDS] Maná insuficiente para " + def.displayName);
                    return;
                }
            }
            else
            {
                if (ammo[activeSlot] <= 0)
                {
                    StartReload();
                    return;
                }
                ammo[activeSlot]--;
                if (ammo[activeSlot] <= 0)
                {
                    // Recarga automática tras vaciar el cargador.
                    reloadDuration = Mathf.Max(0.2f, def.reloadTime);
                    reloadTimer = reloadDuration;
                }
            }

            Vector3 muzzle = visual != null && visual.muzzle != null
                ? visual.muzzle.position
                : (rig != null && rig.weaponMount != null ? rig.weaponMount.position + rig.transform.forward * 0.8f : transform.position);
            Vector3 dir = (aimPoint - muzzle);
            if (dir.sqrMagnitude < 0.5f)
                dir = rig != null && rig.car != null ? rig.car.transform.forward : transform.forward;
            dir.Normalize();

            Color color = def.magic ? CombatMaterials.ElementColor(def.element)
                : (def.explosive ? CombatMaterials.ColFire : new Color(1f, 0.82f, 0.45f));

            // ADS reduce la dispersión; las ráfagas y la minigun la abren progresivamente.
            float adsScale = input.aimHeld ? 0.42f : 1f;
            float spreadScale = adsScale * (1f + currentSpreadBloom * 1.4f);
            bool targeted = def.kind == ProjectileKind.Grenade || def.kind == ProjectileKind.Meteor ||
                            def.kind == ProjectileKind.GravityOrb;

            if (def.chainCount > 0)
            {
                ProjectileManager.FireHitscan(def, muzzle, dir,
                    rig != null ? rig.combatTeam : Team.Player, rig != null ? rig.gameObject : gameObject);
            }
            else
            {
                ProjectileManager.Spawn(def, muzzle, dir,
                    rig != null ? rig.combatTeam : Team.Player, rig != null ? rig.gameObject : gameObject,
                    1f, 1f, targeted ? (Vector3?)aimPoint : null, spreadScale);
            }

            float bloomGain = def.kind == ProjectileKind.Pellet ? 0.10f
                : (def.spinUp > 0.001f ? 0.085f : 0.055f);
            bloomGain *= Mathf.Clamp(def.spread / 1.1f, 0.35f, 1.6f);
            currentSpreadBloom = Mathf.Min(2.4f, currentSpreadBloom + bloomGain);

            cooldown = def.fireInterval;
            float recoilPow = Mathf.Clamp(def.recoil * 2.4f, 0.35f, 1.8f);
            if (visual != null && visual.animator != null) visual.animator.Fire(recoilPow);
            VfxSystem.Muzzle(muzzle, dir, color, def.magic ? 1.5f : 0.8f + def.recoil * 2.2f);
            if (rig == null || rig.combatTeam == Team.Player)
                CameraShake.Add(Mathf.Clamp(0.025f + def.recoil * 0.35f, 0.02f, 0.3f));

            // Retroceso suave sobre el coche (no altera el control).
            if (rig != null && rig.rb != null)
                rig.rb.AddForceAtPosition(-dir * (def.recoil * 260f), muzzle, ForceMode.Impulse);

            if (def.manaCost > 0f)
                Debug.Log("[ECDS] Disparo mágico: " + def.displayName + " | maná=" + Mathf.RoundToInt(rig.mana.mana));
        }

        void OnDestroy()
        {
            if (visual != null && visual.root != null) Destroy(visual.root);
        }
    }
}
