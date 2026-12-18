using ARStrike.Core;

namespace ARStrike.Match
{
    public static class MatchPlayerCount
    {
        public static bool IsValid(int playerCount)
        {
            return playerCount >= GameRules.MinPlayersPerMatch
                && playerCount <= GameRules.MaxPlayersPerMatch;
        }

        public static int ClampToSupportedRange(int playerCount)
        {
            if (playerCount < GameRules.MinPlayersPerMatch)
                return GameRules.MinPlayersPerMatch;

            if (playerCount > GameRules.MaxPlayersPerMatch)
                return GameRules.MaxPlayersPerMatch;

            return playerCount;
        }

        public static bool TryValidate(int playerCount, out string error)
        {
            if (IsValid(playerCount))
            {
                error = string.Empty;
                return true;
            }

            error = "A match must contain between 2 and 8 players.";
            return false;
        }
    }
}
