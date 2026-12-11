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
	await _ticks(12)
	var base := _save()
	assert(base.schemaVersion == 12)
	var selector := current_scene.get_node("SelectionLayer/FormationChoice") as OptionButton
	assert(selector.item_count == 5)

	for kind in range(5):
		_load_actors(base, {1: Vector3(-62, 0, -66), 2: Vector3(-56, 0, -57), 3: Vector3(-60, 0, -45)})
		_menu("ResumeButton")
		selector.select(kind)
		await _select(1)
		await _select(2, true)
		await _select(3, true)
		await _ground(Vector3(-33, 0, -62))
		var issued := _save()
		var routes: Array = issued.state.session.simulation.movement.traveling
		assert(routes.size() == 3, "Formation %d assigned all mixed infantry and armor slots" % kind)
		var aims := _destinations(routes)
		var center := Vector3.ZERO
		for aim in aims.values():
			center += aim
		assert((center / 3.0).distance_to(Vector3(-33, 0, -62)) < 0.5)
		var preview := current_scene.get_node("FormationPreview") as MeshInstance3D
		assert(preview.mesh.get_surface_count() == 1)
		if kind == 2:
			_menu("ResumeButton")
			await _ticks(25)
			_menu("PauseButton")
			_menu("LoadButton")
			assert(_unit(1).global_position.distance_to(aims[1]) > 2.0, "Restored formation is still traveling")
		_menu("ResumeButton")
		await _ticks(330)
		for id in aims:
			assert(_unit(id).global_position.distance_to(aims[id]) < 0.27,
				"Formation %d actor %d reached its reserved slot" % [kind, id])
		_menu("PauseButton")

	_load_actors(base, {1: Vector3(-64, 0, 6), 2: Vector3(-65, 0, 14), 3: Vector3(-67, 0, 23)})
	_menu("ResumeButton")
	selector.select(3)
	await _select(1)
	await _select(2, true)
	await _select(3, true)
	await _ground(Vector3(-22, 0, 6))
	var mixed := _save()
	var mixed_aims := _destinations(mixed.state.session.simulation.movement.traveling)
	assert(mixed_aims.size() == 3)
	_menu("ResumeButton")
	for tick in range(410):
		await physics_frame
		for id in [1, 2, 3]:
			var point := _unit(id).global_position
			assert(not (point.x > -46 and point.x < -31 and point.z > 1 and point.z < 13))
	for id in mixed_aims:
		assert(_unit(id).global_position.distance_to(mixed_aims[id]) < 0.27)
	_menu("PauseButton")

	_load_actors(base, {1: Vector3(-34, 0, -51), 18: Vector3(-25, 12, -55)}, true)
	_menu("ResumeButton")
	await _select(1)
	await _ground(Vector3(-36, 0, -72))
	await _select(18, true)
	await _ground(Vector3(0, 0, -30))
	var partial := _save()
	assert(_state(partial, 1).route.waypoints[-1].z < -70, "Ground rejection preserves the older route")
	assert(_state(partial, 18).route.waypoints[-1].z > -31, "The aircraft accepted the same destination")
	_menu("ResumeButton")
	await _ticks(175)
	assert(_unit(1).global_position.distance_to(Vector3(-36, 0, -72)) < 0.35)
	assert(_unit(18).global_position.distance_to(Vector3(0, 12, -30)) < 0.35)
	_menu("PauseButton")

	_load_actors(base, {1: Vector3(-105, 0, -73)})
	_menu("ResumeButton")
	await _select(1)
	await _ground(Vector3(-125, 0, -73))
	await _ticks(130)
	assert(_unit(1).global_position.x < -122.8 and _unit(1).global_position.x >= -123.1,
		"A boundary click resolves to the navigable inset")
	_menu("PauseButton")

	_load_actors(base, {1: Vector3(-78, 0, -7)})
	_menu("ResumeButton")
	await _select(1)
	await _ground(Vector3(-21, 0, -7))
	var selection := current_scene.get_node("SelectionLayer")
	(selection.get_node("ConstructionButton") as Button).pressed.emit()
	await process_frame
	(selection.get_node("ConstructionPanel").find_child("PlaceBarracks", true, false) as Button).pressed.emit()
	await process_frame
	await _ground(Vector3(-57, 0, -7), MOUSE_BUTTON_LEFT)
	assert(current_scene.has_node("ConstructionSite"))
	var detoured := false
	for tick in range(480):
		await physics_frame
		var point := _unit(1).global_position
		assert(not (point.x > -62.5 and point.x < -51.5 and absf(point.z + 7) < 4.5))
		detoured = detoured or absf(point.z + 7) > 7
	assert(detoured and _unit(1).global_position.distance_to(Vector3(-21, 0, -7)) < 0.35)
	_menu("PauseButton")

	_load_actors(base, {1: Vector3(-20, 0, -6), 4: Vector3(0, 0, -6)})
	_menu("ResumeButton")
	await _select(1)
	(selection.find_child("AttackMoveButton", true, false) as Button).pressed.emit()
	await _ground(Vector3(21, 0, -6), MOUSE_BUTTON_LEFT)
	await _ticks(76)
	var interrupted := _unit(1).global_position
	await _ticks(8)
	assert(_unit(1).global_position.distance_to(interrupted) < 0.01, "Attack Move pauses in range")
	await _ticks(660)
	assert(_unit(4) == null and _unit(1).global_position.distance_to(Vector3(21, 0, -6)) < 0.35,
		"Attack Move resumes after the enemy is defeated")

	for opposing in [false, true]:
		var probe: Dictionary = current_scene.ExerciseFormationCorridor(opposing)
		print("Formation corridor opposing=%s %s" % [opposing, probe])
		assert(not opposing or probe.restored, "Congestion resumes from its captured state")
		assert(probe.completed == 20 and probe.stuck == 0 and probe.minimum_separation >= 1.69,
			"All 20 corridor actors must clear, preserve separation and finish without a stuck actor")
	print("Formation movement smoke checks passed.")
	quit()


