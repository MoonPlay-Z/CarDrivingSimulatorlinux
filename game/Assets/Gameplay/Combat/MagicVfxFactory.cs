using UnityEngine;

namespace ECDS
{
    /// <summary>Efectos mágicos compuestos sobre el pool de VFX procedural.</summary>
    public static class MagicVfxFactory
    {
        public static void ArcaneNova(Vector3 pos, float radius)
        {
            Color c = CombatMaterials.ColArcane;
            VfxSystem.Shockwave(pos, c, radius, 0.7f);
            VfxSystem.Shockwave(pos, Color.Lerp(c, Color.white, 0.4f), radius * 0.62f, 0.5f);
            VfxSystem.Rune(pos, c, radius * 0.55f, 1.1f);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a));
                VfxSystem.Beam(pos + Vector3.up * 0.4f, pos + dir * radius, c, 0.12f, 0.32f);
            }
        }

        public static void FrostNova(Vector3 pos, float radius)
        {
            Color c = CombatMaterials.ColFrost;
            VfxSystem.Shockwave(pos, c, radius, 0.85f);
            VfxSystem.Shockwave(pos + Vector3.up * 0.05f, new Color(0.8f, 0.96f, 1f), radius * 0.55f, 0.65f);
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                Vector3 p = pos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius * 0.75f);
                VfxSystem.Trail(p + Vector3.up * 0.3f, c, 0.75f, false);
                VfxSystem.Impact(p + Vector3.up * 0.05f, Vector3.up, new Color(0.82f, 0.96f, 1f), 0.75f);
            }
        }

        public static void LightningArc(Vector3 from, Vector3 to, Color color, float width)
        {
            VfxSystem.Beam(from, to, color, width, 0.22f);
            // Dos arcos secundarios ligeramente desviados para dar sensación de ramificación.
            Vector3 mid = (from + to) * 0.5f + Random.insideUnitSphere * 0.55f;
            VfxSystem.Beam(from, mid, Color.Lerp(color, Color.white, 0.35f), width * 0.55f, 0.16f);
            VfxSystem.Beam(mid, to, color, width * 0.55f, 0.16f);
        }

        public static void InfernoBurst(Vector3 pos)
        {
            VfxSystem.Rune(pos, CombatMaterials.ColFire, 5.5f, 0.9f);
            VfxSystem.Shockwave(pos, CombatMaterials.ColFire, 7f, 0.45f);
        }

        public static void GravityCollapse(Vector3 pos, float radius)
        {
            Color c = CombatMaterials.ColArcane;
            VfxSystem.Shockwave(pos, c, radius, 0.65f);
            VfxSystem.Rune(pos, Color.Lerp(c, Color.white, 0.3f), radius * 0.4f, 1.4f);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                Vector3 p = pos + new Vector3(Mathf.Cos(a), 0.3f + i * 0.18f, Mathf.Sin(a)) * (radius * 0.4f);
                VfxSystem.Trail(p, c, 0.6f, false);
            }
        }

        public static void HealAura(Vector3 pos)
        {
            VfxSystem.HealPulse(pos, CombatMaterials.ColHeal);
            VfxSystem.Rune(pos, CombatMaterials.ColHeal, 2.6f, 0.9f);
        }
    }
}
