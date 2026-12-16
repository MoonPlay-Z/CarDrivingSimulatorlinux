using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Director del modo Battle Royale vehicular (B0): singleton global que
    /// suprime reapariciones de rivales y lleva el estado del modo (bots vivos,
    /// jugador vivo). Lo crea Bootstrap cuando se pide el modo (-brmode or
    /// botón "BATTLE ROYALE").
    /// </summary>
    public class BattleRoyaleDirector : MonoBehaviour
    {
        public static BattleRoyaleDirector Active { get; private set; }

        /// <summary>True en Battle Royale: los rivales no reaparecen.</summary>
        public bool SuppressRespawn { get; private set; }
        public int BotCount { get; private set; }
        public bool PlayerAlive { get; private set; }
        public int AliveBots { get; private set; }

        public static BattleRoyaleDirector EnsureStart()
        {
            if (Active != null) return Active;
            var go = new GameObject("BattleRoyaleDirector");
            DontDestroyOnLoad(go);
            var director = go.AddComponent<BattleRoyaleDirector>();
            return director;
        }

        void Awake()
        {
            if (Active != null && Active != this)
            {
                Destroy(gameObject);
                return;
            }
            Active = this;
            PlayerAlive = true;
            SuppressRespawn = false;
            BotCount = 0;
            AliveBots = 0;
        }

        /// <summary>Inicia la batalla con los bots indicados.</summary>
        public void StartBattle(int botCount)
        {
            SuppressRespawn = true;
            BotCount = botCount;
            AliveBots = botCount;
            PlayerAlive = true;
            ProgressStore.BrMatches++;
            ProgressStore.Save();
            Debug.Log("[ECDS] Battle Royale iniciado: bots=" + botCount);
        }

        /// <summary>Marca un bot como destruido (se decrementa el contador vivo).</summary>
        public void NotifyBotDestroyed()
        {
            if (AliveBots > 0) AliveBots--;
            CheckMatchEnd();
        }

        /// <summary>Marca al jugador como derrotado (partida terminada en derrota).</summary>
        public void NotifyPlayerDefeated()
        {
            PlayerAlive = false;
            CheckMatchEnd();
        }

        void CheckMatchEnd()
        {
            if (PlayerAlive && AliveBots <= 0)
                FinishMatch();
            else if (!PlayerAlive)
                FinishMatch();
        }

        void FinishMatch()
        {
            int kills = BotCount - AliveBots;
            if (PlayerAlive)
            {
                ProgressStore.BrWins++;
                ProgressStore.BrBestPlace = Mathf.Max(ProgressStore.BrBestPlace, 1);
            }
            else
            {
                int place = AliveBots + 1;
                ProgressStore.BrBestPlace = Mathf.Max(ProgressStore.BrBestPlace, place);
            }
            ProgressStore.BrTotalKills = Mathf.Max(ProgressStore.BrTotalKills, kills);
            ProgressStore.Save();
            Debug.Log("[ECDS] Battle Royale terminada: " + (PlayerAlive ? "VICTORIA" : "DERROTA") +
                      " bots=" + BotCount + " vivos=" + AliveBots + " kills=" + kills);
        }

        public static void ReleaseAll()
        {
            var director = Active;
            if (director != null)
            {
                Destroy(director.gameObject);
                Active = null;
            }
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }
    }
}
