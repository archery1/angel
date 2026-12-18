using System.Collections.Generic;
using ARStrike.Core;

namespace ARStrike.Weapons
{
    public readonly struct WeaponDefinition
    {
        public WeaponId Id { get; }
        public string DisplayName { get; }
        public WeaponAvailability Availability { get; }
        public int MagazineCapacity { get; }
        public int StartingMagazineCount { get; }

        public WeaponDefinition(
            WeaponId id,
            string displayName,
            WeaponAvailability availability,
            int magazineCapacity,
            int startingMagazineCount)
        {
            Id = id;
            DisplayName = displayName;
            Availability = availability;
            MagazineCapacity = magazineCapacity;
            StartingMagazineCount = startingMagazineCount;
        }
    }

    /// <summary>
    /// The catalog describes availability and configured ammunition.
    /// Weapons with zero ammunition values still need a balance profile.
    /// No prices or payment-provider integration are defined here.
    /// </summary>
    public static class WeaponCatalog
    {
        private static readonly WeaponDefinition[] Definitions =
        {
            // Three magazines total: one loaded (60) and two spare (120).
            new WeaponDefinition(WeaponId.FreeRifleA, "Free Rifle A", WeaponAvailability.Free, 60, 3),

            // Ammunition balance for these weapons has not been selected yet.
            new WeaponDefinition(WeaponId.FreeRifleB, "Free Rifle B", WeaponAvailability.Free, 0, 0),
            new WeaponDefinition(WeaponId.PremiumRifleA, "Premium Rifle A", WeaponAvailability.Premium, 0, 0),
            new WeaponDefinition(WeaponId.PremiumRifleB, "Premium Rifle B", WeaponAvailability.Premium, 0, 0),
            new WeaponDefinition(WeaponId.PremiumRifleC, "Premium Rifle C", WeaponAvailability.Premium, 0, 0)
        };

        public static IReadOnlyList<WeaponDefinition> All
        {
            get { return Definitions; }
        }

        public static bool TryGet(WeaponId id, out WeaponDefinition definition)
        {
            for (int i = 0; i < Definitions.Length; i++)
            {
                if (Definitions[i].Id == id)
                {
                    definition = Definitions[i];
                    return true;
                }
            }

            definition = default(WeaponDefinition);
            return false;
        }
    }
}
