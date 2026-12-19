namespace ARStrike.Core
{
    /// <summary>Single source of truth for the first AR STRIKE ruleset.</summary>
    public static class GameRules
    {
        public const int MinPlayersPerMatch = 2;
        public const int MaxPlayersPerMatch = 8;
        public const int MaxPlayersPerTeam = 4;
        public const int TeamCount = 2;

        public const int DefaultPlayerHealth = 100;
        public const int ArmorVestHitsAbsorbed = 1;

        // Core Breach: short competitive matches for 1v1 through 4v4.
        public const int RegulationRounds = 9;
        public const int RoundsToWin = 5;
        public const int SideSwitchAfterRound = 4;
        public const float LoadoutPhaseSeconds = 12f;
        public const float RoundDurationSeconds = 120f;
        public const float PlantDurationSeconds = 4f;
        public const float CoreCountdownSeconds = 35f;
        public const float DisarmDurationSeconds = 6f;
        public const float RoundResultSeconds = 4f;

        public const float WalkSpeed = 4.5f;
        public const float SprintSpeed = 6.2f;
        public const float CrouchSpeed = 2.1f;
        public const float JumpHeight = 1.1f;
        public const float Gravity = -22f;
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

    public enum WeaponFireMode
    {
        SemiAutomatic = 0,
        Automatic = 1
    }

    public enum TeamSide
    {
        Blue = 0,
        Red = 1
    }

    public enum MatchPhase
    {
        WaitingForPlayers = 0,
        Warmup = 1,
        LoadoutPhase = 2,
        LiveRound = 3,
        RoundOver = 4,
        MatchOver = 5
    }
}
