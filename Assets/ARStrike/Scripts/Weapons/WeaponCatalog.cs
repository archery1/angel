using System.Collections.Generic;
using ARStrike.Core;

namespace ARStrike.Weapons
{
    public readonly struct WeaponDefinition
    {
        public WeaponId Id { get; }
        public string DisplayName { get; }
        public WeaponAvailability Availability { get; }
        public WeaponFireMode FireMode { get; }
        public int MagazineCapacity { get; }
        public int StartingMagazineCount { get; }
        public int Damage { get; }
        public float RoundsPerSecond { get; }
        public float ReloadSeconds { get; }
        public float EffectiveRange { get; }
        public float SpreadDegrees { get; }

        public WeaponDefinition(
            WeaponId id,
            string displayName,
            WeaponAvailability availability,
            WeaponFireMode fireMode,
            int magazineCapacity,
            int startingMagazineCount,
            int damage,
            float roundsPerSecond,
            float reloadSeconds,
            float effectiveRange,
            float spreadDegrees)
        {
            Id = id;
            DisplayName = displayName;
            Availability = availability;
            FireMode = fireMode;
            MagazineCapacity = magazineCapacity;
            StartingMagazineCount = startingMagazineCount;
            Damage = damage;
            RoundsPerSecond = roundsPerSecond;
            ReloadSeconds = reloadSeconds;
            EffectiveRange = effectiveRange;
            SpreadDegrees = spreadDegrees;
        }
    }

    /// <summary>
    /// Fictional weapon balance profiles. Premium entries describe unlock status only;
    /// real-money purchases must be verified by a trusted backend before production.
    /// StartingMagazineCount includes the loaded magazine.
    /// </summary>
    public static class WeaponCatalog
    {
        private static readonly WeaponDefinition[] Definitions =
        {
            // High-capacity free automatic rifle: one loaded + two spare 60-round magazines.
            new WeaponDefinition(WeaponId.FreeRifleA, "Free Rifle A",
                WeaponAvailability.Free, WeaponFireMode.Automatic, 60, 3, 20, 8.0f, 2.8f, 55f, 1.45f),

            // Free sidearm: four 15-round magazines, slower and more precise.
            new WeaponDefinition(WeaponId.FreeRifleB, "Free Sidearm B",
                WeaponAvailability.Free, WeaponFireMode.SemiAutomatic, 15, 4, 32, 3.2f, 1.55f, 38f, 0.65f),

            // Premium profiles use different roles rather than simple damage upgrades.
            new WeaponDefinition(WeaponId.PremiumRifleA, "Precision Carbine",
                WeaponAvailability.Premium, WeaponFireMode.Automatic, 30, 4, 27, 7.2f, 2.25f, 65f, 0.85f),

            new WeaponDefinition(WeaponId.PremiumRifleB, "Longshot DMR",
                WeaponAvailability.Premium, WeaponFireMode.SemiAutomatic, 12, 5, 58, 1.65f, 2.45f, 100f, 0.22f),

            new WeaponDefinition(WeaponId.PremiumRifleC, "Breach SMG",
                WeaponAvailability.Premium, WeaponFireMode.Automatic, 32, 4, 18, 10.5f, 2.0f, 32f, 2.0f)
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
