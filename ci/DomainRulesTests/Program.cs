using System;
using System.Linq;
using ARStrike.Core;
using ARStrike.Match;
using ARStrike.Weapons;

internal static class Program
{
    private static int Main()
    {
        try
        {
            Check(MatchPlayerCount.IsValid(2), "2-player matches must be valid");
            Check(MatchPlayerCount.IsValid(8), "8-player matches must be valid");
            Check(!MatchPlayerCount.IsValid(1), "1-player matches must be invalid");
            Check(!MatchPlayerCount.IsValid(9), "9-player matches must be invalid");

            for (int players = GameRules.MinPlayersPerMatch; players <= GameRules.MaxPlayersPerMatch; players++)
            {
                int blue;
                int red;
                Check(MatchTeamBalancer.TryGetTeamSizes(players, out blue, out red), "Team sizes must be available");
                Check(blue + red == players, "Team sizes must sum to lobby size");
                Check(Math.Abs(blue - red) <= 1, "Teams must differ by at most one player");

                int assignedBlue = 0;
                int assignedRed = 0;
                for (int slot = 0; slot < players; slot++)
                {
                    TeamSide team;
                    Check(MatchTeamBalancer.TryGetTeamForSlot(slot, players, out team), "Every valid slot must be assigned");
                    if (team == TeamSide.Blue) assignedBlue++;
                    else assignedRed++;
                }

                Check(assignedBlue == blue && assignedRed == red, "Slot assignment must match balanced team sizes");
            }

            Check(MatchRoundRules.ShouldSwitchSides(4), "Sides must switch after round four");
            Check(!MatchRoundRules.ShouldSwitchSides(3), "Sides must not switch before round four");
            Check(!MatchRoundRules.ShouldSwitchSides(5), "Side switch must happen only once");
            for (int round = 1; round <= 4; round++)
                Check(MatchRoundRules.GetAttackingSide(round) == TeamSide.Red, "Red attacks in the first half");
            for (int round = 5; round <= GameRules.RegulationRounds; round++)
                Check(MatchRoundRules.GetAttackingSide(round) == TeamSide.Blue, "Blue attacks after the side swap");

            Check(MatchRoundRules.IsMatchWon(5, 0), "First to five must win");
            Check(MatchRoundRules.IsMatchWon(1, 5), "Either team can win");
            Check(!MatchRoundRules.IsMatchWon(4, 4), "A 4-4 score is not a completed match");

            TeamSide winner;
            Check(MatchRoundRules.TryGetWinner(5, 4, out winner) && winner == TeamSide.Blue, "Blue winner must be identified");
            Check(MatchRoundRules.TryGetWinner(4, 5, out winner) && winner == TeamSide.Red, "Red winner must be identified");
            Check(!MatchRoundRules.TryGetWinner(4, 4, out winner), "A tied score must not produce a winner");

            Check(WeaponCatalog.All.Count == 5, "Exactly five weapon profiles must exist");
            Check(WeaponCatalog.All.Count(x => x.Availability == WeaponAvailability.Free) == 2, "Exactly two weapons must be free");
            Check(WeaponCatalog.All.Count(x => x.Availability == WeaponAvailability.Premium) == 3, "Exactly three weapons must be premium");

            WeaponDefinition freeRifleA;
            Check(WeaponCatalog.TryGet(WeaponId.FreeRifleA, out freeRifleA), "Free Rifle A must exist");
            Check(freeRifleA.MagazineCapacity == 60, "Free Rifle A magazine capacity must be 60");
            Check(freeRifleA.StartingMagazineCount == 3, "Free Rifle A must start with three magazines");
            Check(freeRifleA.MagazineCapacity * freeRifleA.StartingMagazineCount == 180, "Free Rifle A must start with 180 rounds");

            foreach (WeaponDefinition weapon in WeaponCatalog.All)
            {
                Check(weapon.MagazineCapacity > 0, weapon.DisplayName + " must have a positive magazine capacity");
                Check(weapon.StartingMagazineCount > 0, weapon.DisplayName + " must have starting magazines");
                Check(weapon.Damage > 0, weapon.DisplayName + " must have positive damage");
                Check(weapon.RoundsPerSecond > 0f, weapon.DisplayName + " must have a positive fire cadence");
                Check(weapon.ReloadSeconds > 0f, weapon.DisplayName + " must have a reload duration");
                Check(weapon.EffectiveRange > 0f, weapon.DisplayName + " must have an effective range");
            }

            Console.WriteLine("PASS: AR STRIKE domain rules, team balancing, round scoring and five weapon profiles.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("FAIL: " + exception.Message);
            return 1;
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
