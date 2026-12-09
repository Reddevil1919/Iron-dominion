extends SceneTree

const SLOT := "user://match-desert_outpost.json"
const MAP := "res://Scenes/Battlefield.tscn"


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	assert(not FileAccess.file_exists(SLOT))
	assert(change_scene_to_file(MAP) == OK)
	await scene_changed
	root.size = Vector2i(1280, 720)
	var region := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	var navigation := region.get_navigation_map()
	NavigationServer3D.map_set_use_async_iterations(navigation, false)
	for _attempt in range(40):
		await physics_frame
		if NavigationServer3D.map_get_iteration_id(navigation) > 0 and NavigationServer3D.map_get_closest_point(
			navigation, Vector3(-26, 0, -29)).distance_to(Vector3(-26, 0, -29)) < 0.05:
			break
	var collider := current_scene.get_node("Terrain/GroundCollision") as CollisionShape3D
	assert((collider.shape as BoxShape3D).size == Vector3(256, 0.5, 256))
	assert(current_scene.get_node("Sectors").get_child_count() == 5)
	assert(current_scene.has_node("BlueTankFactory") and current_scene.has_node("OrangeTankFactory"))
	assert(current_scene.get_node("CoverZones/NorthShelf").get_meta("cover_facing") == "South")
	for z in [-29.0, 29.0]:
		var path := NavigationServer3D.map_get_path(navigation, Vector3(-26, 0, z), Vector3(26, 0, z), true)
		assert(path.size() > 2 and path[-1].distance_to(Vector3(26, 0, z)) < 0.05,
			"Both ridge routes detour through traversable ground. Iteration %d, path %s" %
			[NavigationServer3D.map_get_iteration_id(navigation), path])

	var enemy := current_scene.get_node("Units/Unit4") as Node3D
	assert(not enemy.visible, "Fog initially hides the distant enemy")
	var enemy_positions := {}
	for id in range(4, 7):
		enemy_positions[id] = current_scene.get_node("Units/Unit%d" % id).global_position
	var tank := _tank()
	var tank_start := tank.global_position
	var camera := root.get_camera_3d()
	await _click(camera.unproject_position(tank_start + Vector3.UP))
	var destination := Vector3(-18, 0, 2)
	await _click(camera.unproject_position(destination), MOUSE_BUTTON_RIGHT)
	for _tick in range(520):
		await physics_frame
		var position := tank.global_position
		assert(not (position.x > -46 and position.x < -31 and position.z > 1 and position.z < 13))
		if position.distance_to(destination) < 0.1:
			break
	assert(tank.global_position.distance_to(destination) < 0.1, "A tank can drive around the west bastion")
	var ai_moved := false
	for id in enemy_positions:
		var unit := current_scene.get_node_or_null("Units/Unit%d" % id) as Node3D
		ai_moved = ai_moved or (unit != null and not unit.global_position.is_equal_approx(enemy_positions[id]))
	assert(ai_moved, "The active AI issues orders on this map")

	var selection := current_scene.get_node("SelectionLayer")
	(selection.get_node("ConstructionButton") as Button).pressed.emit()
	await process_frame
	(selection.get_node("ConstructionPanel").find_child("PlaceBarracks", true, false) as Button).pressed.emit()
	await process_frame
	await _click(camera.unproject_position(Vector3(-65, 0, -16)))
	await _ticks(5)
	assert(current_scene.has_node("ConstructionSite"), "Construction starts in the authored zone")
	_menu("PauseButton")
	_menu("SaveButton")
	assert(FileAccess.file_exists(SLOT) and not FileAccess.file_exists("user://match-save.json"))
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(SLOT))
	assert(saved.battlefield == "desert_outpost" and saved.scenario.version == 1)
	assert(str(saved.scenario.fingerprint).length() == 64)
	assert(saved.state.enemy != null)
	var saved_position := tank.global_position
	_menu("ResumeButton")
	await _ticks(255)
	assert(not current_scene.has_node("ConstructionSite"), "Desert construction completes")
	_menu("PauseButton")
	_menu("LoadButton")
	assert(paused and _tank().global_position.is_equal_approx(saved_position))
	assert(current_scene.has_node("ConstructionSite"), "Loading restores the pending build")

	# Keep the normal damage and victory pipeline. Arrange a one-hit target
	# in a valid versioned checkpoint so the test need not grind through the base.
	for building in saved.state.session.simulation.buildings:
		if building.id == 8:
			building.hitPoints = 1
	for unit in saved.state.session.simulation.units:
		if unit.id == 3:
			unit.position = {"x": 81, "z": -48}
			unit.focusedTarget = 8
			unit.nextShot = null
			unit.erase("route")
		elif unit.owner == 2:
			unit.position = {"x": 80 + int(unit.id) % 12, "z": -102}
			unit.focusedTarget = null
			unit.erase("route")
	var file := FileAccess.open(SLOT, FileAccess.WRITE)
	assert(file != null)
	file.store_string(JSON.stringify(_integers(saved), "", true, true))
	file.close()
	_menu("LoadButton")
	assert(_tank().global_position.is_equal_approx(Vector3(81, 0, -48)), "The map-specific slot restores combat positions")
	_menu("ResumeButton")
	for _tick in range(60):
		if paused:
			break
		await physics_frame
	var title := current_scene.get_node("MatchMenuLayer/MatchMenu").find_child("MatchTitle", true, false) as Label
	assert(paused and title.text == "Victory", "Destroying the last enemy HQ still determines victory")
	_menu("RestartButton")
	await scene_changed
	await process_frame
	assert(not paused and current_scene.get_node("Sectors").get_child_count() == 5)
	assert(_tank().global_position.is_equal_approx(tank_start), "Restart keeps the selected map and restores its roster")
	print("Desert Outpost smoke checks passed.")
	quit()


func _menu(name: String) -> void:
	var button := current_scene.get_node("MatchMenuLayer/MatchMenu").find_child(name, true, false) as Button
	button.pressed.emit()


func _tank() -> Node3D:
	return current_scene.get_node("Units/Unit3") as Node3D


func _ticks(count: int) -> void:
	for _tick in range(count):
		await physics_frame


func _click(position: Vector2, button := MOUSE_BUTTON_LEFT) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = position
	motion.global_position = position
	Input.parse_input_event(motion)
	for pressed in [true, false]:
		var click := InputEventMouseButton.new()
		click.position = position
		click.global_position = position
		click.button_index = button
		click.pressed = pressed
		if pressed:
			click.button_mask = MOUSE_BUTTON_MASK_LEFT if button == MOUSE_BUTTON_LEFT else MOUSE_BUTTON_MASK_RIGHT
		Input.parse_input_event(click)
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
