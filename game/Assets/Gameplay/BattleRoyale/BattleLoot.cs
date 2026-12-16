using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Drops del Battle Royale: al morir un bot se deja un loot cerca de
    /// la posición de la muerte; el jugador lo recoge al tocarlo.
    /// </summary>
    public class BattleLoot : MonoBehaviour
    {
        public static BattleLoot Instance { get; private set; }

        public int TotalSpawned;
        public const int MaxPickups = 32;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public void Spawn(Vector3 position)
        {
            if (TotalSpawned >= MaxPickups) return;
            TotalSpawned++;
            var go = new GameObject("BR_Loot");
            go.transform.position = position + Vector3.up * 1.5f;
            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 2.5f;
            var pickup = go.AddComponent<BattleLootPickup>();
            pickup.owner = this;
            Debug.Log("[ECDS] Loot del bot en " + position);
        }

        public void OnPlayerCollected()
        {
            Debug.Log("[ECDS] Loot recogido por el jugador (" + TotalSpawned + " spawns)");
        }
    }

    /// <summary>Pickup interactivo: se destruye al tocarlo con el coche del jugador.</summary>
    public class BattleLootPickup : MonoBehaviour
    {
        public BattleLoot owner;

        void OnTriggerEnter(Collider other)
        {
            var car = other.GetComponentInParent<ArcadeCarController>();
            if (car == null) return;
            if (owner != null) owner.OnPlayerCollected();
            Destroy(gameObject);
        }
    }
}
