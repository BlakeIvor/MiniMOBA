using System.IO;
using System.Linq;
using MobaShared;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Exports the scene's WaveManager, including the stats of its unit prefabs, for the server.
/// </summary>
public static class WaveExporter
{
    private const string OutputPath = "Shared/Maps/waves.json"; // Relative to the project root

    [MenuItem("MiniMOBA/Export Waves")]
    public static void Export()
    {
        WaveManager[] managers = Object.FindObjectsByType<WaveManager>(FindObjectsSortMode.None);
        if (managers.Length != 1)
        {
            Debug.LogError($"Export failed: expected one WaveManager in the open scene, found {managers.Length}.");
            return;
        }

        if (!managers[0].IsComplete)
        {
            Debug.LogError("Export failed: the WaveManager needs at least one group, and every group needs a prefab.", managers[0]);
            return;
        }

        WaveData data = managers[0].GetData();
        File.WriteAllText(OutputPath, JsonUtility.ToJson(data, true) + "\n");
        AssetDatabase.Refresh();

        string units = string.Join(", ", data.groups.Select(group => $"{group.count} {group.unitName}"));
        Debug.Log($"Exported waves of {units} per team to {OutputPath}. Rebuild and restart the server to use it.");
    }
}
