using System.Collections.Generic;

/// <summary>
/// Buffers server positions and returns the blended position at a given server time.
/// </summary>
public class PositionInterpolator
{
    // The server only sends positions while a player moves, so a gap longer than this means it stood still.
    private const float IdleGapMs = 150f;
    private const float TickMs = 50f;

    private struct Snapshot
    {
        public float X;
        public float Y;
        public float TimeMs;
    }

    private readonly List<Snapshot> snapshots = new List<Snapshot>();

    public bool HasPosition => snapshots.Count > 0;

    public void Clear() => snapshots.Clear();

    public void Add(float x, float y, float timeMs)
    {
        if (snapshots.Count > 0)
        {
            Snapshot last = snapshots[snapshots.Count - 1];

            if (timeMs <= last.TimeMs)
            {
                snapshots.RemoveAt(snapshots.Count - 1);
                timeMs = last.TimeMs;
            }
            else if (timeMs - last.TimeMs > IdleGapMs)
            {
                // Hold the old position until just before the move, instead of drifting across the whole gap.
                last.TimeMs = timeMs - TickMs;
                snapshots.Add(last);
            }
        }

        snapshots.Add(new Snapshot { X = x, Y = y, TimeMs = timeMs });
    }

    public void Sample(float timeMs, out float x, out float y)
    {
        // Keep only the newest snapshot at or before timeMs, plus everything after it.
        while (snapshots.Count > 1 && snapshots[1].TimeMs <= timeMs)
        {
            snapshots.RemoveAt(0);
        }

        Snapshot from = snapshots[0];
        x = from.X;
        y = from.Y;

        if (snapshots.Count > 1 && timeMs > from.TimeMs)
        {
            Snapshot to = snapshots[1];
            float t = (timeMs - from.TimeMs) / (to.TimeMs - from.TimeMs);
            x += (to.X - from.X) * t;
            y += (to.Y - from.Y) * t;
        }
    }
}
