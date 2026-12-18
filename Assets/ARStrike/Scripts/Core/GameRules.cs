namespace ARStrike.Core
{
    /// <summary>
    /// Central rules for the first AR STRIKE prototype.
    /// These constants describe the design baseline; they do not implement networking.
    /// </summary>
    public static class GameRules
    {
        public const int MinPlayersPerMatch = 2;
        public const int MaxPlayersPerMatch = 8;
        public const int FreeWeaponCount = 2;
        public const int PremiumWeaponCount = 3;
        public const int ArmorVestHitsAbsorbed = 1;
        public const float DefaultPlayerHealth = 100f;
    }

    public enum WeaponId
    {
        FreeRifleA = 0,
        FreeRifleB = 1,
        PremiumRifleA = 2,
        PremiumRifleB = 3,
        PremiumRifleC = 4
    }

    public enum WeaponAvailability
    {
        Free = 0,
        Premium = 1
    }
}
