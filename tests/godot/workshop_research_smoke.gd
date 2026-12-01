extends SceneTree

const SAVE := "user://match-save.json"
const SITE := Vector3(-17, 0, -7)
const RESERVE_SITE := Vector3(-23, 0, -46)

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	assert(not FileAccess.file_exists(SAVE))
	assert(change_scene_to_file("res://Scenes/Battlefield.tscn") == OK)
	await scene_changed
	root.size = Vector2i(960, 540)
	var region := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	NavigationServer3D.map_set_use_async_iterations(region.get_navigation_map(), false)
	await _ticks(8)

	var hud := current_scene.get_node("SelectionLayer")
	var panel := hud.get_node("ProductionPanel") as Control
	var research := panel.find_child("ResearchWorkshop", true, false) as Button
	var progress := panel.find_child("WorkshopProgress", true, false) as ProgressBar
	var status := panel.find_child("WorkshopStatus", true, false) as Label
	var notice := hud.find_child("OrderMessage", true, false) as Label
	var credits := hud.get_node("EconomyPanel").find_child("Credits", true, false) as Label

	await _key(KEY_B)
	var place := hud.find_child("PlaceResearchCenter", true, false) as Button
	await _click(place.get_global_rect().get_center())
	await _world_click(SITE)
	assert(current_scene.has_node("ConstructionSite"))
	await _ticks(370)
	assert(current_scene.has_node("Building16"), "The research center completes through ordinary construction")
	await _world_click(SITE + Vector3.UP)
	assert(panel.visible and research.is_visible_in_tree() and not research.disabled and research.text.contains("200"))
	assert(root.get_visible_rect().encloses(panel.get_global_rect()), "The research panel fits at 960 × 540")
	assert(status.text.begins_with("Available") and progress.value == 0)
	var balance := _balance(credits)
	await _click(research.get_global_rect().get_center())
	await _ticks(24)
	assert(status.text.begins_with("Researching") and research.disabled and progress.value > 0)
	assert(balance - _balance(credits) >= 190, "Accepting research reserves the stated cost")

	await _key(KEY_ESCAPE)
	await _menu("SaveButton")
	var active := _document()
	assert(active.schemaVersion == 6)
	var simulation: Dictionary = active.state.session.simulation
	var paid: Dictionary = simulation.workshopResearch[0]
	var saved_count := int(paid.remainingTicks)
	assert(paid.center == 16 and saved_count > 0 and saved_count < 300)
	await _menu("ResumeButton")
	await _ticks(20)
	await _key(KEY_ESCAPE)
	await _menu("LoadButton")
	assert(_detail() == "Saved match loaded.")
	await _menu("SaveButton")
	assert(_document().state.session.simulation.workshopResearch[0].remainingTicks == saved_count)
	await _menu("ResumeButton")
	await _world_click(SITE + Vector3.UP)
	assert(status.text.begins_with("Researching") and research.disabled)
	assert(absf(progress.value - (1 - saved_count / 300.0)) < 0.05, "The panel restores the in-progress bar")

	# Place a reserve center and put the first center one hit from destruction.
	await _key(KEY_ESCAPE)
	simulation.buildings.append({
		"id": 17, "hitPoints": 750, "queue": [],
		"placement": {"owner": 1, "kind": 4, "position": {"x": RESERVE_SITE.x, "z": RESERVE_SITE.z}, "quarterTurns": 0}
	})
	for building in simulation.buildings:
		if building.id == 16:
			building.hitPoints = 1
	for unit in simulation.units:
		if unit.id == 6:
			unit.position = {"x": -27, "z": -8}
	_write(active)
	await _menu("LoadButton")
	assert(_detail() == "Saved match loaded." and current_scene.has_node("Building17"))
	await _menu("ResumeButton")
	for tick in range(45):
		if not current_scene.has_node("Building16"):
			break
		await physics_frame
	assert(not current_scene.has_node("Building16") and notice.text.begins_with("Research paused"))
	await _world_click(RESERVE_SITE + Vector3.UP)
	assert(panel.visible and status.text.contains("Progress saved"))
	assert(research.is_visible_in_tree() and not research.disabled and research.text.contains("No additional cost"))
	assert(absf(progress.value - (1 - saved_count / 300.0)) < 0.05)
	var paused_progress := progress.value
	await _key(KEY_ESCAPE)
	await _menu("SaveButton")
	assert(_document().state.session.simulation.workshopResearch[0].center == null)
	await _menu("LoadButton")
	assert(_detail() == "Saved match loaded.")
	await _menu("ResumeButton")
	await _world_click(RESERVE_SITE + Vector3.UP)
	assert(status.text.contains("Progress saved") and progress.value == paused_progress and not research.disabled)

	balance = _balance(credits)
	await _click(research.get_global_rect().get_center())
	assert(_balance(credits) >= balance and status.text.begins_with("Researching"))
	await _ticks(saved_count + 6)
	assert(status.text == "Acquired" and progress.value == 1 and research.disabled)

	await _key(KEY_ESCAPE)
	await _menu("SaveButton")
	assert(_document().state.session.simulation.workshopResearch[0].remainingTicks == 0)
	await _menu("LoadButton")
	assert(_detail() == "Saved match loaded.")
	await _menu("ResumeButton")
	await _world_click(RESERVE_SITE + Vector3.UP)
	assert(status.text == "Acquired" and progress.value == 1 and research.disabled)
	print("Workshop research smoke checks passed.")
	quit()

func _balance(label: Label) -> int:
	return int(label.text.get_slice(" ", 0))

func _document() -> Dictionary:
	return JSON.parse_string(FileAccess.get_file_as_string(SAVE))

func _detail() -> String:
	return current_scene.get_node("MatchMenuLayer/MatchMenu").find_child("MatchDetail", true, false).text

func _menu(button_name: String) -> void:
	var button := current_scene.get_node("MatchMenuLayer/MatchMenu").find_child(button_name, true, false) as Button
	await _click(button.get_global_rect().get_center())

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

func _world_click(point: Vector3) -> void:
	await _click(root.get_camera_3d().unproject_position(point))

func _key(keycode: Key) -> void:
	for pressed in [true, false]:
		var event := InputEventKey.new()
		event.keycode = keycode
		event.pressed = pressed
		Input.parse_input_event(event)
		Input.flush_buffered_events()
		await process_frame

func _click(point: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	Input.parse_input_event(motion)
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = pressed
		event.position = point
		event.global_position = point
		event.button_mask = MOUSE_BUTTON_MASK_LEFT if pressed else 0
		Input.parse_input_event(event)
		Input.flush_buffered_events()
		await process_frame
	await _ticks(4)

func _ticks(count: int) -> void:
	for tick in range(count):
		await physics_frame
