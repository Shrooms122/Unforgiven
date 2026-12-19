using Godot;
using System;

public partial class PlayerCamera : Camera2D
{
	[Export] public float step = 0.1f;
	[Export] public float zoomMin = 0.05f; // smaller number = camera farther away
	[Export] public float zoomMax = 5.0f;

	[Export] public float currentZoom = 0.6f;

	public override void _Ready()
	{
		Zoom = new Vector2(currentZoom, currentZoom);
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("zoom_in"))
			SetZoom(currentZoom + step);
		if (@event.IsActionPressed("zoom_out"))
			SetZoom(currentZoom - step);
	}

	void SetZoom(float value)
	{
		currentZoom = Mathf.Clamp(value, zoomMin, zoomMax);
		var tween = CreateTween();
		tween.TweenProperty(this, "zoom", new Vector2(currentZoom, currentZoom), 0.2);
	}
}
