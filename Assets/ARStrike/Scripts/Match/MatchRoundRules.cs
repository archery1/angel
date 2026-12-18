using ARStrike.Core;

namespace ARStrike.Match
{
    /// <summary>Rules for the short Core Breach competitive format.</summary>
    public static class MatchRoundRules
    {
        public static bool IsMatchWon(int blueRounds, int redRounds)
        {
            return blueRounds >= GameRules.RoundsToWin || redRounds >= GameRules.RoundsToWin;
        }

        public static bool TryGetWinner(int blueRounds, int redRounds, out TeamSide winner)
        {
            winner = TeamSide.Blue;
            if (blueRounds == redRounds)
                return false;

            winner = blueRounds > redRounds ? TeamSide.Blue : TeamSide.Red;
            return true;
        }

        public static bool ShouldSwitchSides(int completedRegulationRounds)
        {
            return completedRegulationRounds == GameRules.SideSwitchAfterRound;
        }

        public static TeamSide GetAttackingSide(int roundNumber)
        {
            return roundNumber <= GameRules.SideSwitchAfterRound
                ? TeamSide.Red
                : TeamSide.Blue;
        }
    }
}
