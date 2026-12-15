using UnityEngine;

namespace ECDS
{
    /// <summary>Resultado de construir un arma procedural: raíz, boca de fuego y animador.</summary>
    public class WeaponVisual
    {
        public GameObject root;
        public Transform muzzle;
        public Transform recoilRoot;
        public WeaponAnimator animator;
    }

    /// <summary>
    /// Fábrica de modelos 3D procedurales para las 11 armas de fuego/explosivas y
    /// las 6 armas mágicas. Todo se ensambla con primitivas y materiales ECDS.
    /// </summary>
    public static class WeaponMeshFactory
    {
        static Material Body { get { return CombatMaterials.Solid("w_body", new Color(0.13f, 0.14f, 0.16f), new Color(0.15f, 0.17f, 0.2f), 0.05f, 0.45f); } }
        static Material Metal { get { return CombatMaterials.Solid("w_metal", new Color(0.34f, 0.37f, 0.41f), new Color(0.45f, 0.5f, 0.55f), 0.15f, 0.8f); } }
        static Material DarkMetal { get { return CombatMaterials.Solid("w_dark", new Color(0.07f, 0.08f, 0.09f), new Color(0.1f, 0.12f, 0.15f), 0.1f, 0.5f); } }
        static Material Wood { get { return CombatMaterials.Solid("w_wood", new Color(0.34f, 0.2f, 0.1f), new Color(0.2f, 0.1f, 0.05f), 0f, 0.2f); } }
        static Material Accent { get { return CombatMaterials.Solid("w_accent", new Color(0.85f, 0.55f, 0.12f), new Color(1f, 0.6f, 0.15f), 0.4f, 0.7f); } }

        static Material Glow(Color c)
        {
            string key = "w_glow_" + Mathf.RoundToInt(c.r * 20f) + "_" + Mathf.RoundToInt(c.g * 20f) + "_" + Mathf.RoundToInt(c.b * 20f);
            return CombatMaterials.Solid(key, c, c, 2.8f, 1.0f);
        }

        public static WeaponVisual Create(WeaponDef def)
        {
            var root = new GameObject("Weapon_" + def.id);
            root.layer = ProcMesh.VisualLayer;
            var recoil = new GameObject("Recoil");
            recoil.layer = ProcMesh.VisualLayer;
            recoil.transform.SetParent(root.transform, false);

            var visual = new WeaponVisual
            {
                root = root,
                recoilRoot = recoil.transform,
                animator = root.AddComponent<WeaponAnimator>()
            };
            visual.animator.recoilRoot = recoil.transform;
            visual.animator.baseLocalPos = Vector3.zero;

            Transform r = recoil.transform;
            Material glow = Glow(def.magic ? CombatMaterials.ElementColor(def.element) : Accent.color);

            switch (def.id)
            {
                case "pistol":
                    Box(r, "Slide", new Vector3(0f, 0.10f, 0.10f), new Vector3(0.085f, 0.12f, 0.40f), Vector3.zero, Metal);
                    Box(r, "Frame", new Vector3(0f, 0.02f, 0.06f), new Vector3(0.07f, 0.06f, 0.28f), Vector3.zero, DarkMetal);
                    Box(r, "Grip", new Vector3(0f, -0.07f, -0.06f), new Vector3(0.075f, 0.22f, 0.11f), new Vector3(14f, 0, 0), Body);
                    Cyl(r, "Barrel", new Vector3(0f, 0.10f, 0.31f), 0.045f, 0.16f, new Vector3(90f, 0, 0), DarkMetal);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.10f, 0.42f));
                    break;

