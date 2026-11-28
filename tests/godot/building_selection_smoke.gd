extends SceneTree

const SITE := Vector3(-17, 0, -7)

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	assert(change_scene_to_file("res://Scenes/Battlefield.tscn") == OK)
	await scene_changed
	root.size = Vector2i(960, 540)
	var region := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	NavigationServer3D.map_set_use_async_iterations(region.get_navigation_map(), false)
	await _ticks(8)

	var hud := current_scene.get_node("SelectionLayer")
	var panel := hud.get_node("ProductionPanel") as Control
	var title := panel.find_child("BuildingTitle", true, false) as Label
	var health := panel.find_child("BuildingHealth", true, false) as Label
	var queue := panel.find_child("TrainingQueue", true, false) as Label
	var infantry := panel.find_child("TrainInfantry", true, false) as Button
	var engineers := panel.find_child("TrainEngineers", true, false) as Button
	var tank := panel.find_child("TrainTank", true, false) as Button
	assert(not panel.visible and current_scene.has_node("BlueTankFactory") and current_scene.has_node("OrangeTankFactory"))

	await _select("BlueHQ")
	assert(panel.visible and title.text == "Headquarters" and health.text == "1500 / 1500 HP")
	assert(not tank.is_visible_in_tree(), "New headquarters have no tank production")

	await _click((hud.get_node("ConstructionButton") as Button).get_global_rect().get_center())
	var construction := hud.get_node("ConstructionPanel") as Control
	var barracks_option := construction.find_child("PlaceBarracks", true, false) as Button
	await _click(barracks_option.get_global_rect().get_center())
	await _click(root.get_camera_3d().unproject_position(SITE))
	assert(current_scene.has_node("ConstructionSite"), "The second barracks is ordered via the placement menu")
	await _ticks(435)
	assert(current_scene.has_node("Building16"))

	await _select("BlueBarracks")
	assert(panel.visible and title.text == "Barracks" and health.text == "700 / 700 HP")
	assert(infantry.text.contains("100") and engineers.text.contains("150") and not tank.is_visible_in_tree())
	assert(root.get_visible_rect().encloses(panel.get_global_rect()), "The full production panel fits at 960 × 540")
	await _click(engineers.get_global_rect().get_center())
	await _click(infantry.get_global_rect().get_center())
	assert(queue.text.begins_with("1. Engineers · ") and queue.text.contains("\n2. Infantry · "),
		"Both unit types are in order in one shared barracks queue")

	await _select("Building16")
	assert(panel.visible and title.text == "Barracks" and queue.text == "Idle", "The second barracks has its own queue")
	await _click(infantry.get_global_rect().get_center())
	assert(queue.text.begins_with("1. Infantry · ") and not queue.text.contains("Engineers"))
	await _select("BlueBarracks")
	assert(queue.text.begins_with("1. Engineers · ") and queue.text.contains("\n2. Infantry · "))

	# Keep the camera centered on the enemy building so its world click cannot hit UI.
	var hostile := current_scene.get_node("OrangeBarracks") as Node3D
	var focus := hostile.global_position
	var camera := root.get_camera_3d()
	camera.look_at_from_position(focus + Vector3(20, 46, 40), focus)
	camera.size = 60
	camera.reset_physics_interpolation()
	await process_frame
	await _select("OrangeBarracks")
	assert(not panel.visible and not infantry.is_visible_in_tree(), "The enemy barracks exposes no production controls")

	await _ticks(215)
	assert(current_scene.has_node("Units/Unit17"), "The first barracks produces its engineer")
	print("Building selection smoke checks passed.")
	quit()

func _select(building_name: String) -> void:
	var building := current_scene.get_node(building_name) as Node3D
	var point := root.get_camera_3d().unproject_position(building.global_position + Vector3.UP * 2)
	assert(root.get_visible_rect().has_point(point), "The building is on screen")
	await _click(point)

func _click(point: Vector2) -> void:
	if DisplayServer.get_name() != "headless":
		root.warp_mouse(point)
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
	await _ticks(3)

func _ticks(count: int) -> void:
	for tick in range(count):
		await physics_frame
