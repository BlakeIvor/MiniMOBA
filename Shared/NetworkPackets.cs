namespace MobaShared
{
    public enum PacketType : byte
    {
        JoinRequest = 1,
        PlayerSpawn = 2,
        PlayerInput = 3,
        GameStateUpdate = 4
    }

    // Fixed layout struct to safely share 2D vector data
    public struct NetVector2
    {
        public float X;
        public float Y;

        public NetVector2(float x, float y) { X = x; Y = y; }
    }

    // Packet sent from Client to Server
    public struct PlayerInputPacket
    {
        public float HorizontalInput;
        public float VerticalInput;
    }

    // Data structure for an individual player's state
    public struct PlayerStateData
    {
        public int PeerId;
        public NetVector2 Position;
    }
}