                case "revolver":
                    Box(r, "Frame", new Vector3(0f, 0.09f, 0.06f), new Vector3(0.08f, 0.13f, 0.36f), Vector3.zero, Metal);
                    Cyl(r, "Drum", new Vector3(0f, 0.09f, 0.05f), 0.19f, 0.18f, new Vector3(90f, 0, 0), DarkMetal);
                    Cyl(r, "Barrel", new Vector3(0f, 0.11f, 0.42f), 0.055f, 0.52f, new Vector3(90f, 0, 0), Metal);
                    Box(r, "Grip", new Vector3(0f, -0.08f, -0.10f), new Vector3(0.085f, 0.25f, 0.13f), new Vector3(20f, 0, 0), Wood);
                    Box(r, "Hammer", new Vector3(0f, 0.18f, -0.12f), new Vector3(0.04f, 0.08f, 0.07f), new Vector3(-25f, 0, 0), DarkMetal);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.11f, 0.70f));
                    break;

                case "smg":
                    Box(r, "Body", new Vector3(0f, 0.09f, 0.05f), new Vector3(0.11f, 0.16f, 0.62f), Vector3.zero, Body);
                    Box(r, "Upper", new Vector3(0f, 0.18f, 0.08f), new Vector3(0.09f, 0.05f, 0.5f), Vector3.zero, Metal);
                    Cyl(r, "Barrel", new Vector3(0f, 0.10f, 0.48f), 0.055f, 0.34f, new Vector3(90f, 0, 0), DarkMetal);
                    Cyl(r, "Suppressor", new Vector3(0f, 0.10f, 0.68f), 0.09f, 0.28f, new Vector3(90f, 0, 0), Metal);
                    Box(r, "Mag", new Vector3(0f, -0.14f, 0.02f), new Vector3(0.07f, 0.30f, 0.13f), new Vector3(8f, 0, 0), DarkMetal);
                    Box(r, "Grip", new Vector3(0f, -0.10f, -0.20f), new Vector3(0.08f, 0.22f, 0.11f), new Vector3(14f, 0, 0), Body);
                    Box(r, "Stock", new Vector3(0f, 0.08f, -0.42f), new Vector3(0.06f, 0.13f, 0.36f), Vector3.zero, DarkMetal);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.10f, 0.84f));
                    break;

                case "assault_rifle":
                    Box(r, "Body", new Vector3(0f, 0.09f, 0.05f), new Vector3(0.10f, 0.15f, 0.86f), Vector3.zero, Body);
                    Box(r, "Handguard", new Vector3(0f, 0.11f, 0.48f), new Vector3(0.085f, 0.11f, 0.42f), Vector3.zero, DarkMetal);
                    Cyl(r, "Barrel", new Vector3(0f, 0.11f, 0.78f), 0.045f, 0.38f, new Vector3(90f, 0, 0), Metal);
                    Box(r, "Stock", new Vector3(0f, 0.07f, -0.55f), new Vector3(0.08f, 0.20f, 0.42f), Vector3.zero, DarkMetal);
                    Box(r, "Grip", new Vector3(0f, -0.09f, -0.16f), new Vector3(0.08f, 0.22f, 0.11f), new Vector3(16f, 0, 0), Body);
                    Box(r, "Mag", new Vector3(0f, -0.15f, 0.10f), new Vector3(0.075f, 0.30f, 0.14f), new Vector3(-12f, 0, 0), DarkMetal);
                    Box(r, "Sight", new Vector3(0f, 0.21f, 0.05f), new Vector3(0.035f, 0.08f, 0.22f), Vector3.zero, Metal);
                    Box(r, "SightGlow", new Vector3(0f, 0.255f, 0.05f), new Vector3(0.02f, 0.02f, 0.06f), Vector3.zero, glow);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.11f, 2.0f)); // se corrige abajo
                    visual.muzzle.localPosition = new Vector3(0f, 0.11f, 1.0f);
                    break;

                case "shotgun":
                    Box(r, "Receiver", new Vector3(0f, 0.10f, 0.05f), new Vector3(0.12f, 0.17f, 0.58f), Vector3.zero, Body);
                    Cyl(r, "BarrelA", new Vector3(-0.035f, 0.13f, 0.62f), 0.078f, 0.86f, new Vector3(90f, 0, 0), Metal);
                    Cyl(r, "BarrelB", new Vector3(0.035f, 0.13f, 0.62f), 0.078f, 0.86f, new Vector3(90f, 0, 0), DarkMetal);
                    Box(r, "Pump", new Vector3(0f, 0.03f, 0.48f), new Vector3(0.13f, 0.10f, 0.32f), Vector3.zero, Wood);
                    Box(r, "Stock", new Vector3(0f, 0.06f, -0.56f), new Vector3(0.10f, 0.21f, 0.48f), Vector3.zero, Wood);
                    Box(r, "Grip", new Vector3(0f, -0.07f, -0.22f), new Vector3(0.075f, 0.20f, 0.11f), new Vector3(18f, 0, 0), Wood);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.13f, 1.06f));
                    break;

                case "sniper":
                    Box(r, "Body", new Vector3(0f, 0.09f, 0.05f), new Vector3(0.10f, 0.15f, 1.05f), Vector3.zero, Body);
                    Cyl(r, "Barrel", new Vector3(0f, 0.11f, 0.95f), 0.05f, 0.85f, new Vector3(90f, 0, 0), Metal);
                    Cyl(r, "MuzzleBrake", new Vector3(0f, 0.11f, 1.36f), 0.10f, 0.18f, new Vector3(90f, 0, 0), DarkMetal);
                    Cyl(r, "Scope", new Vector3(0f, 0.24f, 0.15f), 0.13f, 0.58f, new Vector3(90f, 0, 0), DarkMetal);
                    Cyl(r, "ScopeLens", new Vector3(0f, 0.24f, 0.45f), 0.10f, 0.02f, new Vector3(90f, 0, 0), glow);
                    Box(r, "Stock", new Vector3(0f, 0.05f, -0.68f), new Vector3(0.09f, 0.24f, 0.45f), Vector3.zero, DarkMetal);
                    Box(r, "Mag", new Vector3(0f, -0.13f, 0.08f), new Vector3(0.07f, 0.24f, 0.14f), Vector3.zero, Metal);
                    Box(r, "Bipod", new Vector3(0f, -0.08f, 0.76f), new Vector3(0.30f, 0.03f, 0.05f), new Vector3(0, 0, 10f), DarkMetal);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.11f, 1.48f));
                    break;

                case "lmg":
                    Box(r, "Body", new Vector3(0f, 0.11f, 0.05f), new Vector3(0.20f, 0.22f, 0.98f), Vector3.zero, Body);
                    Cyl(r, "Barrel", new Vector3(0f, 0.12f, 0.86f), 0.07f, 0.65f, new Vector3(90f, 0, 0), Metal);
                    Cyl(r, "Drum", new Vector3(0.19f, 0.02f, 0.05f), 0.32f, 0.20f, new Vector3(0, 0, 90f), DarkMetal);
                    Box(r, "AmmoBox", new Vector3(0f, -0.18f, 0.05f), new Vector3(0.20f, 0.24f, 0.34f), Vector3.zero, DarkMetal);
                    Box(r, "Stock", new Vector3(0f, 0.07f, -0.58f), new Vector3(0.11f, 0.22f, 0.42f), Vector3.zero, DarkMetal);
                    Box(r, "Grip", new Vector3(0f, -0.10f, -0.20f), new Vector3(0.09f, 0.24f, 0.12f), new Vector3(14f, 0, 0), Body);
                    Box(r, "Rail", new Vector3(0f, 0.24f, 0.10f), new Vector3(0.07f, 0.06f, 0.62f), Vector3.zero, Metal);
                    Cyl(r, "GlowLine", new Vector3(0f, 0.11f, 0.30f), 0.02f, 0.58f, new Vector3(90f, 0, 0), glow);
                    Cyl(r, "BipodA", new Vector3(-0.16f, -0.10f, 0.74f), 0.035f, 0.34f, new Vector3(12f, 0, 18f), DarkMetal);
                    Cyl(r, "BipodB", new Vector3(0.16f, -0.10f, 0.74f), 0.035f, 0.34f, new Vector3(12f, 0, -18f), DarkMetal);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.12f, 1.20f));
                    break;

                case "grenade_launcher":
                    Cyl(r, "Barrel", new Vector3(0f, 0.12f, 0.34f), 0.19f, 0.66f, new Vector3(90f, 0, 0), Metal);
                    Cyl(r, "Drum", new Vector3(0f, 0.06f, -0.04f), 0.34f, 0.24f, new Vector3(90f, 0, 0), DarkMetal);
                    Box(r, "Frame", new Vector3(0f, 0.12f, -0.02f), new Vector3(0.14f, 0.16f, 0.36f), Vector3.zero, Body);
                    Box(r, "Grip", new Vector3(0f, -0.08f, -0.22f), new Vector3(0.09f, 0.24f, 0.12f), new Vector3(16f, 0, 0), Body);
                    Box(r, "Stock", new Vector3(0f, 0.07f, -0.48f), new Vector3(0.09f, 0.18f, 0.34f), Vector3.zero, DarkMetal);
                    Cyl(r, "GlowRing", new Vector3(0f, 0.12f, 0.66f), 0.21f, 0.05f, new Vector3(90f, 0, 0), glow);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.12f, 0.72f));
                    break;

                case "minigun":
                    Box(r, "Housing", new Vector3(0f, 0.12f, 0.0f), new Vector3(0.28f, 0.28f, 0.55f), Vector3.zero, Body);
                    Cyl(r, "Rear", new Vector3(0f, 0.12f, -0.34f), 0.34f, 0.20f, new Vector3(90f, 0, 0), DarkMetal);
                    var spin = new GameObject("Spinner");
                    spin.layer = ProcMesh.VisualLayer;
                    spin.transform.SetParent(r, false);
                    spin.transform.localPosition = new Vector3(0f, 0.12f, 0.28f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i / 6f * Mathf.PI * 2f;
                        float x = Mathf.Cos(a) * 0.095f, y = Mathf.Sin(a) * 0.095f;
                        Cyl(spin.transform, "Barrel" + i, new Vector3(x, y, 0.42f), 0.042f, 0.86f,
                            new Vector3(90f, 0, 0), i % 2 == 0 ? Metal : DarkMetal);
                    }
                    Cyl(spin.transform, "ClampA", new Vector3(0f, 0f, 0.34f), 0.27f, 0.05f, new Vector3(90f, 0, 0), DarkMetal);
                    Cyl(spin.transform, "ClampB", new Vector3(0f, 0f, 0.66f), 0.25f, 0.05f, new Vector3(90f, 0, 0), DarkMetal);
                    visual.animator.spinPart = spin.transform;
                    Box(r, "Grip", new Vector3(0f, -0.12f, -0.10f), new Vector3(0.08f, 0.24f, 0.12f), new Vector3(14f, 0, 0), Body);
                    Cyl(r, "SideGlow", new Vector3(0.15f, 0.22f, 0.0f), 0.08f, 0.4f, new Vector3(90f, 0, 0), glow);
                    visual.muzzle = Pivot(spin.transform, "Muzzle", new Vector3(0f, 0f, 0.92f));
                    break;

                case "railgun":
                    Box(r, "Body", new Vector3(0f, 0.10f, -0.05f), new Vector3(0.20f, 0.18f, 0.68f), Vector3.zero, Body);
                    Box(r, "RailTop", new Vector3(0f, 0.22f, 0.50f), new Vector3(0.07f, 0.07f, 1.30f), Vector3.zero, Metal);
                    Box(r, "RailBottom", new Vector3(0f, -0.02f, 0.50f), new Vector3(0.07f, 0.07f, 1.30f), Vector3.zero, Metal);
                    for (int i = 0; i < 4; i++)
                    {
                        Cyl(r, "Coil" + i, new Vector3(0f, 0.10f, 0.10f + i * 0.30f), 0.27f, 0.08f,
                            new Vector3(90f, 0, 0), i % 2 == 0 ? glow : DarkMetal);
                    }
                    var core = Sphere(r, "ChargeCore", new Vector3(0f, 0.10f, 0.10f), 0.20f, glow);
                    visual.animator.chargeIndicator = core.transform;
                    Box(r, "Stock", new Vector3(0f, 0.06f, -0.58f), new Vector3(0.12f, 0.22f, 0.42f), Vector3.zero, DarkMetal);
                    Box(r, "Grip", new Vector3(0f, -0.11f, -0.22f), new Vector3(0.09f, 0.24f, 0.12f), new Vector3(14f, 0, 0), Body);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.10f, 1.18f));
                    break;

                case "rocket_launcher":
                    Cyl(r, "Tube", new Vector3(0f, 0.14f, 0.12f), 0.26f, 1.30f, new Vector3(90f, 0, 0), Body);
                    Cyl(r, "FrontRing", new Vector3(0f, 0.14f, 0.80f), 0.30f, 0.10f, new Vector3(90f, 0, 0), Metal);
                    Cyl(r, "RearRing", new Vector3(0f, 0.14f, -0.54f), 0.30f, 0.10f, new Vector3(90f, 0, 0), DarkMetal);
                    Cyl(r, "Warhead", new Vector3(0f, 0.14f, 0.82f), 0.20f, 0.22f, new Vector3(90f, 0, 0), glow);
                    Box(r, "Sight", new Vector3(0.14f, 0.32f, 0.10f), new Vector3(0.06f, 0.14f, 0.30f), Vector3.zero, DarkMetal);
                    Box(r, "Grip", new Vector3(0f, -0.06f, -0.06f), new Vector3(0.09f, 0.24f, 0.12f), new Vector3(10f, 0, 0), DarkMetal);
                    Box(r, "GripFront", new Vector3(0f, -0.02f, 0.36f), new Vector3(0.08f, 0.20f, 0.10f), new Vector3(10f, 0, 0), DarkMetal);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.14f, 0.98f));
                    break;

                case "fire_staff":
                {
                    Cyl(r, "Shaft", new Vector3(0f, 0.12f, 0.0f), 0.055f, 1.30f, new Vector3(90f, 0, 0), Wood);
                    Sphere(r, "Orb", new Vector3(0f, 0.12f, 0.74f), 0.30f, glow);
                    Torus(r, "RingA", new Vector3(0f, 0.12f, 0.74f), 0.44f, new Vector3(0f, 0f, 20f), Metal, 0.05f);
                    Torus(r, "RingB", new Vector3(0f, 0.12f, 0.74f), 0.52f, new Vector3(40f, 0f, 0f), glow, 0.035f);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.12f, 0.96f));
                    AddOrbiters(visual.animator, r, new Vector3(0f, 0.12f, 0.74f), 0.42f, 3, 0.12f, glow);
                    break;
                }
                case "frost_scepter":
                {
                    Cyl(r, "Shaft", new Vector3(0f, 0.12f, 0.0f), 0.05f, 1.20f, new Vector3(90f, 0, 0), Metal);
                    Cone(r, "Crystal", new Vector3(0f, 0.12f, 0.76f), new Vector3(0.28f, 0.46f, 0.28f), new Vector3(90f, 0, 0), glow);
                    Sphere(r, "Core", new Vector3(0f, 0.12f, 0.70f), 0.18f, glow);
                    for (int i = 0; i < 3; i++)
                    {
                        float az = i * 120f * Mathf.Deg2Rad;
                        Box(r, "FrostFin" + i, new Vector3(Mathf.Cos(az) * 0.20f, 0.12f + Mathf.Sin(az) * 0.20f, 0.62f),
                            new Vector3(0.05f, 0.05f, 0.42f), new Vector3(0, 0, i * 120f), glow);
                    }
                    Torus(r, "Ring", new Vector3(0f, 0.12f, 0.62f), 0.38f, new Vector3(0, 0, 30f), Metal, 0.04f);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.12f, 1.02f));
                    AddOrbiters(visual.animator, r, new Vector3(0f, 0.12f, 0.74f), 0.36f, 4, 0.08f, glow);
                    break;
                }
                case "storm_staff":
                {
                    Cyl(r, "Shaft", new Vector3(0f, 0.12f, 0.0f), 0.055f, 1.34f, new Vector3(90f, 0, 0), DarkMetal);
                    Sphere(r, "Core", new Vector3(0f, 0.12f, 0.78f), 0.24f, glow);
                    Box(r, "ProngA", new Vector3(-0.13f, 0.24f, 0.86f), new Vector3(0.05f, 0.05f, 0.48f), new Vector3(18f, 0, 0), Metal);
                    Box(r, "ProngB", new Vector3(0.13f, 0.00f, 0.86f), new Vector3(0.05f, 0.05f, 0.48f), new Vector3(-18f, 0, 0), Metal);
                    Box(r, "ProngC", new Vector3(0f, 0.26f, 0.86f), new Vector3(0.05f, 0.05f, 0.44f), new Vector3(20f, 0, 0), Metal);
                    Torus(r, "Coil", new Vector3(0f, 0.12f, 0.40f), 0.30f, new Vector3(0, 0, 25f), glow, 0.04f);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.12f, 1.02f));
                    AddOrbiters(visual.animator, r, new Vector3(0f, 0.12f, 0.78f), 0.30f, 3, 0.10f, glow);
                    break;
                }
                case "arcane_wand":
                {
                    Cyl(r, "Shaft", new Vector3(0f, 0.12f, -0.04f), 0.045f, 1.05f, new Vector3(90f, 0, 0), Wood);
                    Sphere(r, "Tip", new Vector3(0f, 0.12f, 0.50f), 0.22f, glow);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f * Mathf.Deg2Rad;
                        Box(r, "Petal" + i, new Vector3(Mathf.Cos(a) * 0.17f, 0.12f + Mathf.Sin(a) * 0.17f, 0.46f),
                            new Vector3(0.05f, 0.05f, 0.32f), new Vector3(0, 0, i * 90f), Metal);
                    }
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.12f, 0.72f));
                    AddOrbiters(visual.animator, r, new Vector3(0f, 0.12f, 0.50f), 0.34f, 5, 0.09f, glow);
                    break;
                }
                case "gravity_orb":
                {
                    Cyl(r, "Handle", new Vector3(0f, 0.12f, -0.16f), 0.07f, 0.78f, new Vector3(90f, 0, 0), DarkMetal);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 120f * Mathf.Deg2Rad;
                        Box(r, "Claw" + i, new Vector3(Mathf.Cos(a) * 0.28f, 0.12f + Mathf.Sin(a) * 0.28f, 0.40f),
                            new Vector3(0.06f, 0.06f, 0.62f), new Vector3(14f, 0, i * 120f), Metal);
                    }
                    Sphere(r, "Orb", new Vector3(0f, 0.12f, 0.58f), 0.52f, glow);
                    Torus(r, "HaloA", new Vector3(0f, 0.12f, 0.58f), 0.66f, new Vector3(0, 0, 30f), glow, 0.045f);
                    Torus(r, "HaloB", new Vector3(0f, 0.12f, 0.58f), 0.78f, new Vector3(65f, 20f, 0f), Metal, 0.04f);
                    var orb = r.Find("Orb");
                    if (orb != null) visual.animator.chargeIndicator = orb;
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.12f, 0.90f));
                    AddOrbiters(visual.animator, r, new Vector3(0f, 0.12f, 0.58f), 0.56f, 3, 0.13f, glow);
                    break;
                }
                case "meteor_tome":
                {
                    Cyl(r, "Spine", new Vector3(0f, 0.12f, 0.14f), 0.58f, 0.16f, new Vector3(0f, 0f, 90f), DarkMetal);
                    Box(r, "CoverA", new Vector3(0f, 0.36f, 0.14f), new Vector3(0.62f, 0.06f, 0.86f), new Vector3(0f, 0f, 14f), Body);
                    Box(r, "CoverB", new Vector3(0f, -0.12f, 0.14f), new Vector3(0.62f, 0.06f, 0.86f), new Vector3(0f, 0f, -14f), Body);
                    Box(r, "Pages", new Vector3(0f, 0.12f, 0.17f), new Vector3(0.52f, 0.10f, 0.74f), Vector3.zero, glow);
                    Sphere(r, "Ember", new Vector3(0f, 0.12f, 0.62f), 0.26f, glow);
                    Torus(r, "RuneRing", new Vector3(0f, 0.12f, 0.62f), 0.42f, new Vector3(80f, 0, 0), glow, 0.035f);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.12f, 0.96f));
                    AddOrbiters(visual.animator, r, new Vector3(0f, 0.12f, 0.42f), 0.56f, 4, 0.12f, glow);
                    break;
                }
                default:
                    Box(r, "Body", new Vector3(0f, 0.10f, 0.10f), new Vector3(0.12f, 0.16f, 0.8f), Vector3.zero, Body);
                    visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.10f, 0.62f));
                    break;
            }

            if (visual.muzzle == null) visual.muzzle = Pivot(r, "Muzzle", new Vector3(0f, 0.12f, 0.8f));
            visual.animator.muzzle = visual.muzzle;
            visual.animator.elementColor = def.magic ? CombatMaterials.ElementColor(def.element)
                                                      : (def.explosive ? CombatMaterials.ColFire : Accent.color);
            visual.animator.isMinigun = def.spinUp > 0.001f;
            visual.animator.isRailgun = def.chargeTime > 0.001f;
            return visual;
        }

        static void AddOrbiters(WeaponAnimator anim, Transform parent, Vector3 center, float radius, int count,
                                float size, Material mat)
        {
            var orbRoot = new GameObject("Orbiters");
            orbRoot.layer = ProcMesh.VisualLayer;
            orbRoot.transform.SetParent(parent, false);
            orbRoot.transform.localPosition = center;
            anim.orbiterRoot = orbRoot.transform;
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * Mathf.PI * 2f;
                Sphere(orbRoot.transform, "Orbiter" + i,
                    new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * 0.35f, Mathf.Sin(a) * radius * 0.6f),
                    size, mat);
            }
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            return ProcMesh.Visual(parent, PrimitiveType.Cube, name, pos, scale, Quaternion.Euler(euler), mat);
        }

        static GameObject Sphere(Transform parent, string name, Vector3 pos, float diameter, Material mat)
        {
            return ProcMesh.Visual(parent, PrimitiveType.Sphere, name, pos, Vector3.one * diameter, Quaternion.identity, mat);
        }

        static GameObject Cyl(Transform parent, string name, Vector3 pos, float diameter, float length, Vector3 euler, Material mat)
        {
            return ProcMesh.Visual(parent, PrimitiveType.Cylinder, name, pos,
                new Vector3(diameter, length * 0.5f, diameter), Quaternion.Euler(euler), mat);
        }

        static GameObject Cone(Transform parent, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            return ProcMesh.Visual(parent, PrimitiveType.Cylinder, name, pos, scale, Quaternion.Euler(euler), mat);
        }

        static GameObject Torus(Transform parent, string name, Vector3 pos, float diameter, Vector3 euler,
                                Material mat, float thickness)
        {
            // Anillo procedural con 12 segmentos cúbicos.
            var root = new GameObject(name);
            root.layer = ProcMesh.VisualLayer;
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            root.transform.localRotation = Quaternion.Euler(euler);
            const int segs = 12;
            float radius = diameter * 0.5f;
            for (int i = 0; i < segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
                float segLen = 2f * Mathf.PI * radius / segs * 1.08f;
                ProcMesh.Visual(root.transform, PrimitiveType.Cube, name + "_" + i, p,
                    new Vector3(segLen, thickness, thickness), Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg + 90f), mat);
            }
            return root;
        }

        static Transform Pivot(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.layer = ProcMesh.VisualLayer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }
    }
}
