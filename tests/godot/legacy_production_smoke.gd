extends SceneTree

const SAVE := "user://match-save.json"

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	assert(not FileAccess.file_exists(SAVE))
	assert(change_scene_to_file("res://Scenes/Battlefield.tscn") == OK)
	await scene_changed
	root.size = Vector2i(1280, 720)
	var region := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	NavigationServer3D.map_set_use_async_iterations(region.get_navigation_map(), false)
	await _ticks(8)

	var fixture_path := str(get_script().resource_path).get_base_dir().path_join("fixtures/sprint1-depot-format7.json")
	var sprint_one_checkpoint := FileAccess.get_file_as_string(fixture_path)
	assert(not sprint_one_checkpoint.is_empty(), "The Sprint 1 checkpoint fixture exists")
	_write(sprint_one_checkpoint)
	await _escape()
	await _menu("LoadButton")
	assert(_detail() == "Saved match loaded." and current_scene.has_node("BlueTankFactory"),
		"The unchanged pre-migration format 7 depot save loads with the registry")
	await _menu("ResumeButton")
	await _ticks(2)

	await _escape()
	await _menu("SaveButton")
	var modern := FileAccess.get_file_as_string(SAVE)
	var legacy: Dictionary = JSON.parse_string(modern)
	assert(legacy.schemaVersion == 7)
	legacy.schemaVersion = 4
	legacy.configurationHash = "C8C81DEB284515965FF90DF9E254E1E560659D8AA9421CD47D5BE81C9BF827C0"
	var simulation: Dictionary = legacy.state.session.simulation
	assert(simulation.buildings.size() == 6)
	# Recreate the former format 4 depot roster and a paid, in-progress HQ tank.
	simulation.buildings.resize(4)
	simulation.buildings[0].queue = [{"kind": 1, "remainingTicks": 35}]
	simulation.players[0].credits = 40
	_write(JSON.stringify(_integers(legacy), "", true, true))

	await _menu("LoadButton")
	assert(_detail() == "Saved match loaded." and not current_scene.has_node("BlueTankFactory"))
	assert(not current_scene.has_node("OrangeTankFactory"))
	await _menu("ResumeButton")
	var hq := current_scene.get_node("BlueHQ") as Node3D
	assert(hq.get_node("ProductionApron").visible and hq.get_node("ProductionApron").global_position.is_equal_approx(
		hq.get_node("ProductionExit").global_position), "The legacy HQ retains its tank exit marking")
	await _click(root.get_camera_3d().unproject_position(hq.global_position + Vector3.UP * 3))
	var panel := current_scene.get_node("SelectionLayer/ProductionPanel") as Control
	var tank := panel.find_child("TrainTank", true, false) as Button
	var queue := panel.find_child("TrainingQueue", true, false) as Label
	assert(panel.visible and tank.is_visible_in_tree() and queue.text.begins_with("1. Tank · "))
	await _ticks(40)
	var produced := current_scene.get_node("Units/Unit14") as Node3D
	assert(produced.global_position.is_equal_approx(hq.get_node("ProductionExit").global_position) and queue.text == "Idle")

	await _escape()
	await _menu("SaveButton")
	await _menu("LoadButton")
	assert(_detail() == "Saved match loaded." and current_scene.has_node("Units/Unit14"),
		"A resumed legacy match can be saved and loaded again with the old roster")
	var with_airport: Dictionary = JSON.parse_string(modern)
	with_airport.schemaVersion = 5
	with_airport.state.session.simulation.erase("workshopResearch")
	with_airport.state.session.simulation.buildings.append({
		"id": 16, "hitPoints": 900, "queue": [],
		"placement": {"owner": 1, "kind": 3, "position": {"x": -20, "z": -49}, "quarterTurns": 0}
	})
	_write(JSON.stringify(_integers(with_airport), "", true, true))
	await _menu("LoadButton")
	assert(_detail() == "Saved match loaded." and current_scene.has_node("BlueTankFactory"))
	assert(current_scene.has_node("OrangeTankFactory") and not current_scene.has_node("Units/Unit14"))
	await _menu("ResumeButton")
	var airport := current_scene.get_node("Building16") as Node3D
	var camera := root.get_camera_3d()
	var focus := airport.global_position
	camera.look_at_from_position(focus + Vector3(20, 46, 40), focus)
	camera.reset_physics_interpolation()
	await process_frame
	await _click(camera.unproject_position(focus + Vector3.UP * 0.5))
	assert(panel.visible and panel.find_child("BuildingTitle", true, false).text == "Airport")
	assert(panel.find_child("TrainReconHelicopter", true, false).is_visible_in_tree())
	assert(not tank.is_visible_in_tree())
	print("Legacy production smoke checks passed.")
	quit()

func _detail() -> String:
	return current_scene.get_node("MatchMenuLayer/MatchMenu").find_child("MatchDetail", true, false).text

func _menu(button_name: String) -> void:
	var button := current_scene.get_node("MatchMenuLayer/MatchMenu").find_child(button_name, true, false) as Button
	await _click(button.get_global_rect().get_center())

func _write(document: String) -> void:
	var file := FileAccess.open(SAVE, FileAccess.WRITE)
	assert(file != null)
	file.store_string(document)
	file.close()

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

func _escape() -> void:
	for pressed in [true, false]:
		var event := InputEventKey.new()
		event.keycode = KEY_ESCAPE
		event.pressed = pressed
		Input.parse_input_event(event)
		Input.flush_buffered_events()
		await process_frame

func _click(point: Vector2) -> void:
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = pressed
		event.position = point
		event.global_position = point
		Input.parse_input_event(event)
		Input.flush_buffered_events()
		await process_frame
	await _ticks(4)

func _ticks(count: int) -> void:
	for tick in range(count):
		await physics_frame
