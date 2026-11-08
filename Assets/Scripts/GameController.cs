using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class GameController : MonoBehaviour
{
    public static GameController Instance { get; private set; } // Singleton instance
    public static bool gameActive = false;
    public static List<PlayerController> playerList = new List<PlayerController>();

    [Header("Start Game UI References")]
    [SerializeField] private GameObject startGameUI;
    [SerializeField] private Button startGameButton;

    [SerializeField] private PlayerController playerPrefab; // Reference to the default player prefab

    [Header("Game Settings")]
    public int maxPlayers = 4;
    public int minPlayers = 1; // Minimum number of players required to start the game (Set to 1 for testing purposes)

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject); // Ensure only one instance exists
            return;
        }

        gameActive = false;
        CleanupDestroyedPlayers();

        startGameButton.onClick.AddListener(TryStartGame);
        startGameButton.interactable = false;
        startGameButton.colors = new ColorBlock
        {
            normalColor = Color.gray,
            highlightedColor = Color.gray,
            pressedColor = Color.gray,
            selectedColor = Color.gray,
            disabledColor = Color.gray,
            colorMultiplier = 1f,
            fadeDuration = 0.1f
        };
    }

    public void RegisterPlayer(PlayerController player)
    {
        CleanupDestroyedPlayers();

        if (player == null)
        {
            return;
        }

        if (!playerList.Contains(player))
        {
            playerList.Add(player);

            UpdateGameReadyStatus();

            Debug.Log($"Player registered: {player.playerID}.  Total players: {playerList.Count}");
        }
    }

    public void RemovePlayer(PlayerController player)
    {
        if (player == null)
        {
            return;
        }

        if (playerList.Remove(player))
        {
            UpdateGameReadyStatus();
        }
    }

    public bool TryGetPlayerById(int playerId, out PlayerController player)
    {
        CleanupDestroyedPlayers();

        for (int i = 0; i < playerList.Count; i++)
        {
            if (playerList[i].playerID == playerId)
            {
                player = playerList[i];
                return true;
            }
        }

        player = null;
        return false;
    }

    private void CleanupDestroyedPlayers()
    {
        playerList.RemoveAll(p => p == null);
    }

    private void UpdateGameReadyStatus()
    {
        CleanupDestroyedPlayers();

        if (playerList.Count >= minPlayers&& playerList.Count <= maxPlayers)
        {
            startGameButton.interactable = true;
            startGameButton.colors = new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = Color.white,
                pressedColor = Color.white,
                selectedColor = Color.white,
                disabledColor = Color.gray,
                colorMultiplier = 1f,
                fadeDuration = 0.1f
            };
        }
        else
        {
            startGameButton.interactable = false;
            startGameButton.colors = new ColorBlock
            {
                normalColor = Color.gray,
                highlightedColor = Color.gray,
                pressedColor = Color.gray,
                selectedColor = Color.gray,
                disabledColor = Color.gray,
                colorMultiplier = 1f,
                fadeDuration = 0.1f
            };
        }
    }

    private void TryStartGame()
    {
        CleanupDestroyedPlayers();

        if (playerList.Count >= minPlayers && playerList.Count <= maxPlayers)
        {
            NetworkClient.Instance.UpdateGameState(0); // 0 represents the "Game Started" state
        }
        else
        {
            Debug.LogWarning("Cannot start the game. Player count must be between 2 and " + maxPlayers + ".");
        }
    }

    public void StartGame()
    {
        gameActive = true;
        startGameUI.SetActive(false);
        Debug.Log("Game Started with " + playerList.Count + " players.");
    }

    public void SpawnPlayer(int newPlayerId)
    {
        if (TryGetPlayerById(newPlayerId, out _))
        {
            return;
        }

        PlayerController newPlayer = Instantiate(playerPrefab);
        newPlayer.SetPlayerId(newPlayerId);
        RegisterPlayer(newPlayer);
    }

}
