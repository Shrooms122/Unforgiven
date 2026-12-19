using System;
using System.Collections.Generic;
using System.Linq;

public class WorldMap
{
	public const int Water = -1;
	private const int Beach = 2; // tiles of bare dirt between a biome and water
	private static readonly (int X, int Y)[] Dirs = { (0, -1), (0, 1), (-1, 0), (1, 0) };

	public readonly int[,] Region;   // region id of every tile, or Water
	public readonly int[] Biome;     // position in biomeWeights, per region id (-1 = not land)
	public readonly int[,] Terrain;  // what every tile looks like: -1 = water, 0 = dirt, 1 and up = biome + 1
	public readonly (int X, int Y) Spawn; // the tile where the hero starts, in the middle of the land

	public WorldMap(int seed, int[] biomeWeights, int cols = 12, int rows = 12, int regionSize = 20, int landRegions = 40)
	{
		if (landRegions < 2 || landRegions > (cols - 2) * (rows - 2))
			throw new ArgumentException("landRegions must fit inside the map");
		var rng = new Random(seed);
		int width = cols * regionSize, height = rows * regionSize;

		// 1. One random point per grid cell: the region centres.
		var points = new (double X, double Y)[cols * rows];
		for (int i = 0; i < points.Length; i++)
			points[i] = ((i % cols + 0.1 + rng.NextDouble() * 0.8) * regionSize, (i / cols + 0.1 + rng.NextDouble() * 0.8) * regionSize);

		// 2. Every tile joins its nearest point. The wobble bends the straight Voronoi borders.
		Region = new int[width, height];
		double[] phase = { rng.NextDouble() * 6.28, rng.NextDouble() * 6.28, rng.NextDouble() * 6.28, rng.NextDouble() * 6.28 };
		for (int x = 0; x < width; x++)
			for (int y = 0; y < height; y++)
				Region[x, y] = Nearest(
					x + 2.5 * Math.Sin(y * 0.23 + phase[0]) + 1.2 * Math.Sin(y * 0.61 + x * 0.2 + phase[1]),
					y + 2.5 * Math.Sin(x * 0.23 + phase[2]) + 1.2 * Math.Sin(x * 0.61 + y * 0.2 + phase[3]));

		int Nearest(double x, double y)
		{
			int best = 0, cx = (int)(x / regionSize), cy = (int)(y / regionSize);
			double bestDist = double.MaxValue;
			for (int gx = Math.Max(0, cx - 2); gx <= Math.Min(cols - 1, cx + 2); gx++)
				for (int gy = Math.Max(0, cy - 2); gy <= Math.Min(rows - 1, cy + 2); gy++)
				{
					var p = points[gy * cols + gx];
					double dist = (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y);
					if (dist < bestDist) (best, bestDist) = (gy * cols + gx, dist);
				}
			return best;
		}

		// 3. Regions are neighbours if they share at least 4 tile edges.
		var border = new Dictionary<(int, int), int>();
		for (int x = 0; x < width - 1; x++)
			for (int y = 0; y < height - 1; y++)
				foreach (int other in new[] { Region[x + 1, y], Region[x, y + 1] })
					if (other != Region[x, y])
					{
						var key = (Math.Min(other, Region[x, y]), Math.Max(other, Region[x, y]));
						border[key] = border.GetValueOrDefault(key) + 1;
					}
		var neighbours = Enumerable.Range(0, points.Length).Select(_ => new List<int>()).ToArray();
		foreach (var ((a, b), length) in border)
			if (length >= 4) { neighbours[a].Add(b); neighbours[b].Add(a); }

		// 4. Grow land outwards from the middle, one neighbour at a time, so it is always connected.
		bool IsEdge(int r) => r % cols == 0 || r % cols == cols - 1 || r / cols == 0 || r / cols == rows - 1;
		int centre = rows / 2 * cols + cols / 2;
		var land = new HashSet<int> { centre };
		var frontier = new List<int>(neighbours[centre]);
		while (land.Count < landRegions && frontier.Count > 0)
		{
			int i = rng.Next(frontier.Count), next = frontier[i];
			frontier.RemoveAt(i);
			if (!IsEdge(next) && land.Add(next)) frontier.AddRange(neighbours[next]);
		}

		// 5. Every land region draws its own biome. A weight of 60 comes up twice as often as 30.
		int totalWeight = biomeWeights.Sum();
		Biome = Enumerable.Repeat(-1, points.Length).ToArray();
		for (int r = 0; r < points.Length; r++)
		{
			if (!land.Contains(r)) continue;
			int roll = rng.Next(totalWeight), biome = 0;
			while (biome < biomeWeights.Length - 1 && roll >= biomeWeights[biome]) roll -= biomeWeights[biome++];
			Biome[r] = biome;
		}

		// 6. Safety net: any tile you can't walk to from the middle becomes water.
		var reached = new bool[width, height];
		var open = new Stack<(int X, int Y)>();
		for (int x = 0; x < width && open.Count == 0; x++)
			for (int y = 0; y < height && open.Count == 0; y++)
				if (Region[x, y] == centre) open.Push((x, y));
		while (open.TryPop(out var t))
		{
			if (t.X < 0 || t.Y < 0 || t.X >= width || t.Y >= height || reached[t.X, t.Y] || !land.Contains(Region[t.X, t.Y])) continue;
			reached[t.X, t.Y] = true;
			foreach (var d in Dirs) open.Push((t.X + d.X, t.Y + d.Y));
		}
		for (int x = 0; x < width; x++)
			for (int y = 0; y < height; y++)
				if (!reached[x, y]) Region[x, y] = Water;

		// 7. Land close to water is a dirt beach, the rest shows its biome.
		bool IsLand(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && Region[x, y] != Water;
		bool NearWater(int x, int y)
		{
			for (int dx = -Beach; dx <= Beach; dx++)
				for (int dy = -Beach; dy <= Beach; dy++)
					if (!IsLand(x + dx, y + dy)) return true;
			return false;
		}
		Terrain = new int[width, height];
		for (int x = 0; x < width; x++)
			for (int y = 0; y < height; y++)
				Terrain[x, y] = !IsLand(x, y) ? -1 : NearWater(x, y) ? 0 : Biome[Region[x, y]] + 1;

		// 8. The hero starts on the tile of the middle region that is closest to its centre point.
		double closest = double.MaxValue;
		for (int x = 0; x < width; x++)
			for (int y = 0; y < height; y++)
			{
				double dx = x - points[centre].X, dy = y - points[centre].Y, distance = dx * dx + dy * dy;
				if (Region[x, y] == centre && distance < closest) (Spawn, closest) = ((x, y), distance);
			}
	}
}
