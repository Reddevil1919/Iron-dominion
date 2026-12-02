extends SceneTree

const SAVE := "user://match-save.json"
const BLUE_SITE := Vector3(-17, 0, -7)
const ORANGE_BARRACKS_EXIT := Vector3(46, 0, 24)
const BLOCKER := Vector3(46, 0, 30)
const RESERVE := Vector3(20, 0, -51)

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	assert(not FileAccess.file_exists(SAVE))
	await _restart()
	await _fresh_opening()
	print("Fresh construction and production verified.")
	await _restart()
	await _restored_match()
	print("AI production loop smoke checks passed.")
	quit()

func _restart() -> void:
	assert(change_scene_to_file("res://Scenes/Battlefield.tscn") == OK)
	await scene_changed
	root.size = Vector2i(1280, 720)
	var region := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	NavigationServer3D.map_set_use_async_iterations(region.get_navigation_map(), false)
	await _ticks(8)

func _fresh_opening() -> void:
	var hud := current_scene.get_node("SelectionLayer")
	var barracks := current_scene.get_node("BlueBarracks") as Node3D
	await _world_click(barracks.position + Vector3.UP * 2)
	await _button(hud, "TrainInfantry")
	await _key(KEY_B)
	await _button(hud, "PlaceResearchCenter")
	await _world_click(BLUE_SITE)
	assert(current_scene.has_node("ConstructionSite"))
	await _ticks(615)
	var research_center := _structure_at(BLUE_SITE)
	assert(research_center != null, "The player's research center completes in a fresh match")
	await _world_click(BLUE_SITE + Vector3.UP)
	assert(not (hud.find_child("ResearchWorkshop", true, false) as Button).disabled)
	await _button(hud, "ResearchWorkshop")
	await _ticks(305)
	await _save()

	var state := _simulation()
	assert(_spawned_by(state, 1, 0) and _spawned_by(state, 2, 1),
		"The player trains infantry and the AI trains a tank from the starting factory")
	assert(state.workshopResearch[0].remainingTicks == 0 and state.workshopResearch[0].player == 1)
	assert(state.result == 0, "The player can construct, train and research with an active opponent")
	await _button(_menu(), "ResumeButton")

func _restored_match() -> void:
	await _save()
	var checkpoint := _document()
	var state: Dictionary = checkpoint.state.session.simulation
	var orange: Dictionary = state.players[1]
	orange.credits = 1000
	state.buildings[3].queue = [{"kind": 0, "remainingTicks": 0}]
	for building in state.buildings:
		if building.id == 15:
			building.hitPoints = 1
	for unit in state.units:
		if unit.id == 3:
			unit.position = {"x": 39, "z": -39}
		if unit.id == 5:
			unit.position = {"x": BLOCKER.x, "z": BLOCKER.z}
	_write(checkpoint)
	await _load()
	await _button(_menu(), "ResumeButton")
	await _ticks(15)
	assert(not current_scene.has_node("OrangeTankFactory"), "Normal combat destroys the factory")
	assert(current_scene.get_node("Units").get_child_count() == 6, "The occupied barracks exit blocks a ready squad")

	var cleared := false
	for tick in range(200):
		if current_scene.has_node("Units/Unit16"):
			cleared = true
			break
		await physics_frame
	assert(cleared, "The AI moves the blocker and the ready infantry spawns")
	var reinforcement := current_scene.get_node("Units/Unit16") as Node3D
	assert(reinforcement.position.distance_to(ORANGE_BARRACKS_EXIT) < 1)
	await _save()
	state = _simulation()
	assert(state.constructionSites.size() == 1 and state.constructionSites[0].placement.kind == 2,
		"Only one replacement factory is reserved")
	assert(state.constructionSites[0].placement.owner == 2)
	await _load()
	await _button(_menu(), "ResumeButton")
	await _ticks(885)
	await _save()
	var updated := _document()
	state = updated.state.session.simulation
	assert(_spawned_by(state, 2, 1), "The restored replacement factory trains a tank through its exit")
	assert(not current_scene.has_node("OrangeTankFactory"), "The rebuilt factory uses a new building ID")

	# Stage the last engagement from the verified continuation, leaving two completed enemy HQs.
	var next_id := 15
	for unit in state.units:
		next_id = maxi(next_id, int(unit.id))
		if unit.owner == 2 and unit.hitPoints > 0:
			unit.position = {"x": 49, "z": 42}
			unit.route = null
			unit.focusedTarget = null
		if unit.id == 3:
			unit.hitPoints = unit.startingHitPoints
			unit.position = {"x": 20, "z": -24}
			unit.route = null
			unit.focusedTarget = null
			unit.nextShot = null
	for building in state.buildings:
		next_id = maxi(next_id, int(building.id))
		if building.id == 8:
			building.hitPoints = 1
	state.buildings.append({
		"id": next_id + 1, "hitPoints": 1, "queue": [],
		"placement": {"owner": 2, "kind": 0, "position": {"x": RESERVE.x, "z": RESERVE.z}, "quarterTurns": 0}
	})
	_write(updated)
	await _load()
	await _button(_menu(), "ResumeButton")
	for tick in range(50):
		if not current_scene.get_node("OrangeHQ").has_node("HealthBar"):
			break
		await physics_frame
	assert(not paused and not current_scene.get_node("OrangeHQ").has_node("HealthBar"),
		"The surviving completed reserve HQ keeps the match running")

	var tank := current_scene.get_node("Units/Unit3") as Node3D
	_focus(Vector3(20, 0, -35))
	await _world_click(tank.position + Vector3.UP)
	await _world_click(Vector3(20, 0, -38), MOUSE_BUTTON_RIGHT)
	for tick in range(260):
		if paused:
			break
		await physics_frame
	assert(paused and _menu().find_child("MatchTitle", true, false).text == "Victory",
		"The last completed HQ ends the restored match")