func _load_actors(original: Dictionary, positions: Dictionary, helicopter := false) -> void:
	var save := original.duplicate(true)
	var simulation: Dictionary = save.state.session.simulation
	if helicopter:
		simulation.units.append({"id": 18, "owner": 1, "kind": 3, "spawnPosition": {"x": -25, "z": -55},
			"position": {"x": -25, "z": -55}, "startingHitPoints": 250, "hitPoints": 250, "launchTick": 1,
			"route": null, "focusedTarget": null, "nextShot": null})
	for unit in simulation.units:
		var id := int(unit.id)
		if positions.has(id):
			var point: Vector3 = positions[id]
			unit.position = {"x": point.x, "z": point.z}
			if id == 4:
				unit.hitPoints = 50
		else:
			unit.position = null
			unit.hitPoints = 0
	simulation.combat = {"weapons": [], "projectiles": []}
	simulation.movement = {"pending": [], "traveling": []}
	var file := FileAccess.open(SLOT, FileAccess.WRITE)
	assert(file != null)
	file.store_string(JSON.stringify(_integers(save), "", true, true))
	file.close()
	_menu("LoadButton")
	assert(paused and _unit(1) != null)


func _destinations(routes: Array) -> Dictionary:
	var results := {}
	for route in routes:
		results[int(route.actor)] = Vector3(route.destination.x, 0, route.destination.z)
	return results


func _ground(point: Vector3, button := MOUSE_BUTTON_RIGHT) -> void:
	await _click(root.get_camera_3d().unproject_position(point), button)


func _select(id: int, additive := false) -> void:
	var actor := _unit(id)
	assert(actor != null)
	await _click(root.get_camera_3d().unproject_position(actor.global_position + Vector3.UP),
		MOUSE_BUTTON_LEFT, additive)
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


func _unit(id: int) -> Node3D:
	return current_scene.get_node_or_null("Units/Unit%d" % id) as Node3D


func _menu(name: String) -> void:
	var button := current_scene.get_node("MatchMenuLayer/MatchMenu").find_child(name, true, false) as Button
	button.pressed.emit()


func _ticks(count: int) -> void:
	for _tick in range(count):
		await physics_frame


func _click(position: Vector2, button := MOUSE_BUTTON_LEFT, additive := false) -> void:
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
		click.shift_pressed = additive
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
