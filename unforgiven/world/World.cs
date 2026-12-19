using System;
using System.Collections.Generic;
using Godot;

// Water everywhere, one connected landmass on top, split into random biomes with a dirt beach around them.
public partial class World : Node2D
{
	[Export] public int Seed;              // 0 = a new random map every time
	[Export] public int RegionsAcross = 32; // map width in tiles = RegionsAcross * RegionSize
	[Export] public int RegionSize = 32;

	// How often a region becomes this biome, compared to the others. 0 = never.
	[Export(PropertyHint.Range, "0,100")] public int GrassWeight = 60;
	[Export(PropertyHint.Range, "0,100")] public int SandWeight = 30;
	[Export(PropertyHint.Range, "0,100")] public int SnowWeight = 10;

	private const int TileSize = 32;
	private const int ChunkSize = 32;  // tiles per side
	private const int ChunkRadius = 4; // chunks drawn around the hero, in every direction

	// The layers under Terrain, bottom to top. The position in this list is also the image id in terrain.tres.
	// After Dirt come the biomes, in the same order as the weights in _Ready.
	private static readonly string[] Terrains = { "Dirt", "Grass", "Sand", "Snow" };

	// Where each corner combination sits in Dirt.png, Grass.png, Sand.png and Snow.png.
	// Index = top left 1 + top right 2 + bottom left 4 + bottom right 8.
	private static readonly Vector2I[] Tiles =
	{
		new(0, 3), new(3, 3), new(0, 2), new(1, 2), new(0, 0), new(3, 2), new(2, 3), new(3, 1),
		new(1, 3), new(0, 1), new(1, 0), new(2, 2), new(3, 0), new(2, 0), new(1, 1), new(2, 1),
	};

	public WorldMap Map { get; private set; }

	private readonly HashSet<Vector2I> _chunks = new();
	private TileMapLayer[] _layers;
	private Node2D _overview;
	private Node2D _hero;

	public override void _Ready()
	{
		if (Seed == 0) Seed = (int)(GD.Randi() >> 1);
		GD.Print($"Seed: {Seed}");
		int landRegions = (RegionsAcross - 2) * (RegionsAcross - 2) * 2 / 5;
		Map = new WorldMap(Seed, new[] { GrassWeight, SandWeight, SnowWeight }, RegionsAcross, RegionsAcross, RegionSize, landRegions);

		_hero = GetNode<Node2D>("Hero");
		_layers = Array.ConvertAll(Terrains, name => GetNode<TileMapLayer>($"Terrain/{name}"));
		foreach (var layer in _layers) layer.Position = Vector2.One * -TileSize / 2f; // dual grid: half a tile off

		// Every map gets its own shading: the seed decides which part of the noise we look at.
		var rng = new Random(Seed);
		foreach (var layer in _layers)
			(layer.Material as ShaderMaterial)?.SetShaderParameter("offset", new Vector2(rng.NextSingle(), rng.NextSingle()));

		// One repeating image, three times as wide as the map so its end is never visible.
		var water = GetNode<Sprite2D>("Terrain/Water");
		float mapSize = RegionsAcross * RegionSize * TileSize;
		water.Position = Vector2.One * -mapSize;
		water.RegionRect = new Rect2(Vector2.Zero, Vector2.One * mapSize * 3);

		_overview = GetNode<Node2D>("Terrain/Overview");
		PaintOverview();

		_hero.Position = new Vector2(Map.Spawn.X + 0.5f, Map.Spawn.Y + 0.5f) * TileSize;
		UpdateChunks(int.MaxValue);
	}

	public override void _Process(double delta)
	{
		UpdateChunks(1); // one new chunk per frame, so walking never stutters

		// Zoomed out past the drawn chunks: show the small picture of the whole map instead of the tiles.
		float visible = GetViewportRect().Size.X / 2 / GetCanvasTransform().Scale.X;
		bool far = visible > ChunkRadius * ChunkSize * TileSize;
		_overview.Visible = far;
		foreach (var layer in _layers) layer.Visible = !far;
	}

