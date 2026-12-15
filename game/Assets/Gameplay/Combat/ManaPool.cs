using UnityEngine;

namespace ECDS
{
    /// <summary>Recurso de maná para armas mágicas y hechizos.</summary>
    public class ManaPool : MonoBehaviour
    {
        public float maxMana = 100f;
        public float mana = 100f;
        public float regenPerSecond = 9f;

        public float Mana01 { get { return maxMana > 0.001f ? Mathf.Clamp01(mana / maxMana) : 0f; } }

        public bool CanSpend(float amount)
        {
            return mana + 0.0001f >= amount;
        }

        public bool Spend(float amount)
        {
            if (amount <= 0f) return true;
            if (mana + 0.0001f < amount) return false;
            mana = Mathf.Max(0f, mana - amount);
            return true;
        }

        public void Refill() { mana = maxMana; }

        void Update()
        {
            if (mana < maxMana)
                mana = Mathf.Min(maxMana, mana + regenPerSecond * Time.deltaTime);
        }
    }
}
