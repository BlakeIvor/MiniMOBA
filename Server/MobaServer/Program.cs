using System;

internal static class Program
{
    private static void Main(string[] args)
    {
        // Optional first argument: players per match, e.g. "dotnet run -- 1" for solo testing.
        int matchSize = args.Length > 0 && int.TryParse(args[0], out int size) ? Math.Clamp(size, 1, 4) : 2;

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

        new Matchmaker(new DevAuthenticator(), matchSize, map).Run();
    }
}