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
		if OS.get_environment("IRON_GRAPHICS_ACTION") == "1":
			await _action(view, output, tank)
	quit()

func _action(view: Camera3D, output: String, tank: Node3D) -> void:
	var rifle := current_scene.get_node("Units/Unit1") as Node3D
	var navigation := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	NavigationServer3D.map_set_use_async_iterations(navigation.get_navigation_map(), false)
	view.get_parent().set_physics_process(false)
	paused = false
	view.look_at_from_position(Vector3(52, 83, 70), Vector3(4, 0, 15))
	view.size = 105
	await _click(view.unproject_position(tank.global_position + Vector3.UP), MOUSE_BUTTON_LEFT)
	await _click(view.unproject_position(rifle.global_position + Vector3.UP), MOUSE_BUTTON_LEFT, true)
	await _click(view.unproject_position(Vector3(24, 0, -3)), MOUSE_BUTTON_RIGHT)
	var initial := tank.global_position
	var infantry_start := rifle.global_position
	for tick in range(48):
		await physics_frame
	assert(tank.global_position.distance_to(initial) > 1.0 and rifle.global_position.distance_to(infantry_start) > 1.0)
	paused = true
	var group := (tank.global_position + rifle.global_position) * 0.5
	await _shot(view, output, "movement", group, Vector3(14, 16, 14), 22)
	paused = false
	var effect := current_scene.get_node("CannonBursts") as MeshInstance3D
	for tick in range(580):
		await process_frame
		if effect.visible:
			paused = true
			await _shot(view, output, "combat", effect.get_aabb().get_center(), Vector3(12, 11, 13), 20)
			return
	assert(false, "The scripted movement did not reach a visible cannon shot")

func _click(point: Vector2, button: MouseButton, add := false) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	Input.parse_input_event(motion)
	Input.flush_buffered_events()
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.global_position = point
		event.button_index = button
		event.pressed = pressed
		event.shift_pressed = add
		if pressed:
			event.button_mask = MOUSE_BUTTON_MASK_LEFT if button == MOUSE_BUTTON_LEFT else MOUSE_BUTTON_MASK_RIGHT
		Input.parse_input_event(event)
		Input.flush_buffered_events()
		await process_frame
	for tick in range(5):
		await physics_frame

func _shot(view: Camera3D, output: String, label: String, focus: Vector3, offset: Vector3, size: float) -> void:
	view.look_at_from_position(focus + offset, focus)
	view.size = size
	view.reset_physics_interpolation()
	if current_scene.has_method("RefreshGraphicsFixture"):
		current_scene.call("RefreshGraphicsFixture")
	var render_loop := RenderingServer.render_loop_enabled
	RenderingServer.render_loop_enabled = true
	for i in range(4):
		await RenderingServer.frame_post_draw
	var file := output.path_join(label + ".png")
	var image := root.get_texture().get_image()
	assert(image != null and image.save_png(file) == OK)
	print("Captured ", file, " draws=", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME),
		" primitives=", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_PRIMITIVES_IN_FRAME))
	RenderingServer.render_loop_enabled = render_loop
