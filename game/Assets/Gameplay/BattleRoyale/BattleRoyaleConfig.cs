using UnityEngine;

namespace ECDS
{
    /// <summary>Perfil de conducta de un bot del Battle Royale.</summary>
    public enum BotProfile { Agresivo, Tactico, Superviviente, Kamikaze }

    public class BotProfileDef
    {
        public BotProfile profile;
        public string name;
        public float aggression;      // 0..1 ganas de buscar pelea
        public float caution;         // 0..1 prioridad de la zona/refugio
        public float preferredRange;  // metros de distancia ideal en combate
        public float accuracy;        // 0..1 precisión de puntería
        public float reactionTime;    // segundos antes de reaccionar a un objetivo
        public float speedScale;      // multiplicador de velocidad de crucero
        public float spellChance;     // probabilidad de intentar hechizo al cumplir recarga
        public float shieldHealth;    // umbral de vida 0..1 para activar escudo
        public float wallChance;      // probabilidad de levantar muro bajo presión
        public float thinkInterval;   // segundos entre decisiones de percepción/utility
    }

    public struct ZonePhaseDef
    {
        public string name;
        public float hold;       // segundos con la zona quieta
        public float shrink;     // segundos de cierre
        public float fromRadius;
        public float toRadius;
        public float dps;        // daño por segundo fuera de la zona
    }

    /// <summary>
    /// Constantes y tablas del modo Battle Royale vehicular (B0): número de
    /// bots, fases de la tormenta y perfiles de comportamiento. Sin assets.
    /// </summary>
    public static class BattleRoyaleConfig
    {
        public const int DefaultBots = 12;
        public const int MinBots = 2;
        public const int MaxBots = 16;
        public const float MinBotSeparation = 16f;
        public const float BotPerceptionRange = 130f;
        public const float BotMaxShotsPerFrame = 24f; // presupuesto de raycasts de IA por frame
        public const int LootMaxPickups = 32;

        // 4 fases de cierre: ~5,5 minutos hasta el círculo final.
        public static readonly ZonePhaseDef[] Phases =
        {
            new ZonePhaseDef { name = "ZONA 1", hold = 35f, shrink = 45f, fromRadius = 260f, toRadius = 180f, dps = 1.5f },
            new ZonePhaseDef { name = "ZONA 2", hold = 30f, shrink = 45f, fromRadius = 180f, toRadius = 115f, dps = 3.5f },
            new ZonePhaseDef { name = "ZONA 3", hold = 25f, shrink = 40f, fromRadius = 115f, toRadius = 60f, dps = 6f },
            new ZonePhaseDef { name = "ZONA 4", hold = 20f, shrink = 40f, fromRadius = 60f, toRadius = 16f, dps = 10f }
        };

        static readonly BotProfileDef[] s_profiles =
        {
            new BotProfileDef
            {
                profile = BotProfile.Agresivo, name = "Agresivo",
                aggression = 0.92f, caution = 0.30f, preferredRange = 30f, accuracy = 0.58f,
                reactionTime = 0.22f, speedScale = 1.0f, spellChance = 0.55f,
                shieldHealth = 0.62f, wallChance = 0.30f, thinkInterval = 0.24f
            },
            new BotProfileDef
            {
                profile = BotProfile.Tactico, name = "Táctico",
                aggression = 0.65f, caution = 0.72f, preferredRange = 44f, accuracy = 0.72f,
                reactionTime = 0.30f, speedScale = 0.92f, spellChance = 0.75f,
                shieldHealth = 0.78f, wallChance = 0.55f, thinkInterval = 0.32f
            },
            new BotProfileDef
            {
                profile = BotProfile.Superviviente, name = "Superviviente",
                aggression = 0.32f, caution = 0.95f, preferredRange = 62f, accuracy = 0.52f,
                reactionTime = 0.38f, speedScale = 0.86f, spellChance = 0.60f,
                shieldHealth = 0.88f, wallChance = 0.65f, thinkInterval = 0.42f
            },
            new BotProfileDef
            {
                profile = BotProfile.Kamikaze, name = "Kamikaze",
                aggression = 1.0f, caution = 0.05f, preferredRange = 12f, accuracy = 0.45f,
                reactionTime = 0.18f, speedScale = 1.06f, spellChance = 0.45f,
                shieldHealth = 0.40f, wallChance = 0.18f, thinkInterval = 0.22f
            }
        };

        public static BotProfileDef Profile(BotProfile profile)
        {
            for (int i = 0; i < s_profiles.Length; i++)
                if (s_profiles[i].profile == profile) return s_profiles[i];
            return s_profiles[0];
        }

        public static BotProfileDef ProfileAt(int index)
        {
            return s_profiles[Mathf.Abs(index) % s_profiles.Length];
        }

        public static int ProfileCount { get { return s_profiles.Length; } }

        public static float TotalPhaseTime
        {
            get
            {
                float t = 0f;
                for (int i = 0; i < Phases.Length; i++) t += Phases[i].hold + Phases[i].shrink;
                return t;
            }
        }

        public static float InitialRadius { get { return Phases[0].fromRadius; } }
        public static string PhaseName(int index)
        {
            return Phases[Mathf.Clamp(index, 0, Phases.Length - 1)].name;
        }

        public static float PhaseDps(int index)
        {
            return Phases[Mathf.Clamp(index, 0, Phases.Length - 1)].dps;
        }
    }
}
