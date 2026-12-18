using System;
using UnityEngine;

namespace ARStrike.Weapons
{
    /// <summary>
    /// Runtime ammunition state for one equipped weapon.
    /// The starting magazine count includes the magazine already loaded.
    /// The authoritative multiplayer server must own this state before online play.
    /// </summary>
    [Serializable]
    public sealed class WeaponAmmoState
    {
        [SerializeField] private int magazineCapacity;
        [SerializeField] private int currentMagazineRounds;
        [SerializeField] private int reserveRounds;
        [SerializeField] private bool isConfigured;

        public int MagazineCapacity { get { return magazineCapacity; } }
        public int CurrentMagazineRounds { get { return currentMagazineRounds; } }
        public int ReserveRounds { get { return reserveRounds; } }
        public int TotalRemainingRounds { get { return currentMagazineRounds + reserveRounds; } }
        public bool IsConfigured { get { return isConfigured; } }
        public bool IsMagazineEmpty { get { return isConfigured && currentMagazineRounds == 0; } }
        public bool HasReserveAmmo { get { return isConfigured && reserveRounds > 0; } }

        public event Action<int, int> AmmoChanged;

        /// <summary>
        /// Loads the selected weapon's configured starting ammunition.
        /// Returns false when that weapon does not have an ammunition profile yet.
        /// </summary>
        public bool Initialize(WeaponDefinition weapon)
        {
            if (weapon.MagazineCapacity <= 0 || weapon.StartingMagazineCount <= 0)
            {
                Clear();
                return false;
            }

            magazineCapacity = weapon.MagazineCapacity;
            isConfigured = true;
            ResetForMatch(weapon.StartingMagazineCount);
            return true;
        }

        /// <summary>
        /// Consumes exactly one round. Returns false when unconfigured or empty.
        /// The firing controller must call this before applying a shot.
        /// </summary>
        public bool TryConsumeRound()
        {
            if (!isConfigured || currentMagazineRounds <= 0)
                return false;

            currentMagazineRounds--;
            NotifyAmmoChanged();
            return true;
        }

        /// <summary>
        /// Reloads the current magazine from reserve ammunition.
        /// No reserve ammunition is created by reloading.
        /// </summary>
        public bool TryReload()
        {
            if (!isConfigured || currentMagazineRounds >= magazineCapacity || reserveRounds <= 0)
                return false;

            int roundsToLoad = Math.Min(magazineCapacity - currentMagazineRounds, reserveRounds);
            currentMagazineRounds += roundsToLoad;
            reserveRounds -= roundsToLoad;
            NotifyAmmoChanged();
            return true;
        }

        /// <summary>
        /// Restores the selected weapon's configured ammunition for a new match.
        /// StartingMagazineCount includes the loaded magazine.
        /// </summary>
        public void ResetForMatch(int startingMagazineCount)
        {
            if (!isConfigured || startingMagazineCount <= 0)
            {
                Clear();
                return;
            }

            currentMagazineRounds = magazineCapacity;
            reserveRounds = (startingMagazineCount - 1) * magazineCapacity;
            NotifyAmmoChanged();
        }

        private void Clear()
        {
            magazineCapacity = 0;
            currentMagazineRounds = 0;
            reserveRounds = 0;
            isConfigured = false;
            NotifyAmmoChanged();
        }

        private void NotifyAmmoChanged()
        {
            AmmoChanged?.Invoke(currentMagazineRounds, reserveRounds);
        }
    }
}
