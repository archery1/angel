using System.Collections.Generic;
using ARStrike.Core;

namespace ARStrike.Weapons
{
    public readonly struct WeaponDefinition
    {
        public WeaponId Id { get; }
        public string DisplayName { get; }
        public WeaponAvailability Availability { get; }

        public WeaponDefinition(
            WeaponId id,
            string displayName,
            WeaponAvailability availability)
        {
            Id = id;
            DisplayName = displayName;
            Availability = availability;
        }
    }

    /// <summary>
    /// The initial catalog only describes availability.
    /// It intentionally contains no prices or payment-provider integration.
    /// </summary>
    public static class WeaponCatalog
    {
        private static readonly WeaponDefinition[] Definitions =
        {
            new WeaponDefinition(WeaponId.FreeRifleA, "Free Rifle A", WeaponAvailability.Free),
            new WeaponDefinition(WeaponId.FreeRifleB, "Free Rifle B", WeaponAvailability.Free),
            new WeaponDefinition(WeaponId.PremiumRifleA, "Premium Rifle A", WeaponAvailability.Premium),
            new WeaponDefinition(WeaponId.PremiumRifleB, "Premium Rifle B", WeaponAvailability.Premium),
            new WeaponDefinition(WeaponId.PremiumRifleC, "Premium Rifle C", WeaponAvailability.Premium)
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
