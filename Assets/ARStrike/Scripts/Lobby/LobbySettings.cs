using ARStrike.Core;
using ARStrike.Match;
using UnityEngine;

namespace ARStrike.Lobby
{
    [System.Serializable]
    public sealed class LobbySettings
    {
        [SerializeField, Range(GameRules.MinPlayersPerMatch, GameRules.MaxPlayersPerMatch)]
        private int maxPlayers = GameRules.MaxPlayersPerMatch;

        public int MaxPlayers
        {
            get { return maxPlayers; }
        }

        public bool TrySetMaxPlayers(int value)
        {
            if (!MatchPlayerCount.IsValid(value))
                return false;

            maxPlayers = value;
            return true;
        }
    }
}
