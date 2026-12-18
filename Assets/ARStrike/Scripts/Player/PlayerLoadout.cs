using System;
using ARStrike.Core;
using ARStrike.Weapons;
using UnityEngine;

namespace ARStrike.Player
{
    [Serializable]
    public sealed class PlayerLoadout
    {
        [SerializeField]
        private WeaponId selectedWeapon = WeaponId.FreeRifleA;

        [SerializeField]
        private bool usesArmorVest;

        public WeaponId SelectedWeapon
        {
            get { return selectedWeapon; }
        }

        public bool UsesArmorVest
        {
            get { return usesArmorVest; }
        }

        /// <summary>
        /// Premium access is supplied by the future inventory/purchase system.
        /// This method does not grant or process a purchase.
        /// </summary>
        public bool TryEquipWeapon(WeaponId weaponId, bool hasPremiumUnlock)
        {
            WeaponDefinition definition;
            if (!WeaponCatalog.TryGet(weaponId, out definition))
                return false;

            if (definition.Availability == WeaponAvailability.Premium && !hasPremiumUnlock)
                return false;

            selectedWeapon = weaponId;
            return true;
        }

        public void SetArmorVest(bool enabled)
        {
            usesArmorVest = enabled;
        }
    }
}
