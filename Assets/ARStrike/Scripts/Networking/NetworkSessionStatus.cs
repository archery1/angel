namespace ARStrike.Networking
{
    /// <summary>
    /// State vocabulary for the future lobby/session service.
    /// No network connection is started by this enum.
    /// </summary>
    public enum NetworkSessionStatus
    {
        Offline = 0,
        StartingHost = 1,
        Hosting = 2,
        Joining = 3,
        ConnectedAsClient = 4,
        Stopping = 5,
        Failed = 6
    }
}
