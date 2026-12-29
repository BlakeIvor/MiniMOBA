using System;
using MobaShared;

internal static class Program
{
    private static void Main()
    {
        string mapPath = Path.Combine(AppContext.BaseDirectory, "Maps", "map.json");
        NavMap map;

        try
        {
            map = NavMap.Load(mapPath);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Could not load {mapPath}: {ex.Message}");
            Console.WriteLine("In Unity, run MiniMOBA > Bake Walkable Map, then rebuild the server.");
            Environment.ExitCode = 1;
            return;
        }

        if (map.Towers.Count == 0)
        {
            Console.WriteLine("Warning: this map has no towers. If it should, run MiniMOBA > Bake Walkable Map in Unity again.");
        }

        new Matchmaker(new DevAuthenticator(), map, LoadWaves()).Run();
    }

    private static WaveData LoadWaves()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Maps", "waves.json");

        try
        {
            return WaveSpawner.Load(path);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Warning: matches will have no waves. Could not load {path}: {ex.Message}");
            Console.WriteLine("In Unity, run MiniMOBA > Export Waves, then rebuild the server.");
            return new WaveData { waveIntervalSeconds = 1f };
        }
    }
}