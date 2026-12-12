extends SceneTree

const SHOWCASE_SLOT := "user://match-desert_supply-economy.json"
const STRUCTURES := [
	[1, 700, -109, 32, 1],
	[2, 1000, -76, 24, 0],
	[3, 900, -50, 27, 0],
	[4, 750, -58, 51, 3],
	[5, 900, -92, 74, 1],
	[6, 800, -111, 65, 1],
]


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
		if OS.get_environment("IRON_GRAPHICS_SHOWCASE") == "1":
			await _showcase(view, output)
	else:
		var tank := current_scene.get_node("Units/Unit3") as Node3D
		await _shot(view, output, "tank", tank.global_position + Vector3.UP, Vector3(9, 8, 8), 10)
		await _shot(view, output, "mixed", Vector3(-31, 0, 1), Vector3(24, 33, 24), 39)
		if OS.get_environment("IRON_GRAPHICS_ACTION") == "1":
			await _action(view, output, tank)
	quit()

func _showcase(view: Camera3D, output: String) -> void:
	assert(not FileAccess.file_exists(SHOWCASE_SLOT), "Use a fresh XDG_DATA_HOME for the capture fixture")
	var navigation := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	NavigationServer3D.map_set_use_async_iterations(navigation.get_navigation_map(), false)
	view.get_parent().set_process(false)
	paused = false
	_menu("PauseButton")
	_menu("SaveButton")
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(SHOWCASE_SLOT))
	var simulation: Dictionary = saved.state.session.simulation
	for i in range(STRUCTURES.size()):
		var entry: Array = STRUCTURES[i]
		simulation.buildings.append({"id": 18 + i, "hitPoints": entry[1], "queue": [],
			"placement": {"owner": 1, "kind": entry[0], "position": {"x": entry[2], "z": entry[3]},
				"quarterTurns": entry[4]}})
	_stage_unit(simulation, 24, 1, 600, -80, 52)
	_stage_unit(simulation, 25, 6, 350, -71, 78)
	_stage_unit(simulation, 26, 5, 450, -66, 56)
	_stage_unit(simulation, 27, 3, 250, -47, 30)
	simulation.logistics.trucks.append({"truck": 25, "assignment": null, "phase": 0})
	for node in simulation.logistics.nodes:
		if node.id == "western_cache":
			assert(node.available == 5000)
	var saved_file := FileAccess.open(SHOWCASE_SLOT, FileAccess.WRITE)
	saved_file.store_string(JSON.stringify(_integral(saved), "", true, true))
	saved_file.close()
	_menu("LoadButton")
	var menu := current_scene.get_node("MatchMenuLayer/MatchMenu")
	var load_detail := (menu.find_child("MatchDetail", true, false) as Label).text
	assert(load_detail == "Saved match loaded.", load_detail)
	_menu("ResumeButton")
	for t in range(13):
		await physics_frame

	paused = true
	await _shot(view, output, "developed", Vector3(-80, 1, 47), Vector3(43, 59, 43), 60)
	await _shot(view, output, "infrastructure", Vector3(-73, 1, 27), Vector3(31, 40, 31), 39)
	await _shot(view, output, "boundary", Vector3(-124, 0, -74), Vector3(296, 212, 296), 156)
	await _shot(view, output, "army", Vector3(-73, 1, 51), Vector3(18, 25, 19), 22)
	paused = false
	view.look_at_from_position(Vector3(-50, 36, 77), Vector3(-76, 0, 52))
	view.size = 53
	await _click(view.unproject_position(Vector3(-80, 1, 52)), MOUSE_BUTTON_LEFT)
	await _click(view.unproject_position(Vector3(-72, 1, 42)), MOUSE_BUTTON_LEFT, true)
	assert((current_scene.get_node("SelectionLayer/SelectionPanel") as Control).visible)
	paused = true
	await _shot(view, output, "tactical", Vector3(-76, 0, 52), Vector3(26, 36, 25), 53)
	paused = false
	var hud := current_scene.get_node("SelectionLayer")
	(hud.get_node("ConstructionButton") as Button).pressed.emit()
	await process_frame
	(hud.find_child("PlaceBarracks", true, false) as Button).pressed.emit()
	var placement := InputEventMouseMotion.new()
	placement.position = view.unproject_position(Vector3(-58, 0, 73))
	placement.global_position = placement.position
	root.warp_mouse(placement.position)
	Input.parse_input_event(placement)
	Input.flush_buffered_events()
	await process_frame
	paused = true
	await _shot(view, output, "construction", Vector3(-76, 0, 52), Vector3(26, 36, 25), 53)
	paused = false
	(hud.get_node("ConstructionButton") as Button).pressed.emit()
	await _click(view.unproject_position(Vector3(-76, 1, 24)), MOUSE_BUTTON_LEFT)
	var producer := hud.get_node("ProductionPanel") as Control
	var train := producer.find_child("TrainTank", true, false) as Button
	assert(producer.visible and train != null and train.visible)
	train.pressed.emit()
	for t in range(24):
		await physics_frame
	paused = true
	await _shot(view, output, "production", Vector3(-76, 0, 39), Vector3(26, 36, 25), 53)
	paused = false
	view.look_at_from_position(Vector3(-58, 24, 93), Vector3(-74, 0, 76))
	view.size = 32
	await _click(view.unproject_position(Vector3(-71, 1, 78)), MOUSE_BUTTON_LEFT)
	await _click(view.unproject_position(Vector3(-66, 1, 78)), MOUSE_BUTTON_RIGHT)
	var truck := current_scene.get_node("Units/Unit25")
	var cargo: Label3D = truck.get_node("Cargo")
	for t in range(190):
		await physics_frame
		if cargo.text == "100":
			paused = true
			await _shot(view, output, "logistics", Vector3(-74, 0, 76), Vector3(16, 24, 17), 28)
			return
	assert(false, "The showcase truck failed to load at the actual stockpile")

func _menu(name: String) -> void:
	var menu := current_scene.get_node("MatchMenuLayer/MatchMenu")
	(menu.find_child(name, true, false) as Button).pressed.emit()

func _stage_unit(simulation: Dictionary, id: int, kind: int, hp: int, x: int, z: int) -> void:
	var pos := {"x": x, "z": z}
	simulation.units.append({"id": id, "owner": 1, "kind": kind,
		"spawnPosition": pos, "position": pos, "startingHitPoints": hp, "hitPoints": hp,
		"route": null, "focusedTarget": null, "nextShot": null, "launchTick": 1 if kind == 3 else null})

func _integral(value: Variant) -> Variant:
	if value is Dictionary:
		for key in value:
			value[key] = _integral(value[key])
	elif value is Array:
		for i in range(value.size()):
			value[i] = _integral(value[i])
	elif value is float and value == floor(value):
		return int(value)
	return value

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