func _spawned_by(state: Dictionary, player: int, kind: int) -> bool:
	for unit in state.units:
		if unit.id > 15 and unit.owner == player and unit.kind == kind:
			return true
	return false

func _structure_at(point: Vector3) -> Node3D:
	for node in current_scene.get_children():
		if node is StaticBody3D and node.name.begins_with("Building") and node.position.distance_to(point) < 0.1:
			return node
	return null

func _focus(point: Vector3) -> void:
	var camera := root.get_camera_3d()
	camera.look_at_from_position(point + Vector3(25, 47, 40), point)
	camera.reset_physics_interpolation()

func _save() -> void:
	await _key(KEY_ESCAPE)
	assert(paused)
	await _button(_menu(), "SaveButton")
	assert(_menu().find_child("MatchDetail", true, false).text == "Match saved.")

func _load() -> void:
	await _button(_menu(), "LoadButton")
	assert(_menu().find_child("MatchDetail", true, false).text == "Saved match loaded.")

func _simulation() -> Dictionary:
	return _document().state.session.simulation

func _document() -> Dictionary:
	return JSON.parse_string(FileAccess.get_file_as_string(SAVE))

func _write(document: Dictionary) -> void:
	var file := FileAccess.open(SAVE, FileAccess.WRITE)
	assert(file != null)
	file.store_string(JSON.stringify(_integers(document), "", true, true))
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

func _menu() -> Node:
	return current_scene.get_node("MatchMenuLayer/MatchMenu")

func _button(parent: Node, name: String) -> void:
	var button := parent.find_child(name, true, false) as Button
	await _click(button.get_global_rect().get_center())

func _world_click(point: Vector3, button := MOUSE_BUTTON_LEFT) -> void:
	await _click(root.get_camera_3d().unproject_position(point), button)

func _key(keycode: Key) -> void:
	for pressed in [true, false]:
		var event := InputEventKey.new()
		event.keycode = keycode
		event.pressed = pressed
		Input.parse_input_event(event)
		Input.flush_buffered_events()
		await process_frame

func _click(point: Vector2, button := MOUSE_BUTTON_LEFT) -> void:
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
	await _ticks(4)

func _ticks(count: int) -> void:
	for tick in range(count):
		await physics_frame
