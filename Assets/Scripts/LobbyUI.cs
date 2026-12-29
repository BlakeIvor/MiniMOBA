using System.Collections.Generic;
using System.Linq;
using System.Text;
using MobaShared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public struct LobbyPlayer
{
    public int Id;
    public string Name;
    public Team Team;
    public bool Ready;
}

/// <summary>
/// Fills the start window with both teams, the lobby's status and countdown, and a ready button.
/// GameController adds this to the window.
/// </summary>
public class LobbyUI : MonoBehaviour
{
    private static readonly Color TextColor = new Color(0.2f, 0.2f, 0.2f);

    private Button readyButton;
    private TMP_Text readyLabel;
    private TMP_Text status;
    private TMP_Text redTeam;
    private TMP_Text blueTeam;

    private bool localReady;
    private float countdownEndsAt = -1f; // In unscaled time; negative when not counting down

    public void Initialize(Button button)
    {
        readyButton = button;
        readyLabel = button.GetComponentInChildren<TMP_Text>();
        readyButton.onClick.AddListener(ToggleReady);
        readyButton.interactable = false;
        readyLabel.text = "Ready";

        status = CreateText("Status", new Vector2(0f, 220f), new Vector2(900f, 100f), 40f, TextAlignmentOptions.Center, TextColor);
        redTeam = CreateText("RedTeam", new Vector2(-240f, 10f), new Vector2(420f, 260f), 30f, TextAlignmentOptions.TopLeft, TeamColors.Get(Team.Red));
        blueTeam = CreateText("BlueTeam", new Vector2(240f, 10f), new Vector2(420f, 260f), 30f, TextAlignmentOptions.TopLeft, TeamColors.Get(Team.Blue));

        status.text = "Connecting...";
    }

    /// <param name="countdownMs">Time until the match starts, or negative if it is not starting.</param>
    public void Show(List<LobbyPlayer> players, int localPlayerId, int countdownMs)
    {
        countdownEndsAt = countdownMs >= 0 ? Time.unscaledTime + countdownMs / 1000f : -1f;

        localReady = players.Any(p => p.Id == localPlayerId && p.Ready);
        readyButton.interactable = true;
        readyLabel.text = localReady ? "Cancel" : "Ready";

        redTeam.text = DescribeTeam("Red", Team.Red, players, localPlayerId);
        blueTeam.text = DescribeTeam("Blue", Team.Blue, players, localPlayerId);
        status.text = DescribeStatus(players);
    }

    private void Update()
    {
        if (countdownEndsAt >= 0f)
        {
            int seconds = Mathf.Max(1, Mathf.CeilToInt(countdownEndsAt - Time.unscaledTime));
            status.text = $"Starting in {seconds}";
        }
    }

    private void ToggleReady()
    {
        if (NetworkClient.Instance != null)
        {
            NetworkClient.Instance.SetReady(!localReady);
        }
    }

    private static string DescribeStatus(List<LobbyPlayer> players)
    {
        if (players.Count % 2 != 0)
        {
            return $"{players.Count} / {MatchRules.MaxPlayers} players\nTeams must be even to start";
        }

        int ready = players.Count(p => p.Ready);
        return ready < players.Count
            ? $"{players.Count} / {MatchRules.MaxPlayers} players\n{ready} of {players.Count} ready"
            : "Waiting for a player to connect";
    }

    private static string DescribeTeam(string title, Team team, List<LobbyPlayer> players, int localPlayerId)
    {
        var text = new StringBuilder($"<b>{title}</b>\n");
        foreach (LobbyPlayer player in players.Where(p => p.Team == team))
        {
            // noparse stops names from being read as rich text tags
            text.Append("<noparse>").Append(player.Name.Replace("</noparse>", "")).Append("</noparse>");
            text.Append(player.Id == localPlayerId ? " (you)" : "");
            text.Append(player.Ready ? " - ready\n" : "\n");
        }

        return text.ToString();
    }

    private TMP_Text CreateText(string textName, Vector2 position, Vector2 size, float fontSize, TextAlignmentOptions alignment, Color color)
    {
        var text = new GameObject(textName, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        text.transform.SetParent(transform, false);
        text.rectTransform.anchoredPosition = position;
        text.rectTransform.sizeDelta = size;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }
}
