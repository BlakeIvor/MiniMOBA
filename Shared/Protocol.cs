namespace MobaShared
{
    public enum MessageType : byte
    {
        RegisterRequest = 0,     // client -> match
        RegisterAcknowledge = 1, // match -> client: player id
        PlayerSpawn = 2,         // match -> client: player id, name, team, x, y, server time. Also sent on respawn
        PlayerMovement = 3,      // client -> match: player id, x, y
        MatchStarted = 4,        // match -> client
        LoginRequest = 5,        // client -> matchmaker: username, password
        LoginFailed = 6,         // matchmaker -> client: reason
        MatchFound = 7,          // matchmaker -> client: port, ticket
        SetReady = 8,            // client -> match: ready
        LobbyState = 9,          // match -> client: countdown ms left (-1 = none), player count, then id, name, team, ready each
        UnitStats = 10,          // match -> client: unit id, health, max health, mana, max mana
        UnitDied = 11,           // match -> client: unit id
        PlayerLeft = 12,         // match -> client: player id
        AttackUnit = 13,         // client -> match: target unit id
        TowerSpawn = 14,         // match -> client: unit id, team, x, y
        ProjectileFired = 15,    // match -> client: attacker unit id, target unit id, travel ms
        MinionSpawn = 16,        // match -> client: unit id, wave group index, team, x, y, server time
        UnitsMoved = 17          // match -> client: server time, unit count, then unit id, x, y each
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
