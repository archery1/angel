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
            ValidateCoreObjective();
            ValidateCoreBreachMatch();

            Console.WriteLine("PASS: AR STRIKE teams, round state, Core plant/disarm/detonation, match scoring, weapon balance and finite ammo lifecycle.");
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
        Check(GameRules.SprintSpeed > GameRules.WalkSpeed, "Sprint must be faster than standard movement");
        Check(GameRules.CrouchSpeed < GameRules.WalkSpeed, "Crouch movement must remain slower than walking");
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

    private static void ValidateCoreObjective()
    {
        CoreObjectiveState objective = new CoreObjectiveState();

        Check(!objective.TryBeginPlant(TeamSide.Blue, TeamSide.Red, true, true, true, true, "A"),
            "Defenders must not be allowed to plant");
        Check(!objective.TryBeginPlant(TeamSide.Red, TeamSide.Red, false, true, true, true, "A"),
            "A dead attacker must not plant");
        Check(!objective.TryBeginPlant(TeamSide.Red, TeamSide.Red, true, false, true, true, "A"),
            "Planting outside the site must be rejected");
        Check(objective.TryBeginPlant(TeamSide.Red, TeamSide.Red, true, true, true, true, " A "),
            "A living attacker carrying the Core may begin planting at a valid site");
        Check(objective.SiteId == "A", "Site ID must be normalized");

        Check(!objective.AdvancePlant(2f, true), "Planting must not finish early");
        Check(!objective.AdvancePlant(1f, false), "Leaving the site or taking damage must cancel planting");
        Check(objective.Phase == CoreObjectivePhase.Inactive, "Cancelled planting must return the Core to inactive");
        Check(objective.PlantProgress == 0f, "Cancelled planting must clear progress");

        Check(objective.TryBeginPlant(TeamSide.Red, TeamSide.Red, true, true, true, true, "B"),
            "Planting may restart at the second site");
        Check(!objective.AdvancePlant(3f, true), "Three seconds is not enough to plant");
        Check(objective.AdvancePlant(1f, true), "Planting must complete at four seconds");
        Check(objective.Phase == CoreObjectivePhase.Active, "Successful plant must activate the Core");
        Check(objective.CountdownRemaining == GameRules.CoreCountdownSeconds, "Activation must start the 35-second countdown");

        Check(!objective.TryBeginDisarm(TeamSide.Red, TeamSide.Red, true, true, true),
            "Attackers must not be allowed to disarm their own Core");
        Check(!objective.TryBeginDisarm(TeamSide.Blue, TeamSide.Red, false, true, true),
            "A dead defender must not disarm");
        Check(objective.TryBeginDisarm(TeamSide.Blue, TeamSide.Red, true, true, true),
            "A living defender at the active site may begin disarming");

        objective.AdvanceActiveTime(3f, true);
        Check(objective.DisarmProgress == 3f, "Disarm progress must advance while valid");
        Check(objective.CountdownRemaining == 32f, "Core countdown must continue during disarm");
        objective.AdvanceActiveTime(1f, false);
        Check(objective.Phase == CoreObjectivePhase.Active, "Damage or leaving must interrupt disarm");
        Check(objective.DisarmProgress == 0f, "Interrupted disarm must reset progress");
        Check(objective.CountdownRemaining == 31f, "Interrupted disarm must not pause the Core countdown");

        Check(objective.TryBeginDisarm(TeamSide.Blue, TeamSide.Red, true, true, true),
            "Defender may restart disarm after interruption");
        objective.AdvanceActiveTime(5f, true);
        Check(objective.Phase == CoreObjectivePhase.Disarming, "Five seconds must not complete a six-second disarm");
        objective.AdvanceActiveTime(1f, true);
        Check(objective.Phase == CoreObjectivePhase.Disarmed, "Six valid seconds must disarm the Core");
        Check(objective.IsResolved, "Disarmed Core must be resolved");

        objective.Reset();
        Check(objective.TryBeginPlant(TeamSide.Red, TeamSide.Red, true, true, true, true, "A"), "Detonation test plant must start");
        Check(objective.AdvancePlant(4f, true), "Detonation test plant must complete");
        objective.AdvanceActiveTime(35f, false);
        Check(objective.Phase == CoreObjectivePhase.Detonated, "Core must detonate when its countdown expires");

        objective.Reset();
        Check(objective.TryBeginPlant(TeamSide.Red, TeamSide.Red, true, true, true, true, "A"), "Tie-boundary test plant must start");
        objective.AdvancePlant(4f, true);
        objective.AdvanceActiveTime(29f, false);
        Check(objective.CountdownRemaining == 6f, "Boundary test must leave exactly six seconds");
        Check(objective.TryBeginDisarm(TeamSide.Blue, TeamSide.Red, true, true, true), "Boundary test disarm must start");
        objective.AdvanceActiveTime(6f, true);
        Check(objective.Phase == CoreObjectivePhase.Disarmed, "A valid disarm completed exactly at countdown expiry must win deterministically");

        objective.Reset();
        Check(objective.TryBeginPlant(TeamSide.Red, TeamSide.Red, true, true, true, true, "B"), "Late disarm test plant must start");
        objective.AdvancePlant(4f, true);
        objective.AdvanceActiveTime(32f, false);
        Check(objective.TryBeginDisarm(TeamSide.Blue, TeamSide.Red, true, true, true), "Late disarm test must begin with three seconds left");
        objective.AdvanceActiveTime(4f, true);
        Check(objective.Phase == CoreObjectivePhase.Detonated, "Core must detonate when the countdown expires before a six-second disarm");
    }

    private static void ValidateCoreBreachMatch()
    {
        CoreBreachMatchState match = new CoreBreachMatchState();
        Check(!match.StartMatch(1), "A one-player match must not start");
        Check(match.StartMatch(8), "An eight-player match must start");
        Check(match.BlueTeamSize == 4 && match.RedTeamSize == 4, "Eight players must create two 4-player teams");
        Check(match.AttackingSide == TeamSide.Red, "Red must attack first");

        for (int round = 1; round <= 4; round++)
        {
            match.Tick(GameRules.LoadoutPhaseSeconds, false, false);
            Check(match.Phase == MatchPhase.LiveRound, "Loadout phase must transition into live round");
            Check(match.AttackingSide == TeamSide.Red, "Red must attack in the first four rounds");
            Check(match.TryResolveElimination(0, 4), "Eliminating all defenders must win the round for attackers");
            Check(match.RedRounds == round, "Red round score must increment exactly once");

            if (round < 4)
            {
                match.Tick(GameRules.RoundResultSeconds, false, false);
                Check(match.Phase == MatchPhase.LoadoutPhase, "Round result must transition into next loadout phase");
            }
        }

        match.Tick(GameRules.RoundResultSeconds, false, false);
        Check(match.RoundNumber == 5, "Fifth round must begin after four completed rounds");
        Check(match.AttackingSide == TeamSide.Blue, "Teams must switch attack/defend roles after round four");

        for (int round = 5; round <= 9; round++)
        {
            match.Tick(GameRules.LoadoutPhaseSeconds, false, false);
            Check(match.Phase == MatchPhase.LiveRound, "Second-half loadout must transition into live play");
            Check(match.AttackingSide == TeamSide.Blue, "Blue must attack after the side switch");
            Check(match.TryResolveElimination(4, 0), "Eliminating all defenders must win the round for Blue attackers");
            Check(match.BlueRounds == round - 4, "Blue score must increment exactly once");

            if (round < 9)
                match.Tick(GameRules.RoundResultSeconds, false, false);
        }

        Check(match.Phase == MatchPhase.MatchOver, "First team to five must end the match");
        Check(match.BlueRounds == 5 && match.RedRounds == 4, "Best-of-nine match must finish 5-4 in this test");

        CoreBreachMatchState timeout = new CoreBreachMatchState();
        Check(timeout.StartMatch(2), "Timeout test match must start");
        timeout.Tick(GameRules.LoadoutPhaseSeconds, false, false);
        timeout.Tick(GameRules.RoundDurationSeconds, false, false);
        Check(timeout.Phase == MatchPhase.RoundOver, "Unplanted Core at round timeout must end the round");
        Check(timeout.RoundWinner == TeamSide.Blue, "Defenders must win when the round timer expires without a plant");

        CoreBreachMatchState detonation = new CoreBreachMatchState();
        Check(detonation.StartMatch(2), "Detonation test match must start");
        detonation.Tick(GameRules.LoadoutPhaseSeconds, false, false);
        Check(detonation.TryBeginPlant(TeamSide.Red, true, true, true, "A"),
            "Attacking player must be able to start the Core plant");
        detonation.Tick(GameRules.PlantDurationSeconds, true, false);
        Check(detonation.Objective.IsArmed, "Successful match plant must arm the Core");
        Check(!detonation.TryResolveElimination(1, 0), "Eliminating all attackers after a plant must not cancel the active Core");
        Check(detonation.Phase == MatchPhase.LiveRound, "Round must continue while defenders may still disarm");
        detonation.Tick(GameRules.CoreCountdownSeconds, false, false);
        Check(detonation.Phase == MatchPhase.RoundOver, "Core detonation must end the round");
        Check(detonation.RoundWinner == TeamSide.Red, "Attackers must win when the Core detonates");

        CoreBreachMatchState disarm = new CoreBreachMatchState();
        Check(disarm.StartMatch(2), "Disarm test match must start");
        disarm.Tick(GameRules.LoadoutPhaseSeconds, false, false);
        Check(disarm.TryBeginPlant(TeamSide.Red, true, true, true, "B"),
            "Attacking player must start the disarm test plant");
        disarm.Tick(GameRules.PlantDurationSeconds, true, false);
        Check(disarm.TryBeginDisarm(TeamSide.Blue, true, true),
            "Defender must be able to start disarming");
        disarm.Tick(GameRules.DisarmDurationSeconds, false, true);
        Check(disarm.Phase == MatchPhase.RoundOver, "Successful disarm must end the round");
        Check(disarm.RoundWinner == TeamSide.Blue, "Defenders must win after a successful disarm");

        CoreBreachMatchState cancelledPlant = new CoreBreachMatchState();
        Check(cancelledPlant.StartMatch(2), "Cancelled plant test match must start");
        cancelledPlant.Tick(GameRules.LoadoutPhaseSeconds, false, false);
        Check(cancelledPlant.TryBeginPlant(TeamSide.Red, true, true, true, "A"), "Plant must start");
        cancelledPlant.Tick(2f, true, false);
        Check(cancelledPlant.Objective.Phase == CoreObjectivePhase.Planting, "Plant must remain in progress after two seconds");
        cancelledPlant.Tick(1f, false, false);
        Check(cancelledPlant.Objective.Phase == CoreObjectivePhase.Inactive, "Leaving or taking damage must cancel an in-progress plant");

        CoreBreachMatchState plantAtExpiry = new CoreBreachMatchState();
        Check(plantAtExpiry.StartMatch(2), "Plant-at-expiry test match must start");
        plantAtExpiry.Tick(GameRules.LoadoutPhaseSeconds, false, false);
        plantAtExpiry.Tick(GameRules.RoundDurationSeconds - GameRules.PlantDurationSeconds, false, false);
        Check(plantAtExpiry.TryBeginPlant(TeamSide.Red, true, true, true, "A"),
            "A plant may begin when exactly four seconds remain");
        plantAtExpiry.Tick(GameRules.PlantDurationSeconds, true, false);
        Check(plantAtExpiry.Objective.IsArmed && plantAtExpiry.Phase == MatchPhase.LiveRound,
            "A valid plant completing exactly at round expiry must take precedence");
        Check(!plantAtExpiry.TryBeginPlant(TeamSide.Red, true, true, true, "B"),
            "A second site cannot be planted once the Core is armed");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
