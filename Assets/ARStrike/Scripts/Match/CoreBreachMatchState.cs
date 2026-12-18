using System;
using ARStrike.Core;

namespace ARStrike.Match
{
    /// <summary>
    /// Pure match state machine for Core Breach. It owns phase timing, score, sides and
    /// win decisions. A future NGO server component should be the only caller in live play.
    /// </summary>
    public sealed class CoreBreachMatchState
    {
        private int blueTeamSize;
        private int redTeamSize;
        private float phaseTimeRemaining;
        private float liveRoundTimeRemaining;

        public MatchPhase Phase { get; private set; }
        public int PlayerCount { get; private set; }
        public int RoundNumber { get; private set; }
        public int BlueRounds { get; private set; }
        public int RedRounds { get; private set; }
        public float PhaseTimeRemaining { get { return phaseTimeRemaining; } }
        public float LiveRoundTimeRemaining { get { return liveRoundTimeRemaining; } }
        public int BlueTeamSize { get { return blueTeamSize; } }
        public int RedTeamSize { get { return redTeamSize; } }
        public bool HasRoundWinner { get; private set; }
        public TeamSide RoundWinner { get; private set; }
        public CoreObjectiveState Objective { get; private set; }

        public TeamSide AttackingSide
        {
            get { return MatchRoundRules.GetAttackingSide(RoundNumber); }
        }

        public TeamSide DefendingSide
        {
            get { return AttackingSide == TeamSide.Blue ? TeamSide.Red : TeamSide.Blue; }
        }

        public event Action<TeamSide, int, int, int> RoundCompleted;
        public event Action<TeamSide, int, int> MatchCompleted;

        public CoreBreachMatchState()
        {
            Objective = new CoreObjectiveState();
            Phase = MatchPhase.WaitingForPlayers;
        }

        public bool StartMatch(int playerCount)
        {
            int blue;
            int red;
            if (!MatchPlayerCount.IsValid(playerCount)
                || !MatchTeamBalancer.TryGetTeamSizes(playerCount, out blue, out red))
                return false;

            PlayerCount = playerCount;
            blueTeamSize = blue;
            redTeamSize = red;
            BlueRounds = 0;
            RedRounds = 0;
            RoundNumber = 1;
            RoundWinner = TeamSide.Blue;
            HasRoundWinner = false;
            liveRoundTimeRemaining = GameRules.RoundDurationSeconds;
            phaseTimeRemaining = GameRules.LoadoutPhaseSeconds;
            Objective.Reset();
            Phase = MatchPhase.LoadoutPhase;
            return true;
        }

        public bool TryBeginPlant(
            TeamSide actorTeam,
            bool actorAlive,
            bool insideSite,
            bool carryingCore,
            string siteId)
        {
            if (Phase != MatchPhase.LiveRound
                || liveRoundTimeRemaining < GameRules.PlantDurationSeconds)
                return false;

            return Objective.TryBeginPlant(
                actorTeam,
                AttackingSide,
                actorAlive,
                insideSite,
                carryingCore,
                true,
                siteId);
        }

        public bool TryBeginDisarm(TeamSide actorTeam, bool actorAlive, bool insideActiveSite)
        {
            if (Phase != MatchPhase.LiveRound)
                return false;

            return Objective.TryBeginDisarm(
                actorTeam,
                AttackingSide,
                actorAlive,
                insideActiveSite,
                true);
        }

