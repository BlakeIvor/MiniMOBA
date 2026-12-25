using System;

internal static class Program
{
    private static void Main(string[] args)
    {
        // Optional first argument: players per match, e.g. "dotnet run -- 1" for solo testing.
        int matchSize = args.Length > 0 && int.TryParse(args[0], out int size) ? Math.Clamp(size, 1, 4) : 2;

        new Matchmaker(new DevAuthenticator(), matchSize).Run();
    }
}