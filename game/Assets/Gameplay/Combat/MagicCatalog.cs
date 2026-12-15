using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    // ====================== ESCUDOS ======================
    public enum ShieldKind { FrontEnergy, Bubble, ChassisArmor, Repulsor, RepairAegis }

    public class ShieldDef
    {
        public string id;
        public string displayName;
        public string description;
        public ShieldKind kind;
        public float capacity;
        public float duration;
        public float cooldown;
        public float damageReduction;
        public float healAmount;
        public float radius;
        public float force;
    }

    public static class ShieldCatalog
    {
        public static readonly List<ShieldDef> All = new List<ShieldDef>();
        static readonly Dictionary<string, ShieldDef> byId = new Dictionary<string, ShieldDef>();

        static ShieldCatalog()
        {
            Add(new ShieldDef
            {
                id = "front_energy", displayName = "Escudo Frontal de Energía",
                description = "Barrera de energía orientada al frente. Absorbe 260 de daño durante 6 s.",
                kind = ShieldKind.FrontEnergy, capacity = 260f, duration = 6f, cooldown = 12f
            });
            Add(new ShieldDef
            {
                id = "bubble", displayName = "Burbuja Total",
                description = "Esfera de energía alrededor del vehículo. Absorbe 220 de daño durante 7 s.",
                kind = ShieldKind.Bubble, capacity = 220f, duration = 7f, cooldown = 18f
            });
            Add(new ShieldDef
            {
                id = "chassis", displayName = "Blindaje de Chasis",
                description = "Placas temporales que reducen el daño recibido un 60% durante 8 s.",
                kind = ShieldKind.ChassisArmor, duration = 8f, cooldown = 16f, damageReduction = 0.6f
            });
            Add(new ShieldDef
            {
                id = "repulsor", displayName = "Pulso Repulsor / EMP",
                description = "Onda de choque instantánea: empuja enemigos y los inmoviliza 4 s.",
                kind = ShieldKind.Repulsor, duration = 0.25f, cooldown = 14f, radius = 14f, force = 16f
            });
            Add(new ShieldDef
            {
                id = "repair_aegis", displayName = "Égida Reparadora",
                description = "Repara 160 de vida y añade un escudo de 120 durante 5 s.",
                kind = ShieldKind.RepairAegis, capacity = 120f, duration = 5f, cooldown = 20f, healAmount = 160f
            });
        }

        static void Add(ShieldDef d)
        {
            All.Add(d);
            byId[d.id] = d;
        }

        public static ShieldDef Get(string id)
        {
            ShieldDef d;
            return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out d) ? d : null;
        }

        public static int IndexOf(string id)
        {
            for (int i = 0; i < All.Count; i++) if (All[i].id == id) return i;
            return 0;
        }
    }

    // ====================== HECHIZOS ======================
    public enum SpellKind { Nova, ChainLightning, FrostNova, Inferno, Blessing, Singularity }

    public class SpellDef
    {
        public string id;
        public string displayName;
        public string description;
        public SpellKind kind;
        public float damage;
        public float radius;
        public float force;
        public float cooldown;
        public float manaCost;
        public float duration;
        public int chains;
    }

    public static class SpellCatalog
    {
        public static readonly List<SpellDef> All = new List<SpellDef>();
        static readonly Dictionary<string, SpellDef> byId = new Dictionary<string, SpellDef>();

        static SpellCatalog()
        {
            Add(new SpellDef
            {
                id = "arcane_nova", displayName = "Nova Arcana",
                description = "Explosión arcana alrededor del coche: 95 de daño en 11 m.",
                kind = SpellKind.Nova, damage = 95f, radius = 11f, force = 13f, cooldown = 8f, manaCost = 35f
            });
            Add(new SpellDef
            {
                id = "chain_storm", displayName = "Tormenta Encadenada",
                description = "Rayo que salta hasta 6 enemigos cercanos.",
                kind = SpellKind.ChainLightning, damage = 65f, radius = 16f, chains = 6,
                cooldown = 9f, manaCost = 30f
            });
            Add(new SpellDef
            {
                id = "frost_ring", displayName = "Ola de Escarcha",
                description = "Congela y ralentiza a los enemigos en 13 m durante 5 s.",
                kind = SpellKind.FrostNova, damage = 50f, radius = 13f, force = 5f,
                duration = 5f, cooldown = 10f, manaCost = 25f
            });
            Add(new SpellDef
            {
                id = "inferno_ring", displayName = "Corona de Fuego",
                description = "Lanza 12 bolas de fuego en todas direcciones.",
                kind = SpellKind.Inferno, damage = 26f, radius = 3.6f, force = 4f,
                duration = 3f, cooldown = 11f, manaCost = 40f
            });
            Add(new SpellDef
            {
                id = "blessing", displayName = "Bendición",
                description = "Restaura 180 de vida del vehículo.",
                kind = SpellKind.Blessing, damage = 0f, radius = 0f, duration = 0f,
                cooldown = 14f, manaCost = 30f
            });
            Add(new SpellDef
            {
                id = "singularity", displayName = "Singularidad",
                description = "Orbe gravitatorio que atrae y luego estalla con 120 de daño.",
                kind = SpellKind.Singularity, damage = 120f, radius = 9f, force = 18f,
                duration = 1.8f, cooldown = 13f, manaCost = 45f
            });
        }

        static void Add(SpellDef d)
        {
            All.Add(d);
            byId[d.id] = d;
        }

        public static SpellDef Get(string id)
        {
            SpellDef d;
            return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out d) ? d : null;
        }

        public static int IndexOf(string id)
        {
            for (int i = 0; i < All.Count; i++) if (All[i].id == id) return i;
            return 0;
        }
    }

    // ====================== LOADOUT POR COCHE ======================
    public class CarLoadout
    {
        public string weaponA = "assault_rifle";
        public string weaponB = "fire_staff";
        public string shield = "bubble";
        public string spell = "arcane_nova";
        public int wallVariant = 0;
    }

    public static class LoadoutStore
    {
        public static string Key(string carId)
        {
            return "ecds.loadout." + (string.IsNullOrEmpty(carId) ? "car_043" : carId);
        }

        public static CarLoadout Load(string carId)
        {
            var l = new CarLoadout();
            string raw = PlayerPrefs.GetString(Key(carId), "");
            if (!string.IsNullOrEmpty(raw))
            {
                string[] parts = raw.Split('|');
                if (parts.Length > 0 && WeaponCatalog.Get(parts[0]) != null) l.weaponA = parts[0];
                if (parts.Length > 1 && WeaponCatalog.Get(parts[1]) != null) l.weaponB = parts[1];
                if (parts.Length > 2 && ShieldCatalog.Get(parts[2]) != null) l.shield = parts[2];
                if (parts.Length > 3 && SpellCatalog.Get(parts[3]) != null) l.spell = parts[3];
                int variant;
                if (parts.Length > 4 && int.TryParse(parts[4], out variant))
                    l.wallVariant = Mathf.Clamp(variant, 0, EarthWallCatalog.All.Count - 1);
            }
            return l;
        }

        public static void Save(CarLoadout l, string carId)
        {
            if (l == null) return;
            if (WeaponCatalog.Get(l.weaponA) == null) l.weaponA = "assault_rifle";
            if (WeaponCatalog.Get(l.weaponB) == null) l.weaponB = "fire_staff";
            if (ShieldCatalog.Get(l.shield) == null) l.shield = "bubble";
            if (SpellCatalog.Get(l.spell) == null) l.spell = "arcane_nova";
            l.wallVariant = Mathf.Clamp(l.wallVariant, 0, EarthWallCatalog.All.Count - 1);
            PlayerPrefs.SetString(Key(carId), l.weaponA + "|" + l.weaponB + "|" + l.shield + "|" + l.spell + "|" + l.wallVariant);
            PlayerPrefs.Save();
        }
    }
}
