namespace MobaShared
{
    public enum MessageType : byte
    {
        RegisterRequest = 0,     // client -> match
        RegisterAcknowledge = 1, // match -> client: player id
        PlayerSpawn = 2,         // match -> client: player id, name, team, x, y, server time. Also sent on respawn
        PlayerMovement = 3,      // client -> match: player id, x, y. match -> client: player id, x, y, server time
        MatchStarted = 4,        // match -> client
        LoginRequest = 5,        // client -> matchmaker: username, password
        LoginFailed = 6,         // matchmaker -> client: reason
        MatchFound = 7,          // matchmaker -> client: port, ticket
        SetReady = 8,            // client -> match: ready
        LobbyState = 9,          // match -> client: countdown ms left (-1 = none), player count, then id, name, team, ready each
        PlayerStats = 10,        // match -> client: player id, health, max health, mana, max mana
        PlayerDied = 11,         // match -> client: player id
        PlayerLeft = 12,         // match -> client: player id
        DebugHurtSelf = 13       // client -> match. Testing aid, see GameServer.EnableDebugCommands
    }

    public enum Team : byte
    {
        Red = 0,
        Blue = 1
    }

    public static class MatchRules
    {
        public const int MaxPlayersPerTeam = 3;
        public const int MaxPlayers = MaxPlayersPerTeam * 2;
    }
}
