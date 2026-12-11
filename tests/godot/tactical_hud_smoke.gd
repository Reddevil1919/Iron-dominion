extends SceneTree

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	assert(change_scene_to_file("res://Scenes/Battlefield.tscn") == OK)
	await scene_changed
	root.size = Vector2i(960, 540)
	_sync_navigation()
	await _ticks(8)
	assert(current_scene.has_node("BlueTankFactory"), "Legacy launch still opens Logistics Depot")
	var menu := current_scene.get_node("MatchMenuLayer/MatchMenu")
	(menu.get_node("OpenMatchSetup") as Button).pressed.emit()
	var scenario := menu.find_child("ScenarioChoice", true, false) as OptionButton
	scenario.select(2)
	scenario.item_selected.emit(2)
	var profile := menu.find_child("ProfileChoice", true, false) as OptionButton
	assert(profile.item_count == 1 and profile.get_item_text(0) == "Active economy")
	(menu.find_child("StartScenario", true, false) as Button).pressed.emit()
	await scene_changed
	_sync_navigation()
	await _ticks(25)
	menu = current_scene.get_node("MatchMenuLayer/MatchMenu")
	var hud := current_scene.get_node("SelectionLayer")
	var map := hud.find_child("Minimap", true, false) as Control
	var panel := hud.get_node("MinimapPanel") as Control
	assert(root.get_visible_rect().encloses(panel.get_global_rect()))
	assert(hud.has_node("TopInformationBar"))
	for resolution in [Vector2i(1280, 720), Vector2i(1920, 1080), Vector2i(2560, 1440), Vector2i(960, 540)]:
		root.size = resolution
		await process_frame
		assert(root.get_visible_rect().encloses(panel.get_global_rect()), "Map panel fits %s" % resolution)
	var markers: PackedInt32Array = map.call("MarkerEntityIds")
	assert(1 in markers and 2 in markers and not 3 in markers and not 4 in markers and not 8 in markers,
		"Friendly actors remain, enemy units and HQ outside vision are absent")

	var rig := current_scene.get_node("CameraRig") as Node3D
	var initial_focus := rig.position
	await _click(_map_point(map, Vector2(-70, 42)), MOUSE_BUTTON_LEFT)
	assert(rig.position.distance_to(Vector3(-70, 0, 42)) < 1.5 and rig.position != initial_focus,
		"Map pan expected (-70, 42) but got %s from %s at %s" % [rig.position, initial_focus, _map_point(map, Vector2(-70, 42))])
	var camera := root.get_camera_3d()
	var zoom := camera.size
	for factor in [0.5, 1.5]:
		camera.size = zoom * factor
		await _click(_map_point(map, Vector2(-71, 42)), MOUSE_BUTTON_LEFT)
		assert(rig.position.distance_to(Vector3(-71, 0, 42)) < 1.5)
	camera.size = zoom
	var infantry := current_scene.get_node("Units/Unit1") as Node3D
	await _click(root.get_camera_3d().unproject_position(infantry.global_position + Vector3.UP), MOUSE_BUTTON_LEFT)
	var selection := hud.get_node("SelectionPanel") as Control
	assert(selection.visible)
	var started := infantry.position
	await _click(_map_point(map, Vector2(-58, 31)), MOUSE_BUTTON_RIGHT)
	await _ticks(45)
	assert(infantry.position.distance_to(started) > 4 and selection.visible, "Map input moved the unit without clearing selection")
	started = infantry.position
	(selection.find_child("AttackMoveButton", true, false) as Button).pressed.emit()
	await _click(_map_point(map, Vector2(-41, 34)), MOUSE_BUTTON_LEFT)
	await _ticks(28)
	assert(infantry.position.distance_to(started) > 3 and selection.visible, "Map Attack Move is isolated from world selection")
	var focus_before := rig.position
	var alert := hud.find_child("TacticalAlert1", true, false) as Button
	assert(alert.visible and alert.text.contains("Idle builder"))
	alert.pressed.emit()
	assert(rig.position != focus_before, "An alert focuses the camera")

	var hq := current_scene.get_node("BlueHQ") as Node3D
	await _click(_map_point(map, Vector2(hq.position.x, hq.position.z)), MOUSE_BUTTON_LEFT)
	await _click(root.get_camera_3d().unproject_position(hq.global_position + Vector3.UP * 2), MOUSE_BUTTON_LEFT)
	var production := hud.get_node("ProductionPanel") as Control
	assert(production.visible and root.get_visible_rect().encloses(production.get_global_rect()),
		"Producer visibility %s, panel %s, viewport %s, HQ click %s" % [production.visible,
			production.get_global_rect(), root.get_visible_rect(), root.get_camera_3d().unproject_position(hq.global_position + Vector3.UP * 2)])
	var builder := production.find_child("TrainConstructionBulldozer", true, false) as Button
	builder.pressed.emit()
	builder.pressed.emit()
	await _ticks(3)
	var queue := production.find_child("ManagedTrainingOrders", true, false) as OptionButton
	assert(queue.item_count == 2)
	queue.select(1)
	(production.find_child("CancelTrainingOrder", true, false) as Button).pressed.emit()
	await _ticks(3)
	assert(queue.item_count == 1)
	(production.find_child("SetRally", true, false) as Button).pressed.emit()
	await _click(_map_point(map, Vector2(-55, 67)), MOUSE_BUTTON_LEFT)
	assert((production.find_child("RallyStatus", true, false) as Label).text.contains("-55, 67"))

	(menu.find_child("PauseButton", true, false) as Button).pressed.emit()
	(menu.find_child("SaveButton", true, false) as Button).pressed.emit()
	var checkpoint: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("user://match-desert_supply-economy.json"))
	var saved: Dictionary = checkpoint.state.session.simulation.buildings[0]
	assert(checkpoint.schemaVersion == 11 and saved.queue.size() == 1 and saved.has("rally"))
	(menu.find_child("LoadButton", true, false) as Button).pressed.emit()
	assert(paused)
	var scale := menu.find_child("InterfaceScale", true, false) as OptionButton
	scale.select(0)
	scale.item_selected.emit(0)
	var settings := ConfigFile.new()
	assert(settings.load("user://interface.cfg") == OK and is_equal_approx(settings.get_value("interface", "scale"), 0.85))
	var binding := menu.find_child("HoldBinding", true, false) as Button
	binding.pressed.emit()
	await _press(KEY_B)
	assert(binding.text.ends_with("H"), "The existing construction shortcut cannot be reassigned")
	binding.pressed.emit()
	await _press(KEY_J)
	assert(binding.text.ends_with("J"))
	assert(settings.load("user://interface.cfg") == OK and settings.get_value("interface", "hold") == KEY_J)
	(menu.find_child("RestartButton", true, false) as Button).pressed.emit()
	await scene_changed
	_sync_navigation()
	await _ticks(8)
	assert(current_scene.has_node("BlueHQ") and not current_scene.has_node("BlueTankFactory"))
	assert(is_equal_approx(root.content_scale_factor, 0.85))
	menu = current_scene.get_node("MatchMenuLayer/MatchMenu")
	assert((menu.find_child("HoldBinding", true, false) as Button).text.ends_with("J"))
	print("Tactical HUD smoke checks passed.")
	quit()

func _map_point(map: Control, point: Vector2) -> Vector2:
	return map.get_global_rect().position + (map.call("ProjectWorld", point) as Vector2)

func _sync_navigation() -> void:
	var region := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	NavigationServer3D.map_set_use_async_iterations(region.get_navigation_map(), false)

func _click(point: Vector2, button: MouseButton) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	Input.parse_input_event(motion)
	Input.flush_buffered_events()
	await process_frame
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = button
		event.button_mask = (MOUSE_BUTTON_MASK_LEFT if button == MOUSE_BUTTON_LEFT else MOUSE_BUTTON_MASK_RIGHT) if pressed else 0
		event.pressed = pressed
		event.position = point
		event.global_position = point
		Input.parse_input_event(event)
		Input.flush_buffered_events()
		await process_frame
	await _ticks(4)

func _press(key: Key) -> void:
	for pressed in [true, false]:
		var event := InputEventKey.new()
		event.keycode = key
		event.pressed = pressed
		Input.parse_input_event(event)
		Input.flush_buffered_events()
		await process_frame

func _ticks(count: int) -> void:
	for tick in range(count):
		await physics_frame