	// For testing: Space or Enter makes a new map.
	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("ui_accept")) GetTree().ReloadCurrentScene();
	}

	// -1 = water, otherwise a position in Terrains.
	public int TerrainAt(int x, int y) =>
		x >= 0 && y >= 0 && x < Map.Terrain.GetLength(0) && y < Map.Terrain.GetLength(1) ? Map.Terrain[x, y] : -1;

	private void UpdateChunks(int maxNew)
	{
		var here = (Vector2I)(_hero.Position / (ChunkSize * TileSize)).Floor();

		_chunks.RemoveWhere(chunk =>
		{
			var away = (chunk - here).Abs();
			if (Math.Max(away.X, away.Y) <= ChunkRadius + 1) return false;
			foreach (var cell in CellsOf(chunk))
				foreach (var layer in _layers) layer.EraseCell(cell);
			return true;
		});

		for (int dx = -ChunkRadius; dx <= ChunkRadius; dx++)
			for (int dy = -ChunkRadius; dy <= ChunkRadius; dy++)
			{
				var chunk = here + new Vector2I(dx, dy);
				if (maxNew <= 0 || !_chunks.Add(chunk)) continue;
				maxNew--;
				foreach (var cell in CellsOf(chunk)) DrawTile(cell);
			}
	}

	private static IEnumerable<Vector2I> CellsOf(Vector2I chunk)
	{
		for (int x = 0; x < ChunkSize; x++)
			for (int y = 0; y < ChunkSize; y++)
				yield return chunk * ChunkSize + new Vector2I(x, y);
	}

	// Dual grid: a drawn tile sits where four map tiles meet, and looks at those four.
	// Only the terrains that meet here are drawn. On land the lowest one is always a full tile, so there are no gaps.
	private void DrawTile(Vector2I cell)
	{
		int a = TerrainAt(cell.X - 1, cell.Y - 1), b = TerrainAt(cell.X, cell.Y - 1);
		int c = TerrainAt(cell.X - 1, cell.Y), d = TerrainAt(cell.X, cell.Y);
		for (int i = 0; i < _layers.Length; i++)
		{
			if (a != i && b != i && c != i && d != i) continue;
			int mask = (a >= i ? 1 : 0) | (b >= i ? 2 : 0) | (c >= i ? 4 : 0) | (d >= i ? 8 : 0);
			_layers[i].SetCell(cell, i, Tiles[mask]);
		}
	}

	// The whole map with one pixel per tile: one picture per terrain, shaded by the same material as its tiles.
	private void PaintOverview()
	{
		int size = RegionsAcross * RegionSize;
		for (int i = 0; i < _layers.Length; i++)
		{
			var colour = AverageColour(i);
			var pixels = new byte[size * size * 4];
			for (int y = 0; y < size; y++)
				for (int x = 0; x < size; x++)
				{
					if (Map.Terrain[x, y] != i) continue; // stays see-through
					int p = (y * size + x) * 4;
					pixels[p] = (byte)colour.R8;
					pixels[p + 1] = (byte)colour.G8;
					pixels[p + 2] = (byte)colour.B8;
					pixels[p + 3] = 255;
				}
			_overview.AddChild(new Sprite2D
			{
				Texture = ImageTexture.CreateFromImage(Image.CreateFromData(size, size, false, Image.Format.Rgba8, pixels)),
				Material = _layers[i].Material,
				Centered = false,
				Scale = Vector2.One * TileSize,
			});
		}
	}

	// Read from the full tile, so the overview follows when the art changes.
	private Color AverageColour(int terrain)
	{
		var image = ((TileSetAtlasSource)_layers[terrain].TileSet.GetSource(terrain)).Texture.GetImage();
		float r = 0, g = 0, b = 0, count = TileSize * TileSize;
		for (int x = 0; x < TileSize; x++)
			for (int y = 0; y < TileSize; y++)
			{
				var pixel = image.GetPixelv(Tiles[15] * TileSize + new Vector2I(x, y));
				r += pixel.R; g += pixel.G; b += pixel.B;
			}
		return new Color(r / count, g / count, b / count);
	}
}
