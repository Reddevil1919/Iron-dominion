extends SceneTree

const MAP := "res://Scenes/Battlefield.tscn"
const SLOT := "user://match-desert_outpost-advanced.json"

func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	assert(not FileAccess.file_exists(SLOT))
	assert(change_scene_to_file(MAP) == OK)
	await scene_changed
	root.size = Vector2i(1280, 720)
	var region := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	NavigationServer3D.map_set_use_async_iterations(region.get_navigation_map(), false)
	await _ticks(15)
	assert(current_scene.has_node("SelectionLayer/CombatProfile"))
	assert(current_scene.get_node("Sectors").get_child_count() == 5)
	await _train("BlueBarracks", "TrainAntiTankSquad", 245)
	await _train("BlueTankFactory", "TrainMobileAirDefense", 365)
	var roster := _save()
	assert(roster.schemaVersion == 12 and not FileAccess.file_exists("user://match-desert_outpost.json"))
	var at := _kind_id(roster, 4)
	var aa := _kind_id(roster, 5)
	assert(at > 0 and aa > 0, "Both advanced units were produced through their normal building queues")
	var helicopter := maxi(at, aa) + 1

	_menu("ResumeButton")
	assert(await _move_spawn(at, Vector3(-115, 0, -30)), "The new infantry responds to a move order")
	assert(await _move_spawn(aa, Vector3(-112, 0, 91)), "The new carrier responds to a move order")
	_menu("PauseButton")

	_set_encounter(roster, at, 6, 15.0)
	_menu("ResumeButton")
	await _ticks(325)
	assert(_unit(at) != null and _unit(6) == null, "Anti-tank infantry wins from a clear 15 m firing position")
	_menu("PauseButton")

	_set_encounter(roster, at, 4, 8.0)
	_menu("ResumeButton")
	await _ticks(675)
	assert(_unit(at) == null and _unit(4) != null, "Rifle infantry wins a close encounter with the AT squad")
	_menu("PauseButton")

	_set_encounter(roster, 1, helicopter, 12.0, helicopter)
	_menu("ResumeButton")
	await _ticks(80)
	var ground_only := _save()
	assert(_state(ground_only, helicopter).hitPoints == 250, "Ground-only rifles cannot hit aircraft")

	_set_encounter(roster, aa, helicopter, 15.0, helicopter)
	_menu("ResumeButton")
	await _ticks(90)
	assert(_unit(aa) != null and _unit(helicopter) == null, "Air defense destroys a visible helicopter")
	_menu("PauseButton")

	_set_encounter(roster, 3, 4, 8.0)
	_menu("ResumeButton")
	await _ticks(3)
	var dual := _save()
	var weapon_ids := []
	for weapon in dual.state.session.simulation.combat.weapons:
		if weapon.shooter == 3:
			weapon_ids.append(weapon.weaponId)
	assert(weapon_ids == ["coaxial_burst", "tank_cannon"], "Both tank weapons have been fired")
	assert(_state(dual, 4).hitPoints == 367)

	_set_encounter(roster, at, 6, 15.0)
	_menu("ResumeButton")
	await _ticks(3)
	var flight := _save()
	assert(flight.state.session.simulation.combat.projectiles.size() == 1)
	assert(_state(flight, 6).hitPoints == 600, "The rocket has launched and damage is still pending")
	_menu("LoadButton")
	assert(paused)
	_menu("ResumeButton")
	await _ticks(16)
	var impact := _save()
	assert(impact.state.session.simulation.combat.projectiles.is_empty())
	assert(_state(impact, 6).hitPoints == 500, "The resumed rocket hit exactly once")
	_menu("LoadButton")
	_menu("ResumeButton")
	await _ticks(16)
	assert(_state(_save(), 6).hitPoints == 500, "Restoring after the hit does not duplicate it")
	print("Advanced combat smoke checks passed.")
	quit()


func _train(building: String, button_name: String, ticks: int) -> void:
	var point := (current_scene.get_node(building) as Node3D).global_position + Vector3.UP * 2
	await _click(root.get_camera_3d().unproject_position(point))
	var panel := current_scene.get_node("SelectionLayer/ProductionPanel")
	var button := panel.find_child(button_name, true, false) as Button
	assert(button != null and button.is_visible_in_tree() and not button.disabled, "Active production option: " + button_name)
	button.pressed.emit()
	await _ticks(ticks)


func _move_spawn(id: int, destination: Vector3) -> bool:
	var actor := _unit(id)
	assert(actor != null and actor.has_node("HealthBar"))
	var start := actor.global_position
	var camera := root.get_camera_3d()
	await _click(camera.unproject_position(start + Vector3.UP))
	await _click(camera.unproject_position(destination), MOUSE_BUTTON_RIGHT)
	await _ticks(75)
	return actor.global_position.distance_to(start) > 3


func _kind_id(save: Dictionary, kind: int) -> int:
	for unit in save.state.session.simulation.units:
		if unit.kind == kind and unit.owner == 1:
			return int(unit.id)
	return 0


func _state(save: Dictionary, id: int) -> Dictionary:
	for unit in save.state.session.simulation.units:
		if unit.id == id:
			return unit
	return {}


func _save() -> Dictionary:
	_menu("PauseButton")
	_menu("SaveButton")
	assert(paused and FileAccess.file_exists(SLOT))
	return JSON.parse_string(FileAccess.get_file_as_string(SLOT))


func _set_encounter(roster: Dictionary, blue: int, orange: int, distance: float, helicopter := 0) -> void:
	assert(paused)
	var save := roster.duplicate(true)
	var state: Dictionary = save.state.session.simulation
	if helicopter != 0:
		state.units.append({
			"id": helicopter, "owner": 2, "kind": 3, "spawnPosition": {"x": 14, "z": 0},
			"startingHitPoints": 250, "hitPoints": 250, "position": {"x": distance, "z": 0},
			"route": null, "focusedTarget": null, "nextShot": null, "launchTick": 1
		})
	for unit in state.units:
		unit.route = null
		unit.focusedTarget = null
		unit.nextShot = null
		unit.suppressedThrough = null
		if unit.id == blue or unit.id == orange:
			unit.hitPoints = unit.startingHitPoints
			unit.position = {"x": 0 if unit.id == blue else distance, "z": 0}
		else:
			unit.hitPoints = 0
			unit.position = null
	state.combat = {"weapons": [], "projectiles": []}
	var file := FileAccess.open(SLOT, FileAccess.WRITE)
	assert(file != null)
	file.store_string(JSON.stringify(_integers(save), "", true, true))
	file.close()
	_menu("LoadButton")
	assert(_unit(blue) != null and _unit(orange) != null
		and is_equal_approx(_unit(orange).global_position.x, distance), "The controlled encounter loaded")


func _unit(id: int) -> Node3D:
	return current_scene.get_node_or_null("Units/Unit%d" % id) as Node3D


func _menu(name: String) -> void:
	var button := current_scene.get_node("MatchMenuLayer/MatchMenu").find_child(name, true, false) as Button
	button.pressed.emit()


func _ticks(count: int) -> void:
	for _tick in range(count):
		await physics_frame


func _click(position: Vector2, button := MOUSE_BUTTON_LEFT) -> void:
	assert(root.get_visible_rect().has_point(position), "World input must be on screen")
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
	await _ticks(3)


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
