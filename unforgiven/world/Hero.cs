using Godot;

public partial class Hero : CharacterBody2D
{
	[Export] public float Speed = 400.0f;

	public override void _PhysicsProcess(double delta)
	{
		Vector2 direction = Input.GetVector("move_left", "move_right", "move_up", "move_down");
		Velocity = direction * Speed;
		MoveAndSlide();
	}
}
