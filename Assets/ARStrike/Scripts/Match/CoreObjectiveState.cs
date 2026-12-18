using System;
using ARStrike.Core;

namespace ARStrike.Match
{
    public enum CoreObjectivePhase
    {
        Inactive = 0,
        Planting = 1,
        Active = 2,
        Disarming = 3,
        Disarmed = 4,
        Detonated = 5
    }

    /// <summary>
    /// Deterministic Core objective state machine.
    /// Call only from the authoritative match simulation; clients submit intent, not outcomes.
    /// </summary>
    public sealed class CoreObjectiveState
    {
        private float plantProgress;
        private float disarmProgress;
        private float countdownRemaining;

        public CoreObjectivePhase Phase { get; private set; }
        public string SiteId { get; private set; }
        public float PlantProgress { get { return plantProgress; } }
        public float DisarmProgress { get { return disarmProgress; } }
        public float CountdownRemaining { get { return countdownRemaining; } }
        public bool IsArmed { get { return Phase == CoreObjectivePhase.Active || Phase == CoreObjectivePhase.Disarming; } }
        public bool IsResolved { get { return Phase == CoreObjectivePhase.Disarmed || Phase == CoreObjectivePhase.Detonated; } }

        public bool TryBeginPlant(
            TeamSide actorTeam,
            TeamSide attackingTeam,
            bool actorAlive,
            bool insideSite,
            bool carryingCore,
            bool roundIsLive,
            string siteId)
        {
            if (Phase != CoreObjectivePhase.Inactive
                || actorTeam != attackingTeam
                || !actorAlive
                || !insideSite
                || !carryingCore
                || !roundIsLive
                || string.IsNullOrWhiteSpace(siteId))
                return false;

            SiteId = siteId.Trim();
            Phase = CoreObjectivePhase.Planting;
            plantProgress = 0f;
            disarmProgress = 0f;
            countdownRemaining = 0f;
            return true;
        }

        /// <summary>
        /// Advances planting. Leaving the site, dying, taking damage or losing the Core
        /// must be passed as validConditions=false and cancels all planting progress.
        /// Returns true only when the plant action completes.
        /// </summary>
        public bool AdvancePlant(float deltaSeconds, bool validConditions)
        {
            if (Phase != CoreObjectivePhase.Planting)
                return false;

            if (!validConditions)
            {
                CancelPlant();
                return false;
            }

            plantProgress += Math.Max(0f, deltaSeconds);
            if (plantProgress < GameRules.PlantDurationSeconds)
                return false;

            float overrun = Math.Max(0f, plantProgress - GameRules.PlantDurationSeconds);
            plantProgress = 0f;
            countdownRemaining = Math.Max(0f, GameRules.CoreCountdownSeconds - overrun);
            Phase = countdownRemaining <= 0f
                ? CoreObjectivePhase.Detonated
                : CoreObjectivePhase.Active;

            return true;
        }

        public bool TryBeginDisarm(
            TeamSide actorTeam,
            TeamSide attackingTeam,
            bool actorAlive,
            bool insideActiveSite,
            bool roundIsLive)
        {
            if (Phase != CoreObjectivePhase.Active
                || actorTeam == attackingTeam
                || !actorAlive
                || !insideActiveSite
                || !roundIsLive)
                return false;

            Phase = CoreObjectivePhase.Disarming;
            disarmProgress = 0f;
            return true;
        }

        /// <summary>
        /// Advances disarm progress and the active Core countdown together.
        /// If disarm completes on the same simulation boundary as detonation, a completed
        /// valid disarm wins that boundary. Leaving, dying or taking damage resets disarm
        /// progress but does not stop the Core countdown.
        /// </summary>
        public void AdvanceActiveTime(float deltaSeconds, bool disarmConditionsValid)
        {
            if (!IsArmed)
                return;

            float delta = Math.Max(0f, deltaSeconds);
            if (delta <= 0f)
                return;

            if (Phase == CoreObjectivePhase.Disarming)
            {
                if (!disarmConditionsValid)
                {
                    Phase = CoreObjectivePhase.Active;
                    disarmProgress = 0f;
                }
                else
                {
                    float disarmTimeLeft = Math.Max(0f, GameRules.DisarmDurationSeconds - disarmProgress);

                    // A valid disarm completed at the same tick boundary takes precedence.
                    if (disarmTimeLeft <= delta && disarmTimeLeft <= countdownRemaining)
                    {
                        disarmProgress = GameRules.DisarmDurationSeconds;
                        countdownRemaining = Math.Max(0f, countdownRemaining - disarmTimeLeft);
                        Phase = CoreObjectivePhase.Disarmed;
                        return;
                    }

                    if (countdownRemaining <= delta)
                    {
                        countdownRemaining = 0f;
                        Phase = CoreObjectivePhase.Detonated;
                        return;
                    }

                    disarmProgress += delta;
                    countdownRemaining -= delta;
                    return;
                }
            }

            if (countdownRemaining <= delta)
            {
                countdownRemaining = 0f;
                Phase = CoreObjectivePhase.Detonated;
                return;
            }

            countdownRemaining -= delta;
        }

        public void CancelPlant()
        {
            if (Phase != CoreObjectivePhase.Planting)
                return;

            Phase = CoreObjectivePhase.Inactive;
            SiteId = null;
            plantProgress = 0f;
            countdownRemaining = 0f;
        }

        public void Reset()
        {
            Phase = CoreObjectivePhase.Inactive;
            SiteId = null;
            plantProgress = 0f;
            disarmProgress = 0f;
            countdownRemaining = 0f;
        }
    }
}
