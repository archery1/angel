using System;
using ARStrike.Core;

namespace ARStrike.Match
{
    /// <summary>Alternating assignment keeps team sizes within one player of each other.</summary>
    public static class MatchTeamBalancer
    {
        public static bool TryGetTeamForSlot(int playerSlot, int lobbyPlayerCount, out TeamSide team)
        {
            team = TeamSide.Blue;

            if (!MatchPlayerCount.IsValid(lobbyPlayerCount))
                return false;

            if (playerSlot < 0 || playerSlot >= lobbyPlayerCount)
                return false;

            team = playerSlot % GameRules.TeamCount == 0 ? TeamSide.Blue : TeamSide.Red;
            return true;
        }

        public static bool TryGetTeamSizes(int lobbyPlayerCount, out int bluePlayers, out int redPlayers)
        {
            bluePlayers = 0;
            redPlayers = 0;

            if (!MatchPlayerCount.IsValid(lobbyPlayerCount))
                return false;

            bluePlayers = (lobbyPlayerCount + 1) / 2;
            redPlayers = lobbyPlayerCount / 2;
            return true;
        }
    }
}
