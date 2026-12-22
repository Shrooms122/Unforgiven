using Godot;

public partial class MainMenu : Control
{
	[Export] public string WorldScenePath { get; set; } = "res://world/world.tscn";

	public override void _Ready()
	{
		GetNode<TextureButton>("TextureRect/VBoxContainer/StartGame").Pressed += OnStartGamePressed;
		GetNode<TextureButton>("TextureRect/VBoxContainer/Quit").Pressed += OnQuitPressed;
	}

	private void OnStartGamePressed()
	{
		// Închide automat main_menu și încarcă jocul
		GetTree().ChangeSceneToFile(WorldScenePath);
	}

	private void OnQuitPressed()
	{
		GetTree().Quit();
	}
}
