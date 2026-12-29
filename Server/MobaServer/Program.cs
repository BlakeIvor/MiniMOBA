using System;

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

        new Matchmaker(new DevAuthenticator(), map).Run();
    }
}