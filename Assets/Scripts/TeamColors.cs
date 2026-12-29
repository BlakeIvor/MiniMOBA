using MobaShared;
using UnityEngine;

public static class TeamColors
{
    private static readonly Color Red = new Color(0.85f, 0.22f, 0.22f);
    private static readonly Color Blue = new Color(0.2f, 0.4f, 0.9f);

    public static Color Get(Team team) => team == Team.Red ? Red : Blue;
}
