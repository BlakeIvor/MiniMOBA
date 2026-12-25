namespace MobaShared
{
    public enum MessageType : byte
    {
        RegisterRequest = 0,
        RegisterAcknowledge = 1,
        PlayerSpawn = 2,
        PlayerMovement = 3,
        GameStateUpdate = 4,
        LoginRequest = 5,     // client -> matchmaker: username, password
        LoginFailed = 6,      // matchmaker -> client: reason
        MatchFound = 7        // matchmaker -> client: port, ticket
    }
}