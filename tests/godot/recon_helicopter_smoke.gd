extends SceneTree

const SAVE := "user://match-save.json"
const AIRPORT := Vector3(-19, 0, -43)
const PAD := Vector3(-17, 0, -43)
const ROADBLOCK := Vector3.ZERO
const DESTINATION := Vector3(23, 0, 20)
const SCOUT_CELL := Vector3(35, 0, -12)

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

	await _key(KEY_ESCAPE)
	await _menu("SaveButton")
	assert(_exploration_at(SCOUT_CELL) == 0, "Ground units leave the scouting cell unexplored")
	await _menu("ResumeButton")

	var camera := root.get_camera_3d()
	var hud := current_scene.get_node("SelectionLayer")
	await _key(KEY_B)
	var placement := hud.find_child("PlaceAirport", true, false) as Button
	await _click(placement.get_global_rect().get_center())
	await _click(camera.unproject_position(AIRPORT))
	assert(current_scene.has_node("ConstructionSite"), "The airport is built with the normal placement controls")
	await _ticks(740)
	assert(current_scene.has_node("Building16"))
	await _click(camera.unproject_position(AIRPORT + Vector3.UP * 0.16))
	var panel := hud.get_node("ProductionPanel") as Control
	var train := panel.find_child("TrainReconHelicopter", true, false) as Button
	var queue := panel.find_child("TrainingQueue", true, false) as Label
	assert(panel.visible and train.is_visible_in_tree() and train.text.contains("180") and not train.disabled)
	await _click(train.get_global_rect().get_center())
	await _ticks(20)
	assert(queue.text.begins_with("1. Recon helicopter · "), "The airport owns the training order")

	await _key(KEY_ESCAPE)
	await _menu("SaveButton")
	var remaining := _airport_queue_ticks()
	assert(remaining > 0 and remaining < 240)
	await _menu("ResumeButton")
	await _ticks(30)
	await _key(KEY_ESCAPE)
	await _menu("LoadButton")
	assert(_detail() == "Saved match loaded." and not current_scene.has_node("Units/Unit17"))
	await _menu("SaveButton")
	assert(_airport_queue_ticks() == remaining, "The in-progress airport queue restores its exact remaining ticks")
	await _menu("ResumeButton")

	for tick in range(250):
		if current_scene.has_node("Units/Unit17"):
			break
		await physics_frame
	var scout := current_scene.get_node("Units/Unit17") as Node3D
	assert(scout.position.distance_to(PAD) < 0.1, "The aircraft spawns on the painted pad")
	await _ticks(14)
	assert(scout.position.y > 2 and scout.position.y < 12, "The aircraft lifts gradually")

	await _key(KEY_ESCAPE)
	await _menu("SaveButton")
	var saved_lift := scout.position
	var blade := "Model/Airframe/MainRotor"
	var saved_rotor: float = scout.get_node(blade).rotation.y
	for frame in range(12):
		await process_frame
	assert(is_equal_approx(scout.get_node(blade).rotation.y, saved_rotor))
	await _menu("ResumeButton")
	await _ticks(8)
	assert(not is_equal_approx(scout.get_node(blade).rotation.y, saved_rotor))
	await _key(KEY_ESCAPE)
	await _menu("LoadButton")
	scout = current_scene.get_node("Units/Unit17") as Node3D
	assert(scout.position.distance_to(saved_lift) < 0.001, "Loading during takeoff preserves altitude")
	assert(is_equal_approx(scout.get_node(blade).rotation.y, saved_rotor), "The rotor restores its launch phase")
	await _menu("ResumeButton")
	await _ticks(33)
	assert(absf(scout.position.y - 12) < 0.01)

	await _click(camera.unproject_position(scout.global_position + Vector3.UP * 1.4))
	var selection := hud.get_node("SelectionPanel") as Control
	assert(selection.visible and selection.find_child("SelectionTitle", true, false).text == "Recon helicopter")
	await _click(camera.unproject_position(ROADBLOCK), MOUSE_BUTTON_RIGHT)
	await _reach(scout, ROADBLOCK)
	assert(scout.position.y > 8, "The scout can hover over the roadblock")
	assert((current_scene.get_node("Units/Unit4") as Node3D).visible, "The airborne scout exposes an enemy contact")

	await _click(camera.unproject_position(DESTINATION), MOUSE_BUTTON_RIGHT)
	await _ticks(16)
	await _key(KEY_ESCAPE)
	await _menu("SaveButton")
	var saved_flight := scout.position
	assert(_exploration_at(SCOUT_CELL) != 0, "The scout reveals a previously unexplored terrain cell")
	await _menu("LoadButton")
	assert(_detail() == "Saved match loaded.")
	scout = current_scene.get_node("Units/Unit17") as Node3D
	assert(scout.position.distance_to(saved_flight) < 0.001, "Loading preserves all three displayed position coordinates")
	await _menu("ResumeButton")
	await _reach(scout, DESTINATION)

	print("Recon helicopter smoke checks passed.")
	quit()

func _reach(scout: Node3D, destination: Vector3) -> void:
	for tick in range(125):
		if Vector2(scout.position.x, scout.position.z).distance_to(Vector2(destination.x, destination.z)) < 0.12:
			return
		await physics_frame
	assert(false, "The helicopter reaches its flight waypoint")

func _document() -> Dictionary:
	return JSON.parse_string(FileAccess.get_file_as_string(SAVE))

func _exploration_at(point: Vector3) -> int:
	var explored := Marshalls.base64_to_raw(_document().state.explored)
	var fog := current_scene.get_node("FogOfWar") as MeshInstance3D
	var size := (fog.mesh as PlaneMesh).size
	var local := point - fog.global_position
	var x := floori((local.x / size.x + 0.5) * 48)
	var z := floori((local.z / size.y + 0.5) * 48)
	return explored[z * 48 + x]

func _airport_queue_ticks() -> int:
	for building in _document().state.session.simulation.buildings:
		if building.id == 16:
			return int(building.queue[0].remainingTicks)
	assert(false, "The saved airport exists")
	return 0

func _detail() -> String:
	return current_scene.get_node("MatchMenuLayer/MatchMenu").find_child("MatchDetail", true, false).text

func _menu(button_name: String) -> void:
	var button := current_scene.get_node("MatchMenuLayer/MatchMenu").find_child(button_name, true, false) as Button
	await _click(button.get_global_rect().get_center())

func _key(keycode: Key) -> void:
	for pressed in [true, false]:
		var event := InputEventKey.new()
		event.keycode = keycode
		event.pressed = pressed
		Input.parse_input_event(event)
		Input.flush_buffered_events()
		await process_frame

func _click(point: Vector2, button := MOUSE_BUTTON_LEFT) -> void:
	if DisplayServer.get_name() != "headless":
		root.warp_mouse(point)
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	Input.parse_input_event(motion)
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = button
		event.pressed = pressed
		event.position = point
		event.global_position = point
		if pressed:
			event.button_mask = MOUSE_BUTTON_MASK_LEFT if button == MOUSE_BUTTON_LEFT else MOUSE_BUTTON_MASK_RIGHT
		Input.parse_input_event(event)
		Input.flush_buffered_events()
		await process_frame
	await _ticks(3)

func _ticks(count: int) -> void:
	for tick in range(count):
		await physics_frame