        /// <summary>
        /// Advances the match clock. During a plant, plantConditionsValid must remain true
        /// (alive, in site, carrying the Core and uninterrupted). During a disarm,
        /// disarmConditionsValid must remain true (alive, in site and uninterrupted).
        /// These conditions must be calculated by the authoritative server, never trusted
        /// from a client-supplied "completed" result.
        /// </summary>
        public void Tick(float deltaSeconds, bool plantConditionsValid, bool disarmConditionsValid)
        {
            float remaining = Math.Max(0f, deltaSeconds);
            if (remaining <= 0f)
                return;

            // Process large frame deltas across phase boundaries deterministically.
            while (remaining > 0f)
            {
                if (Phase == MatchPhase.LoadoutPhase)
                {
                    float step = Math.Min(remaining, phaseTimeRemaining);
                    phaseTimeRemaining -= step;
                    remaining -= step;

                    if (phaseTimeRemaining <= 0f)
                    {
                        Phase = MatchPhase.LiveRound;
                        liveRoundTimeRemaining = GameRules.RoundDurationSeconds;
                    }

                    continue;
                }

                if (Phase == MatchPhase.RoundOver)
                {
                    float step = Math.Min(remaining, phaseTimeRemaining);
                    phaseTimeRemaining -= step;
                    remaining -= step;

                    if (phaseTimeRemaining <= 0f)
                        BeginNextRound();

                    continue;
                }

                if (Phase != MatchPhase.LiveRound)
                    return;

                if (Objective.Phase == CoreObjectivePhase.Disarmed)
                {
                    CompleteRound(DefendingSide);
                    return;
                }

                if (Objective.Phase == CoreObjectivePhase.Detonated)
                {
                    CompleteRound(AttackingSide);
                    return;
                }

                if (Objective.Phase == CoreObjectivePhase.Planting)
                {
                    if (!plantConditionsValid)
                    {
                        Objective.AdvancePlant(remaining, false);
                        // A cancelled plant consumes the same elapsed round time.
                    }
                    else
                    {
                        float plantTimeLeft = Math.Max(0f,
                            GameRules.PlantDurationSeconds - Objective.PlantProgress);

                        // If plant completion and the round clock hit the same boundary,
                        // a valid completed plant takes precedence.
                        if (plantTimeLeft <= remaining && plantTimeLeft <= liveRoundTimeRemaining)
                        {
                            Objective.AdvancePlant(plantTimeLeft, true);
                            liveRoundTimeRemaining -= plantTimeLeft;
                            remaining -= plantTimeLeft;

                            if (Objective.Phase == CoreObjectivePhase.Detonated)
                            {
                                CompleteRound(AttackingSide);
                                return;
                            }

                            if (remaining > 0f && Objective.IsArmed)
                            {
                                Objective.AdvanceActiveTime(remaining, disarmConditionsValid);
                                if (Objective.Phase == CoreObjectivePhase.Disarmed)
                                    CompleteRound(DefendingSide);
                                else if (Objective.Phase == CoreObjectivePhase.Detonated)
                                    CompleteRound(AttackingSide);
                            }

                            return;
                        }

                        if (liveRoundTimeRemaining <= remaining)
                        {
                            Objective.AdvancePlant(liveRoundTimeRemaining, true);
                            liveRoundTimeRemaining = 0f;
                            CompleteRound(DefendingSide);
                            return;
                        }

                        Objective.AdvancePlant(remaining, true);
                        liveRoundTimeRemaining -= remaining;
                        return;
                    }
                }

                if (Objective.IsArmed)
                {
                    Objective.AdvanceActiveTime(remaining, disarmConditionsValid);
                    if (Objective.Phase == CoreObjectivePhase.Disarmed)
                        CompleteRound(DefendingSide);
                    else if (Objective.Phase == CoreObjectivePhase.Detonated)
                        CompleteRound(AttackingSide);

                    return;
                }

                float liveStep = Math.Min(remaining, liveRoundTimeRemaining);
                liveRoundTimeRemaining -= liveStep;
                remaining -= liveStep;

                if (liveRoundTimeRemaining <= 0f)
                {
                    CompleteRound(DefendingSide);
                    continue;
                }
            }
        }

        /// <summary>
        /// Resolves elimination using authoritative alive-player counts. Once the Core is
        /// active, eliminating all attackers does not cancel the countdown; defenders may
        /// still have to disarm it.
        /// </summary>
        public bool TryResolveElimination(int blueAlive, int redAlive)
        {
            if (Phase != MatchPhase.LiveRound
                || blueAlive < 0 || blueAlive > blueTeamSize
                || redAlive < 0 || redAlive > redTeamSize)
                return false;

            if (Objective.Phase == CoreObjectivePhase.Disarmed)
            {
                CompleteRound(DefendingSide);
                return true;
            }

            if (Objective.Phase == CoreObjectivePhase.Detonated)
            {
                CompleteRound(AttackingSide);
                return true;
            }

            int attackersAlive = AttackingSide == TeamSide.Blue ? blueAlive : redAlive;
            int defendersAlive = DefendingSide == TeamSide.Blue ? blueAlive : redAlive;

            if (Objective.IsArmed)
            {
                if (defendersAlive == 0)
                {
                    CompleteRound(AttackingSide);
                    return true;
                }

                return false;
            }

            if (attackersAlive == 0)
            {
                CompleteRound(DefendingSide);
                return true;
            }

            if (defendersAlive == 0)
            {
                CompleteRound(AttackingSide);
                return true;
            }

            return false;
        }

        private void CompleteRound(TeamSide winner)
        {
            if (Phase != MatchPhase.LiveRound)
                return;

            RoundWinner = winner;
            HasRoundWinner = true;

            if (winner == TeamSide.Blue)
                BlueRounds++;
            else
                RedRounds++;

            Objective.Reset();
            RoundCompleted?.Invoke(winner, RoundNumber, BlueRounds, RedRounds);

            if (MatchRoundRules.IsMatchWon(BlueRounds, RedRounds) || RoundNumber >= GameRules.RegulationRounds)
            {
                Phase = MatchPhase.MatchOver;
                MatchCompleted?.Invoke(winner, BlueRounds, RedRounds);
                return;
            }

            Phase = MatchPhase.RoundOver;
            phaseTimeRemaining = GameRules.RoundResultSeconds;
        }

        private void BeginNextRound()
        {
            RoundNumber++;
            HasRoundWinner = false;
            phaseTimeRemaining = GameRules.LoadoutPhaseSeconds;
            liveRoundTimeRemaining = GameRules.RoundDurationSeconds;
            Objective.Reset();
            Phase = MatchPhase.LoadoutPhase;
        }
    }
}
