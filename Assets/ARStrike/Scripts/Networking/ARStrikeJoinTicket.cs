using System;

namespace ARStrike.Networking
{
    [Serializable]
    public sealed class ARStrikeJoinTicketPayload
    {
        public int version = 1;
        public string matchId;
        public string ticket;
    }

    [Serializable]
    internal sealed class ARStrikeTicketConsumeRequest
    {
        public string matchId;
        public string ticket;
        public string leaseToken;
    }

    [Serializable]
    internal sealed class ARStrikeTicketConsumeResponse
    {
        public bool approved;
        public string playerId;
        public string matchId;
        public long expiresAt;
        public string reason;
    }
}
