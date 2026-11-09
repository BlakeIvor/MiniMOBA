using MobaShared;
using System;
using System.Collections.Generic;
using System.Numerics;

/// <summary>
/// Data structure for an individual player's id, state, current position, and goal position
/// </summary>
public class PlayerData
{
	private const float DiagonalMoveCost = 1.4142135f;

	private NetVector2 currentPosition;
	private NetVector2 goalPosition;

	private readonly List<NetVector2> path = new List<NetVector2>();
	private readonly float movementSpeed = 5;
	private bool lastPathFound;

	public NetVector2 GoalPosition { get => goalPosition; set => goalPosition = value; }
	public NetVector2 CurrentPosition { get => currentPosition; set => currentPosition = value; }
	public int PathCheckpointCount => path.Count;
	public bool LastPathFound => lastPathFound;

	public PlayerData(NetVector2 current, NetVector2 goal)
	{
		currentPosition = current;
		goalPosition = goal;
	}

	public bool MoveAlongPath(float deltaTimeSeconds)
	{
		if (deltaTimeSeconds <= 0 || path.Count == 0)
		{
			return false;
		}

		Vector2 current = ToVector2(currentPosition);
		float remainingDistance = movementSpeed * deltaTimeSeconds;
		bool moved = false;

		while (remainingDistance > 0 && path.Count > 0)
		{
			Vector2 nextCheckpoint = ToVector2(path[0]);
			Vector2 delta = nextCheckpoint - current;
			float distanceToCheckpoint = delta.Length();

			if (distanceToCheckpoint <= 0.0001f)
			{
				current = nextCheckpoint;
				path.RemoveAt(0);
				moved = true;
				continue;
			}

			if (distanceToCheckpoint <= remainingDistance)
			{
				current = nextCheckpoint;
				remainingDistance -= distanceToCheckpoint;
				path.RemoveAt(0);
				moved = true;
				continue;
			}

			current += Vector2.Normalize(delta) * remainingDistance;
			remainingDistance = 0;
			moved = true;
		}

		currentPosition = ToNetVector2(current);
		return moved;
	}

	public void CalculateNewPath(NetVector2 currentPosition, NetVector2 goalPosition, WorldGrid grid)
	{
		this.currentPosition = currentPosition;
		this.goalPosition = goalPosition;

		Vector2 closestGridStartingPosition = grid.GetClosestGridCell(currentPosition);
		Vector2 closestGridEndPosition = grid.GetClosestGridCell(goalPosition);

		path.Clear();
		lastPathFound = false;

		if (closestGridStartingPosition == closestGridEndPosition)
		{
			lastPathFound = true;
			return;
		}

		var openSet = new PriorityQueue<Vector2, float>();
		var cameFrom = new Dictionary<Vector2, Vector2>();
		var gScore = new Dictionary<Vector2, float>();
		var closedSet = new HashSet<Vector2>();

		gScore[closestGridStartingPosition] = 0;
		openSet.Enqueue(closestGridStartingPosition, Heuristic(closestGridStartingPosition, closestGridEndPosition));

		while (openSet.Count > 0)
		{
			Vector2 current = openSet.Dequeue();

			if (closedSet.Contains(current))
			{
				continue;
			}

			if (current == closestGridEndPosition)
			{
				RebuildPath(cameFrom, closestGridStartingPosition, closestGridEndPosition, grid);
				lastPathFound = true;
				return;
			}

			closedSet.Add(current);

			foreach (Vector2 neighbor in GetNeighbors(current, grid))
			{
				float tentativeGScore = gScore[current] + GetStepCost(current, neighbor);
				if (gScore.TryGetValue(neighbor, out float existingGScore) && tentativeGScore >= existingGScore)
				{
					continue;
				}

				cameFrom[neighbor] = current;
				gScore[neighbor] = tentativeGScore;
				float fScore = tentativeGScore + Heuristic(neighbor, closestGridEndPosition);
				openSet.Enqueue(neighbor, fScore);
			}
		}
	}

	private void RebuildPath(Dictionary<Vector2, Vector2> cameFrom, Vector2 start, Vector2 goal, WorldGrid grid)
	{
		var reversedPath = new List<Vector2> { goal };
		Vector2 current = goal;

		while (cameFrom.TryGetValue(current, out Vector2 previous))
		{
			current = previous;
			reversedPath.Add(current);
			if (current == start)
			{
				break;
			}
		}

		reversedPath.Reverse();

		for (int i = 1; i < reversedPath.Count; i++)
		{
			Vector2 worldPosition = grid.GridToWorldPosition((int)reversedPath[i].X, (int)reversedPath[i].Y);
			path.Add(ToNetVector2(worldPosition));
		}
	}

	private static IEnumerable<Vector2> GetNeighbors(Vector2 position, WorldGrid grid)
	{
		int x = (int)position.X;
		int y = (int)position.Y;

		for (int dx = -1; dx <= 1; dx++)
		{
			for (int dy = -1; dy <= 1; dy++)
			{
				if (dx == 0 && dy == 0)
				{
					continue;
				}

				int nextX = x + dx;
				int nextY = y + dy;

				if (grid.IsWalkable(nextX, nextY))
				{
					yield return new Vector2(nextX, nextY);
				}
			}
		}
	}

	private static float GetStepCost(Vector2 from, Vector2 to)
	{
		return (from.X != to.X && from.Y != to.Y) ? DiagonalMoveCost : 1f;
	}

	private static float Heuristic(Vector2 a, Vector2 b)
	{
		float dx = Math.Abs(a.X - b.X);
		float dy = Math.Abs(a.Y - b.Y);
		float min = Math.Min(dx, dy);
		float max = Math.Max(dx, dy);
		return (DiagonalMoveCost * min) + (max - min);
	}

	private static Vector2 ToVector2(NetVector2 value)
	{
		return new Vector2(value.X, value.Y);
	}

	private static NetVector2 ToNetVector2(Vector2 value)
	{
		return new NetVector2(value.X, value.Y);
	}
}
