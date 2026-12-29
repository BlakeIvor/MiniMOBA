using System;
using System.Linq;
using MobaShared;
using UnityEngine;

/// <summary>
/// Sets up the waves of AI units that both teams get. Needs one in the scene. The server runs the waves, so
/// changes only take effect after MiniMOBA > Export Waves and a server rebuild.
/// </summary>
public class WaveManager : MonoBehaviour
{
    [Serializable]
    private class Group
    {
        public MinionController prefab;
        [Min(0)] public int count = 5;
    }

    [Header("Timing (seconds)")]
    [Tooltip("Time from the start of the match to the first wave.")]
    [SerializeField, Min(0f)] private float firstWaveDelay = 5f;
    [Tooltip("Time from the start of one wave to the next.")]
    [SerializeField, Min(1f)] private float waveInterval = 30f;
    [Tooltip("Time between two units of a wave, so they walk in a line.")]
    [SerializeField, Min(0f)] private float spawnSpacing = 0.4f;

    [Header("Units per team in each wave, spawned from top to bottom")]
    [SerializeField] private Group[] groups = Array.Empty<Group>();

    public bool TryGetPrefab(int groupIndex, out MinionController prefab)
    {
        prefab = groupIndex >= 0 && groupIndex < groups.Length ? groups[groupIndex].prefab : null;
        return prefab != null;
    }

    /// <summary>The waves in the form the server loads.</summary>
    public WaveData GetData()
    {
        return new WaveData
        {
            firstWaveSeconds = firstWaveDelay,
            waveIntervalSeconds = waveInterval,
            spawnSpacingSeconds = spawnSpacing,
            groups = groups.Select(group => new WaveGroup
            {
                unitName = group.prefab.name,
                count = group.count,
                stats = group.prefab.GetStats()
            }).ToArray()
        };
    }

    /// <summary>Whether there is at least one group and all of them have a prefab.</summary>
    public bool IsComplete => groups.Length > 0 && groups.All(group => group.prefab != null);
}
