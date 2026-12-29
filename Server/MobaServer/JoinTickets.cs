using System.Security.Cryptography;

/// <summary>
/// Tracks who may join a match. Shared by the matchmaker thread, which reserves slots,
/// and the match thread, which redeems them.
/// </summary>
public sealed class JoinTickets
{
    private const int TicketLifetimeMs = 10000;

    private readonly object gate = new();
    private readonly int maxPlayers;
    private readonly Dictionary<string, (string Username, long ExpiresAtMs)> tickets = new();

    private int connected;
    private bool open = true;

    public JoinTickets(int maxPlayers)
    {
        this.maxPlayers = maxPlayers;
    }

    public bool TryReserve(string username, out string ticket)
    {
        lock (gate)
        {
            RemoveExpired();
            ticket = "";

            if (!open || connected + tickets.Count >= maxPlayers)
            {
                return false;
            }

            ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            tickets[ticket] = (username, Environment.TickCount64 + TicketLifetimeMs);
            return true;
        }
    }

    /// <summary>Each ticket works exactly once.</summary>
    public bool TryRedeem(string ticket, out string username)
    {
        lock (gate)
        {
            RemoveExpired();

            if (!tickets.Remove(ticket, out var entry))
            {
                username = "";
                return false;
            }

            connected++;
            username = entry.Username;
            return true;
        }
    }

    public void OnDisconnected()
    {
        lock (gate)
        {
            connected--;
        }
    }

    /// <summary>Stops new reservations. Fails while someone is still on their way in.</summary>
    public bool TryClose()
    {
        lock (gate)
        {
            RemoveExpired();

            if (tickets.Count > 0)
            {
                return false;
            }

            open = false;
            return true;
        }
    }

    public void Reopen()
    {
        lock (gate)
        {
            open = true;
        }
    }

    /// <summary>Closes for good if nobody is connected or on their way in.</summary>
    public bool TryCloseIfEmpty()
    {
        lock (gate)
        {
            return connected == 0 && TryClose();
        }
    }

    private void RemoveExpired()
    {
        long now = Environment.TickCount64;
        foreach (string ticket in tickets.Where(entry => entry.Value.ExpiresAtMs <= now).Select(entry => entry.Key).ToList())
        {
            tickets.Remove(ticket);
        }
    }
}
