using System.Text.Json;
using MobaShared;

/// <summary>
/// Decides when the units of each wave spawn. Both teams get the same waves.
/// </summary>
public sealed class WaveSpawner
{
    private readonly WaveData data;
    private readonly List<int> unitsInWave = new(); // Group index of each unit, in spawn order
    private int waveStartsAtMs;
    private int nextUnit;

    public WaveSpawner(WaveData data)
    {
        this.data = data;
        waveStartsAtMs = (int)(data.firstWaveSeconds * 1000f);

        for (int group = 0; group < data.groups.Length; group++)
        {
            unitsInWave.AddRange(Enumerable.Repeat(group, data.groups[group].count));
        }
    }

    /// <summary>Returns the group index of each unit that is due since the last call.</summary>
    /// <param name="playingMs">Time since the match started playing.</param>
    public IEnumerable<int> TakeDueUnits(int playingMs)
    {
        while (unitsInWave.Count > 0 && playingMs >= waveStartsAtMs + nextUnit * data.spawnSpacingSeconds * 1000f)
        {
            yield return unitsInWave[nextUnit++];

            if (nextUnit == unitsInWave.Count)
            {
                nextUnit = 0;
                waveStartsAtMs += (int)(data.waveIntervalSeconds * 1000f);
            }
        }
    }

    public static WaveData Load(string path)
    {
        var options = new JsonSerializerOptions { IncludeFields = true };
        WaveData data = JsonSerializer.Deserialize<WaveData>(File.ReadAllText(path), options)
            ?? throw new InvalidDataException("The file is empty.");

        if (data.firstWaveSeconds < 0f || data.waveIntervalSeconds < 1f || data.spawnSpacingSeconds < 0f)
        {
            throw new InvalidDataException("The wave times are invalid. Waves need at least 1 second between them.");
        }

        foreach (WaveGroup group in data.groups)
        {
            MinionStats stats = group.stats;
            if (group.count < 0 || stats.maxHealth < 1 || stats.attackDamage < 0 || stats.attackIntervalSeconds < 0.05f ||
                stats.attackRange < 0f || stats.projectileSpeed <= 0f || stats.moveSpeed < 0f || stats.radius <= 0f)
            {
                throw new InvalidDataException($"{group.unitName} has invalid stats.");
            }
        }

        return data;
    }
}
