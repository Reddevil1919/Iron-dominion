extends SceneTree

const SAVE := "user://match-save.json"
const EXIT := Vector3(-49, 0, 49)
const BLOCKED := Color("#ffb754")
const DISPATCH := Color("#97f7cf")

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	assert(change_scene_to_file("res://Scenes/Battlefield.tscn") == OK)
	await scene_changed
	root.size = Vector2i(1280, 720)
	var region := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	NavigationServer3D.map_set_use_async_iterations(region.get_navigation_map(), false)
	await _ticks(8)

	# Load the previous format with a paid tank and a unit on the apron.
	await _pause()
	await _menu("SaveButton")
	var document: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(SAVE))
	document.schemaVersion = 6
	var state: Dictionary = document.state.session.simulation
	for building in state.buildings:
		building.erase("lastTankSpawnTick")
		if building.id == 14:
			building.queue = [{"kind": 1, "remainingTicks": 2}]
	state.units[2].position = {"x": EXIT.x, "z": EXIT.z}
	var file := FileAccess.open(SAVE, FileAccess.WRITE)
	file.store_string(JSON.stringify(_integers(document), "", true, true))
	file.close()
	await _load()
	var camera := root.get_camera_3d()
	current_scene.get_node("CameraRig").set_process(false)
	var focus := EXIT + Vector3.FORWARD * 3
	camera.look_at_from_position(focus + Vector3(14, 21, 22), focus)
	camera.size = 38
	camera.reset_physics_interpolation()
	assert(_shutter().scale.y == 1, "Loading a pre-dispatch save leaves the door closed")

	await _menu("ResumeButton")
	await _ticks(10)
	assert(_shutter().scale.y == 1 and _beacon() == BLOCKED)
	assert(not current_scene.has_node("Units/Unit16"))
	await _pause()
	await _menu("SaveButton")
	await _load()
	assert(_shutter().scale.y == 1 and _beacon() == BLOCKED, "Blocked status restores")
	await _menu("ResumeButton")
	await _click(camera.unproject_position(EXIT + Vector3.UP), MOUSE_BUTTON_LEFT)
	await _click(camera.unproject_position(Vector3(-25, 0, 48)), MOUSE_BUTTON_RIGHT)
	for tick in range(80):
		if current_scene.has_node("Units/Unit16"):
			break
		assert(_shutter().scale.y == 1, "A waiting tank cannot open the shutter early")
		await physics_frame
	var tank := current_scene.get_node("Units/Unit16") as Node3D
	assert(tank.position.distance_to(EXIT) < 0.01)
	assert(_shutter().scale.y < 1 and _beacon() == DISPATCH, "The real tank spawn starts the shutter")
	assert(current_scene.get_node("OrangeTankFactory/FactoryShutter").scale.y == 1)

	await _ticks(3)
	await _pause()
	var partial_opening := _shutter().scale.y
	assert(partial_opening > 0.05 and partial_opening < 1)
	await _menu("SaveButton")
	await _ticks(12)
	assert(is_equal_approx(_shutter().scale.y, partial_opening), "Pause freezes the shutter")
	await _menu("ResumeButton")
	await _ticks(35)
	assert(_shutter().scale.y == 1, "The shutter closes after dispatch")
	await _pause()
	await _load()
	assert(is_equal_approx(_shutter().scale.y, partial_opening) and _beacon() == DISPATCH)
	await _menu("ResumeButton")
	await _ticks(35)
	assert(_shutter().scale.y == 1 and current_scene.get_node("Units").get_child_count() == 7,
		"Resuming closes the shutter without repeating the spawn")
	print("Factory dispatch smoke checks passed.")
	quit()

func _shutter() -> MeshInstance3D:
	return current_scene.get_node("BlueTankFactory/FactoryShutter")

func _beacon() -> Color:
	var lamp := current_scene.get_node("BlueTankFactory/ProductionBeacon") as MeshInstance3D
	return (lamp.material_override as StandardMaterial3D).albedo_color

func _pause() -> void:
	var event := InputEventKey.new()
	event.keycode = KEY_ESCAPE
	event.pressed = true
	Input.parse_input_event(event)
	Input.flush_buffered_events()
	await process_frame
	assert(paused)

func _menu(button: String) -> void:
	current_scene.get_node("MatchMenuLayer/MatchMenu").find_child(button, true, false).pressed.emit()
	await process_frame

func _load() -> void:
	await _menu("LoadButton")
	var detail := current_scene.get_node("MatchMenuLayer/MatchMenu").find_child("MatchDetail", true, false) as Label
	assert(paused and detail.text == "Saved match loaded.")

func _ticks(count: int) -> void:
	for tick in range(count):
		await physics_frame

func _click(point: Vector2, button: MouseButton) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = point
	Input.parse_input_event(motion)
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = button
		event.pressed = pressed
		event.position = point
		event.global_position = point
		Input.parse_input_event(event)
		Input.flush_buffered_events()
		await process_frame

func _integers(value: Variant) -> Variant:
	if value is Dictionary:
		for key in value:
			value[key] = _integers(value[key])
	elif value is Array:
		for i in range(value.size()):
			value[i] = _integers(value[i])
	elif value is float and value == floor(value):
		return int(value)
	return value
