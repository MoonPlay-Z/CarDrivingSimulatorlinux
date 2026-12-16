using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// HUD del Battle Royale (B5): bots vivos, fase y radio de la zona,
    /// avisos de bots fuera de la zona y resultado de la partida.
    /// </summary>
    public class BattleRoyaleHud : MonoBehaviour
    {
        public static BattleRoyaleHud Instance { get; private set; }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnGUI()
        {
            var dir = BattleRoyaleDirector.Active;
            var zone = BattleZone.Active;
            if (dir == null || zone == null) return;

            GUI.Label(new Rect(12f, 12f, 280f, 150f), "BATTLE ROYALE");

            GUI.Label(new Rect(12f, 34f, 280f, 24f),
                "Bots vivos: " + dir.AliveBots + "/" + dir.BotCount);
            GUI.Label(new Rect(12f, 62f, 280f, 24f),
                "Fase: " + zone.PhaseName() + "  Radio=" + Mathf.RoundToInt(zone.CurrentRadius));

            // Viñeta: algún bot fuera de la zona.
            bool outside = false;
            var manager = TrafficManager.Active;
            if (manager != null)
            {
                var alive = manager.AliveVehicles;
                for (int i = 0; i < alive.Count; i++)
                {
                    if (!zone.Contains(alive[i].transform.position)) { outside = true; break; }
                }
            }
            if (outside)
                GUI.Label(new Rect(12f, 90f, 280f, 24f), "¡Un bot está fuera de la zona!");

            // Resultado cuando la partida termina.
            if (!dir.PlayerAlive || dir.AliveBots <= 0)
            {
                GUI.Label(new Rect(12f, 118f, 280f, 24f),
                    dir.PlayerAlive ? "VICTORIA" : "DERROTA");
            }
        }
    }
}
