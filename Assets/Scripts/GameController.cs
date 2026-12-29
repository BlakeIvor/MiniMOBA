using System.Collections.Generic;
using MobaShared;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Owns the lobby window and the players in the scene. The server decides everything shown here.
/// </summary>
public class GameController : MonoBehaviour
{
    public static GameController Instance { get; private set; } // Singleton instance

    [Header("Lobby UI References")]
    [SerializeField] private GameObject startGameUI;
    [SerializeField] private Button startGameButton;

    [SerializeField] private PlayerController playerPrefab; // Reference to the default player prefab

    private readonly Dictionary<int, PlayerController> players = new Dictionary<int, PlayerController>();
    private LobbyUI lobby;

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject); // Ensure only one instance exists
            return;
        }

        Instance = this;
        lobby = startGameUI.AddComponent<LobbyUI>();
        lobby.Initialize(startGameButton);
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
        return players.TryGetValue(playerId, out player) && player != null;
    }

    /// <summary>Creates the player if it is new, then places it at its spawn point.</summary>
    public void SpawnPlayer(int playerId, Team team, bool isLocal, float x, float y, float serverTimeMs)
    {
        if (!TryGetPlayerById(playerId, out PlayerController player))
        {
            player = Instantiate(playerPrefab);
            player.Initialize(playerId, team, isLocal);
            players[playerId] = player;
        }

        player.Spawn(x, y, serverTimeMs);
    }

    public void RemovePlayer(int playerId)
    {
        if (TryGetPlayerById(playerId, out PlayerController player))
        {
            Destroy(player.gameObject);
        }

        players.Remove(playerId);
    }
}
