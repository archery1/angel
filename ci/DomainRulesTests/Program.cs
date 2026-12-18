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
            ValidateMatchRules();
            ValidateWeaponCatalog();
            ValidateAmmoLifecycle();

            Console.WriteLine("PASS: AR STRIKE match rules, balanced teams, round scoring, five weapon profiles and finite ammo/reload lifecycle.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("FAIL: " + exception.Message);
            return 1;
        }
    }

    private static void ValidateMatchRules()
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
    }

    private static void ValidateWeaponCatalog()
    {
        Check(WeaponCatalog.All.Count == 5, "Exactly five weapon profiles must exist");
        Check(WeaponCatalog.All.Count(x => x.Availability == WeaponAvailability.Free) == 2, "Exactly two weapons must be free");
        Check(WeaponCatalog.All.Count(x => x.Availability == WeaponAvailability.Premium) == 3, "Exactly three weapons must be premium");

        WeaponDefinition freeRifleA;
        Check(WeaponCatalog.TryGet(WeaponId.FreeRifleA, out freeRifleA), "Free Rifle A must exist");
        Check(freeRifleA.MagazineCapacity == 60, "Free Rifle A magazine capacity must be 60");
        Check(freeRifleA.StartingMagazineCount == 3, "Free Rifle A must start with three magazines");
        Check(freeRifleA.MagazineCapacity * freeRifleA.StartingMagazineCount == 180, "Free Rifle A must start with 180 rounds");

        double freeRifleTheoreticalDps = freeRifleA.Damage * (double)freeRifleA.RoundsPerSecond;

        foreach (WeaponDefinition weapon in WeaponCatalog.All)
        {
            if (weapon.Availability == WeaponAvailability.Premium)
            {
                double weaponTheoreticalDps = weapon.Damage * (double)weapon.RoundsPerSecond;
                Check(weaponTheoreticalDps <= freeRifleTheoreticalDps,
                    weapon.DisplayName + " must remain a role-based sidegrade, not a higher raw-DPS paid upgrade");
            }

            Check(weapon.MagazineCapacity > 0, weapon.DisplayName + " must have a positive magazine capacity");
            Check(weapon.StartingMagazineCount > 0, weapon.DisplayName + " must have starting magazines");
            Check(weapon.Damage > 0, weapon.DisplayName + " must have positive damage");
            Check(weapon.RoundsPerSecond > 0f, weapon.DisplayName + " must have a positive fire cadence");
            Check(weapon.ReloadSeconds > 0f, weapon.DisplayName + " must have a reload duration");
            Check(weapon.EffectiveRange > 0f, weapon.DisplayName + " must have an effective range");
        }
    }

    private static void ValidateAmmoLifecycle()
    {
        WeaponDefinition freeRifleA;
        Check(WeaponCatalog.TryGet(WeaponId.FreeRifleA, out freeRifleA), "Ammo test needs Free Rifle A");

        WeaponAmmoState ammo = new WeaponAmmoState();
        Check(ammo.Initialize(freeRifleA), "Free Rifle A ammo profile must initialize");
        Check(ammo.CurrentMagazineRounds == 60, "First 60-round magazine must be loaded");
        Check(ammo.ReserveRounds == 120, "Two spare 60-round magazines must be in reserve");
        Check(ammo.TotalRemainingRounds == 180, "Starting ammo must total exactly 180");

        for (int shot = 0; shot < 60; shot++)
            Check(ammo.TryConsumeRound(), "Each of the loaded 60 rounds must be consumable");

        Check(ammo.IsMagazineEmpty, "Magazine must become empty after 60 shots");
        Check(ammo.CurrentMagazineRounds == 0 && ammo.ReserveRounds == 120, "Empty magazine must leave 120 rounds in reserve");
        Check(!ammo.TryConsumeRound(), "An empty magazine must not fire");

        Check(ammo.TryReload(), "Reload must transfer rounds from reserve");
        Check(ammo.CurrentMagazineRounds == 60 && ammo.ReserveRounds == 60, "First reload must leave one spare magazine");

        for (int shot = 0; shot < 60; shot++)
            Check(ammo.TryConsumeRound(), "Second magazine rounds must be consumable");
        Check(ammo.TryReload(), "Second reload must consume the final reserve magazine");
        Check(ammo.CurrentMagazineRounds == 60 && ammo.ReserveRounds == 0, "Second reload must leave no reserve ammo");

        for (int shot = 0; shot < 60; shot++)
            Check(ammo.TryConsumeRound(), "Final magazine rounds must be consumable");
        Check(ammo.TotalRemainingRounds == 0, "All 180 starting rounds must be exhausted");
        Check(!ammo.TryConsumeRound(), "No ammunition must remain after 180 shots");
        Check(!ammo.TryReload(), "Reload must fail when reserve ammunition is empty");

        Check(ammo.Initialize(freeRifleA), "New match must reinitialize the configured weapon");
        ammo.ResetForMatch(freeRifleA.StartingMagazineCount);
        Check(ammo.CurrentMagazineRounds == 60 && ammo.ReserveRounds == 120, "New match must restore the three-magazine profile");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
