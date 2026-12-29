using System.Collections.Generic;
using MobaShared;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Owns the lobby window and the units in the scene. The server decides everything shown here.
/// </summary>
public class GameController : MonoBehaviour
{
    public static GameController Instance { get; private set; } // Singleton instance

    [Header("Lobby UI References")]
    [SerializeField] private GameObject startGameUI;
    [SerializeField] private Button startGameButton;

    [SerializeField] private PlayerController playerPrefab; // Reference to the default player prefab

    private readonly Dictionary<int, UnitController> units = new Dictionary<int, UnitController>(); // Players, towers and minions
    private LobbyUI lobby;
    private WaveManager waveManager;

    public CommandMarkers CommandMarkers { get; private set; }

    private const float ClickMargin = 0.25f; // World units around a unit that still count as clicking it

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject); // Ensure only one instance exists
            return;
        }

        Instance = this;
        waveManager = FindFirstObjectByType<WaveManager>();
        CommandMarkers = FindOrAdd<CommandMarkers>();
        FindOrAdd<Reticle>();
        lobby = startGameUI.AddComponent<LobbyUI>();
        lobby.Initialize(startGameButton);
    }

    /// <summary>Uses the one set up in the scene, or adds one with default settings.</summary>
    private T FindOrAdd<T>() where T : Component
    {
        T existing = FindFirstObjectByType<T>();
        return existing != null ? existing : gameObject.AddComponent<T>();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void ShowLobby(List<LobbyPlayer> lobbyPlayers, int localPlayerId, int countdownMs)
    {
        startGameUI.SetActive(true);
        lobby.Show(lobbyPlayers, localPlayerId, countdownMs);
    }

    public void StartGame()
    {
        startGameUI.SetActive(false);
        Debug.Log("Game started.");
    }

    public bool TryGetPlayerById(int playerId, out PlayerController player)
    {
        player = TryGetUnitById(playerId, out UnitController unit) ? unit as PlayerController : null;
        return player != null;
    }

    public bool TryGetUnitById(int unitId, out UnitController unit)
    {
        return units.TryGetValue(unitId, out unit) && unit != null;
    }

    /// <summary>Finds the living enemy of a team under a world position, the closest one if several overlap.</summary>
    public bool TryGetEnemyAt(Vector2 position, Team ownTeam, out UnitController enemy)
    {
        enemy = null;
        float closest = float.MaxValue;

        foreach (UnitController unit in units.Values)
        {
            if (unit == null || !unit.IsAlive || unit.Team == ownTeam)
            {
                continue;
            }

            float distance = Vector2.Distance(position, unit.transform.position);
            if (distance <= unit.Radius + ClickMargin && distance < closest)
            {
                enemy = unit;
                closest = distance;
            }
        }

        return enemy != null;
    }

    /// <summary>Connects the scene's tower at a position to the server's tower.</summary>
    public void SpawnTower(int towerId, Team team, float x, float y)
    {
        foreach (TowerController tower in FindObjectsByType<TowerController>(FindObjectsSortMode.None))
        {
            if (Vector2.Distance(tower.transform.position, new Vector2(x, y)) < 0.5f)
            {
                tower.Initialize(towerId, team);
                units[towerId] = tower;
                return;
            }
        }

        Debug.LogError($"The server has a tower at ({x}, {y}) but this scene does not. Bake the map, then rebuild the server and client.");
    }

    /// <summary>Creates the player if it is new, then places it at its spawn point.</summary>
    public void SpawnPlayer(int playerId, Team team, bool isLocal, float x, float y, float serverTimeMs)
    {
        if (!TryGetPlayerById(playerId, out PlayerController player))
        {
            player = Instantiate(playerPrefab);
            player.Initialize(playerId, team, isLocal);
            units[playerId] = player;
        }

        player.Spawn(x, y, serverTimeMs);
    }

    public void SpawnMinion(int minionId, int groupIndex, Team team, float x, float y, float serverTimeMs)
    {
        if (waveManager == null || !waveManager.TryGetPrefab(groupIndex, out MinionController prefab))
        {
            Debug.LogError($"No prefab for wave group {groupIndex}. Check the scene's WaveManager, then export the waves and rebuild the server and client.");
            return;
        }

        MinionController minion = Instantiate(prefab);
        minion.name = $"{prefab.name} {minionId} ({team})";
        minion.Initialize(minionId, team);
        minion.Spawn(x, y, serverTimeMs);
        units[minionId] = minion;
    }

    public void KillUnit(int unitId)
    {
        if (!TryGetUnitById(unitId, out UnitController unit))
        {
            return;
        }

        unit.Die();
        if (unit is MinionController)
        {
            units.Remove(unitId); // Unlike players and towers, it is gone for good
        }
    }

    public void RemovePlayer(int playerId)
    {
        if (TryGetPlayerById(playerId, out PlayerController player))
        {
            Destroy(player.gameObject);
        }

        units.Remove(playerId);
    }
}
