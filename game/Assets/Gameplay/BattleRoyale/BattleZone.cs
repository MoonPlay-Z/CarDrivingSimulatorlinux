using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Zona de la tormenta del Battle Royale (B4): 4 fases de cierre sobre
    /// las constantes de BattleRoyaleConfig. Fuera de la zona el daño por
    /// segundo se aplica (ver BattleZoneDamage en su Update).
    /// </summary>
    public class BattleZone : MonoBehaviour
    {
        public static BattleZone Active { get; private set; }

        public float CurrentRadius = 260f;
        public int PhaseIndex;
        public Vector3 Center = Vector3.zero;

        float phaseTime;

        void Awake()
        {
            if (Active != null && Active != this) { Destroy(gameObject); return; }
            Active = this;
        }

        public void Configure()
        {
            Center = FindCenter();
            CurrentRadius = BattleRoyaleConfig.InitialRadius;
            PhaseIndex = 0;
            phaseTime = 0f;
            Debug.Log("[ECDS] Zona BR: radio inicial=" + CurrentRadius.ToString("F0"));
        }

        void Update()
        {
            var phase = BattleRoyaleConfig.Phases[Mathf.Clamp(PhaseIndex, 0, BattleRoyaleConfig.Phases.Length - 1)];
            float phaseDuration = phase.hold + phase.shrink;
            phaseTime += Time.deltaTime;
            if (phaseTime >= phaseDuration && PhaseIndex < BattleRoyaleConfig.Phases.Length - 1)
            {
                PhaseIndex++;
                phaseTime = 0f;
                phase = BattleRoyaleConfig.Phases[Mathf.Clamp(PhaseIndex, 0, BattleRoyaleConfig.Phases.Length - 1)];
            }
            if (phaseTime < phase.hold)
            {
                CurrentRadius = phase.fromRadius;
            }
            else if (phase.shrink > 0.001f)
            {
                CurrentRadius = Mathf.Lerp(phase.fromRadius, phase.toRadius,
                    (phaseTime - phase.hold) / phase.shrink);
            }
        }

        public bool Contains(Vector3 point)
        {
            return Vector3.Distance(point, Center) <= CurrentRadius;
        }

        public string PhaseName()
        {
            return BattleRoyaleConfig.PhaseName(PhaseIndex);
        }

        static Vector3 FindCenter()
        {
            var car = Object.FindFirstObjectByType<ArcadeCarController>();
            if (car != null) return car.transform.position;
            return Vector3.zero;
        }
    }
}
