using System;

namespace ARStrike.Networking
{
    [Serializable]
    internal sealed class ARStrikeServerMatchRequest
    {
        public string matchId;
    }

    [Serializable]
    internal sealed class ARStrikeServerRegistrationRequest
    {
        public string matchId;
        public string address;
        public int port;
    }
}
