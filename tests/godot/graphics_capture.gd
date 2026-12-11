extends SceneTree

func _initialize() -> void:
	_capture.call_deferred()

func _capture() -> void:
	assert(change_scene_to_file("res://Scenes/Battlefield.tscn") == OK)
	await scene_changed
	for i in range(12):
		await physics_frame
	paused = true
	var output := OS.get_environment("IRON_GRAPHICS_CAPTURE")
	assert(DirAccess.make_dir_recursive_absolute(output) == OK)
	var view := root.get_camera_3d()
	if "--profile" in OS.get_cmdline_user_args():
		await _shot(view, output, "base", Vector3(-81, 0, 51), Vector3(23, 32, 23), 42)
		await _shot(view, output, "headquarters", Vector3(-92, 2, 48), Vector3(-18, 15, 14), 17)
		await _shot(view, output, "infantry", Vector3(-72, 0.7, 42), Vector3(10, 11, 10), 12)
		await _shot(view, output, "wide", Vector3(-52, 0, 34), Vector3(100, 135, 100), 145)
	else:
		var tank := current_scene.get_node("Units/Unit3") as Node3D
		await _shot(view, output, "tank", tank.global_position + Vector3.UP, Vector3(9, 8, 8), 10)
		await _shot(view, output, "mixed", Vector3(-31, 0, 1), Vector3(24, 33, 24), 39)
	quit()

func _shot(view: Camera3D, output: String, label: String, focus: Vector3, offset: Vector3, size: float) -> void:
	view.look_at_from_position(focus + offset, focus)
	view.size = size
	view.reset_physics_interpolation()
	for i in range(4):
		await process_frame
		RenderingServer.force_draw()
	await RenderingServer.frame_post_draw
	var file := output.path_join(label + ".png")
	var image := root.get_texture().get_image()
	assert(image != null and image.save_png(file) == OK)
	print("Captured ", file, " draws=", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME),
		" primitives=", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_PRIMITIVES_IN_FRAME))
