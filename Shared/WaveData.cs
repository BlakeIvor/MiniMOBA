using System;

namespace MobaShared
{
    /// <summary>
    /// The waves of AI units, exported from the scene's WaveManager for the server to load.
    /// </summary>
    [Serializable]
    public class WaveData
    {
        public float firstWaveSeconds;
        public float waveIntervalSeconds;
        public float spawnSpacingSeconds;
        public WaveGroup[] groups = Array.Empty<WaveGroup>(); // Spawned in this order
    }

    /// <summary>A number of the same unit. Its index in the wave tells clients which prefab to show.</summary>
    [Serializable]
    public class WaveGroup
    {
        public string unitName = "";
        public int count;
        public MinionStats stats = new MinionStats();
    }

    [Serializable]
    public class MinionStats
    {
        public int maxHealth = 50;
        public int attackDamage = 3;
        public float attackIntervalSeconds = 1f;
        public float attackRange = 3f;       // Between the edges of both units
        public float projectileSpeed = 12f;  // World units per second
        public float moveSpeed = 3f;         // World units per second
        public float radius = 0.35f;
    }
}
