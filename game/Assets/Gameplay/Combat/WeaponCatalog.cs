using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    public enum Team { Player, Enemy, Neutral }

    public enum Element { Physical, Fire, Frost, Lightning, Arcane, Earth, Enemy, Intercept, Heal, Shield }

    public enum ProjectileKind
    {
        Bullet, Pellet, Railgun, Rocket, Grenade, Fireball, FrostShard,
        ArcaneBolt, GravityOrb, Meteor, EnemyBolt, EnemyRocket
    }

    /// <summary>Definición estática de un arma (fuego, cohete o mágica).</summary>
    public sealed class WeaponDef
    {
        public string id;
        public string displayName;
        public string description;
        public bool magic;
        public Element element = Element.Physical;
        public ProjectileKind kind = ProjectileKind.Bullet;

        public float damage = 10f;
        public float fireInterval = 0.2f;
        public float reloadTime = 1.5f;
        public int magazine = 12;
        public float spread = 1f;
        public float projectileSpeed = 120f;
        public float projectileRadius = 0.08f;
        public int pellets = 1;
        public float range = 150f;
        public float recoil = 0.08f;

        public bool explosive;
        public float explosionRadius = 4f;
        public float explosionDamage = 40f;
        public float explosionForce = 7f;

        public float manaCost;
        public float chargeTime;       // cañón de riel
        public float spinUp;           // minigun
        public float homingTurn;       // grados/s
        public float chill;            // segundos de escarcha
        public float burn;             // segundos de quemadura
        public float gravityPull;      // orbe gravitatorio
        public float gravityRadius = 8f;
        public bool piercing;
        public int chainCount;         // bastón de tormenta
        public float chainRadius = 12f;
        public float meteorDelay;
        public float projectileLifetime = 4f;
        public float trailInterval;
        public float trailSize = 0.18f;
    }

    /// <summary>Catálogo de las 11 armas de fuego/explosivas y 6 armas mágicas.</summary>
    public static class WeaponCatalog
    {
        public static readonly List<WeaponDef> Firearms = new List<WeaponDef>();
        public static readonly List<WeaponDef> Magic = new List<WeaponDef>();
        public static readonly List<WeaponDef> All = new List<WeaponDef>();
        static readonly Dictionary<string, WeaponDef> byId = new Dictionary<string, WeaponDef>();

        static WeaponCatalog()
        {
            // ---------------- Armas de fuego (10) ----------------
            Add(new WeaponDef
            {
                id = "pistol", displayName = "Pistola 9 mm", description = "Semiautomática precisa. Cargador 12.",
                element = Element.Physical, kind = ProjectileKind.Bullet,
                damage = 17f, fireInterval = 0.20f, reloadTime = 1.15f, magazine = 12,
                spread = 0.7f, projectileSpeed = 125f, projectileRadius = 0.065f, range = 130f, recoil = 0.06f
            });
            Add(new WeaponDef
            {
                id = "revolver", displayName = "Revólver", description = "Lento y contundente. Cargador 6.",
                element = Element.Physical, kind = ProjectileKind.Bullet,
                damage = 42f, fireInterval = 0.62f, reloadTime = 1.8f, magazine = 6,
                spread = 0.45f, projectileSpeed = 150f, projectileRadius = 0.075f, range = 140f, recoil = 0.17f
            });
            Add(new WeaponDef
            {
                id = "smg", displayName = "Subfusil", description = "Ráfaga con dispersión media. Cargador 32.",
                element = Element.Physical, kind = ProjectileKind.Bullet,
                damage = 10f, fireInterval = 0.075f, reloadTime = 1.55f, magazine = 32,
                spread = 1.7f, projectileSpeed = 115f, projectileRadius = 0.06f, range = 105f, recoil = 0.035f
            });
            Add(new WeaponDef
            {
                id = "assault_rifle", displayName = "Rifle de asalto", description = "Todoterreno y equilibrado. Cargador 30.",
                element = Element.Physical, kind = ProjectileKind.Bullet,
                damage = 17f, fireInterval = 0.105f, reloadTime = 1.65f, magazine = 30,
                spread = 1.05f, projectileSpeed = 175f, projectileRadius = 0.07f, range = 160f, recoil = 0.055f
            });
            Add(new WeaponDef
            {
                id = "shotgun", displayName = "Escopeta", description = "8 perdigones, devastadora de cerca. Cargador 6.",
                element = Element.Physical, kind = ProjectileKind.Pellet, pellets = 8,
                damage = 10f, fireInterval = 0.82f, reloadTime = 2.0f, magazine = 6,
                spread = 3.8f, projectileSpeed = 100f, projectileRadius = 0.06f, range = 55f, recoil = 0.22f
            });
            Add(new WeaponDef
            {
                id = "sniper", displayName = "Francotirador", description = "Disparo certero a larga distancia. Cargador 5.",
                element = Element.Physical, kind = ProjectileKind.Bullet,
                damage = 120f, fireInterval = 1.25f, reloadTime = 2.15f, magazine = 5,
                spread = 0.12f, projectileSpeed = 280f, projectileRadius = 0.06f, range = 260f, recoil = 0.28f
            });
            Add(new WeaponDef
            {
                id = "lmg", displayName = "Ametralladora ligera", description = "Cargador de 100 y dispersión creciente.",
                element = Element.Physical, kind = ProjectileKind.Bullet,
                damage = 13f, fireInterval = 0.062f, reloadTime = 3.1f, magazine = 100,
                spread = 2.1f, projectileSpeed = 145f, projectileRadius = 0.07f, range = 135f, recoil = 0.045f
            });
            Add(new WeaponDef
            {
                id = "grenade_launcher", displayName = "Lanzagranadas", description = "Granadas explosivas en arco. Cargador 6.",
                element = Element.Fire, kind = ProjectileKind.Grenade,
                damage = 40f, fireInterval = 0.85f, reloadTime = 2.4f, magazine = 6,
                spread = 0.55f, projectileSpeed = 38f, projectileRadius = 0.22f, range = 110f, recoil = 0.20f,
                explosive = true, explosionRadius = 5.5f, explosionDamage = 72f, explosionForce = 9f,
                trailInterval = 1.2f, trailSize = 0.22f
            });
            Add(new WeaponDef
            {
                id = "minigun", displayName = "Minigun", description = "Giro previo y cadencia altísima. Cargador 150.",
                element = Element.Physical, kind = ProjectileKind.Bullet,
                damage = 9f, fireInterval = 0.042f, reloadTime = 3.5f, magazine = 150,
                spread = 2.5f, projectileSpeed = 140f, projectileRadius = 0.065f, range = 125f,
                recoil = 0.03f, spinUp = 0.45f
            });
            Add(new WeaponDef
            {
                id = "railgun", displayName = "Cañón de riel", description = "Carga 0.9 s; perfora objetivos. Cargador 4.",
                element = Element.Lightning, kind = ProjectileKind.Railgun,
                damage = 150f, fireInterval = 0.35f, reloadTime = 2.6f, magazine = 4,
                spread = 0.05f, projectileSpeed = 330f, projectileRadius = 0.09f, range = 280f,
                recoil = 0.32f, chargeTime = 0.9f, piercing = true
            });

            // ---------------- Lanzacohetes ----------------
            Add(new WeaponDef
            {
                id = "rocket_launcher", displayName = "Lanzacohetes", description = "Cohete explosivo con empuje físico. Cargador 4.",
                element = Element.Fire, kind = ProjectileKind.Rocket,
                damage = 35f, fireInterval = 1.05f, reloadTime = 2.75f, magazine = 4,
                spread = 0.35f, projectileSpeed = 44f, projectileRadius = 0.28f, range = 170f, recoil = 0.30f,
                explosive = true, explosionRadius = 7f, explosionDamage = 115f, explosionForce = 15f,
                trailInterval = 0.8f, trailSize = 0.34f
            });

            // ---------------- Armas mágicas (6) ----------------
            Add(new WeaponDef
            {
                id = "fire_staff", displayName = "Báculo de Fuego", description = "Bola de fuego explosiva y quemadura. Maná 12.",
                magic = true, element = Element.Fire, kind = ProjectileKind.Fireball,
                damage = 30f, fireInterval = 0.55f, manaCost = 12f, spread = 0.5f,
                projectileSpeed = 46f, projectileRadius = 0.25f, range = 140f, recoil = 0.12f,
                explosive = true, explosionRadius = 4.6f, explosionDamage = 60f, explosionForce = 7f,
                burn = 3f, trailInterval = 0.7f, trailSize = 0.3f
            });
            Add(new WeaponDef
            {
                id = "frost_scepter", displayName = "Cetro de Escarcha", description = "Ráfaga de hielo que congela y frena. Maná 7.",
                magic = true, element = Element.Frost, kind = ProjectileKind.FrostShard,
                damage = 24f, fireInterval = 0.26f, manaCost = 7f, spread = 0.25f,
                projectileSpeed = 88f, projectileRadius = 0.12f, range = 125f, recoil = 0.05f,
                chill = 3f, trailInterval = 1.4f, trailSize = 0.16f
            });
            Add(new WeaponDef
            {
                id = "storm_staff", displayName = "Bastón de Tormenta", description = "Rayo instantáneo que encadena a 3 objetivos. Maná 14.",
                magic = true, element = Element.Lightning, kind = ProjectileKind.Bullet,
                damage = 58f, fireInterval = 0.7f, manaCost = 14f, spread = 0f,
                range = 120f, recoil = 0.14f, chainCount = 3, chainRadius = 12f
            });
            Add(new WeaponDef
            {
                id = "arcane_wand", displayName = "Varita Arcana", description = "Ráfaga de proyectiles teledirigidos. Maná 5.",
                magic = true, element = Element.Arcane, kind = ProjectileKind.ArcaneBolt,
                damage = 15f, fireInterval = 0.16f, manaCost = 5f, spread = 0.3f,
                projectileSpeed = 72f, projectileRadius = 0.10f, range = 110f, recoil = 0.04f,
                homingTurn = 260f, trailInterval = 1.1f, trailSize = 0.18f
            });
            Add(new WeaponDef
            {
                id = "gravity_orb", displayName = "Orbe Gravitatorio", description = "Atrae coches y luego estalla empujando. Maná 20.",
                magic = true, element = Element.Arcane, kind = ProjectileKind.GravityOrb,
                damage = 20f, fireInterval = 1.2f, manaCost = 20f, spread = 0.2f,
                projectileSpeed = 28f, projectileRadius = 0.40f, range = 90f, recoil = 0.16f,
                explosive = true, explosionRadius = 7f, explosionDamage = 75f, explosionForce = 16f,
                gravityPull = 9f, gravityRadius = 8f, projectileLifetime = 2.6f,
                trailInterval = 0.7f, trailSize = 0.36f
            });
            Add(new WeaponDef
            {
                id = "meteor_tome", displayName = "Tomo de Meteoros", description = "Marca runas y hace caer meteoros tras 1.2 s. Maná 25.",
                magic = true, element = Element.Fire, kind = ProjectileKind.Meteor,
                damage = 100f, fireInterval = 1.45f, manaCost = 25f, spread = 0f, range = 75f,
                recoil = 0.18f, explosive = true, explosionRadius = 6f, explosionDamage = 105f,
                explosionForce = 14f, meteorDelay = 1.2f, burn = 2f
            });
        }

        static void Add(WeaponDef def)
        {
            All.Add(def);
            byId[def.id] = def;
            if (def.magic) Magic.Add(def); else Firearms.Add(def);
        }

        public static WeaponDef Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            WeaponDef def;
            return byId.TryGetValue(id, out def) ? def : null;
        }

        public static WeaponDef GetOrFallback(string id, bool magicFallback = false)
        {
            var def = Get(id);
            if (def != null) return def;
            return magicFallback ? Magic[0] : Firearms[3];
        }

        public static int IndexOf(string id)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].id == id) return i;
            return -1;
        }
    }
}
