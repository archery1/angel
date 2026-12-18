using System;
using ARStrike.Core;
using UnityEngine;

namespace ARStrike.Combat
{
    public sealed class PlayerHealth : MonoBehaviour
    {
        [SerializeField, Min(1f)]
        private float maxHealth = GameRules.DefaultPlayerHealth;

        private float currentHealth;

        public float CurrentHealth
        {
            get { return currentHealth; }
        }

        public float MaxHealth
        {
            get { return maxHealth; }
        }

        public bool IsEliminated
        {
            get { return currentHealth <= 0f; }
        }

        public event Action<float> HealthChanged;
        public event Action Eliminated;

        private void Awake()
        {
            currentHealth = Mathf.Max(1f, maxHealth);
        }

        /// <summary>
        /// Applies a hit locally. A ready armor vest absorbs the entire hit.
        /// Authoritative multiplayer damage handling is a later milestone.
        /// </summary>
        public bool ApplyHit(float damage, ArmorVest armorVest)
        {
            if (damage <= 0f || IsEliminated)
                return false;

            if (armorVest != null && armorVest.TryAbsorbOneHit())
                return true;

            currentHealth = Mathf.Max(0f, currentHealth - damage);
            HealthChanged?.Invoke(currentHealth);

            if (currentHealth <= 0f)
                Eliminated?.Invoke();

            return true;
        }

        public void ResetForNewRound()
        {
            currentHealth = Mathf.Max(1f, maxHealth);
            HealthChanged?.Invoke(currentHealth);
        }
    }
}
