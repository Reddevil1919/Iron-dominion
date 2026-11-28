extends SceneTree

const BATTLEFIELD := "res://Scenes/Battlefield.tscn"


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	await _load_battlefield()
	await _check_infantry_queue()
	await _load_battlefield()
	await _check_tank_production()
	print("Unit production smoke checks passed.")
	quit()


func _load_battlefield() -> void:
	var loaded := change_scene_to_file(BATTLEFIELD)
	assert(loaded == OK, "Battlefield loads")
	await scene_changed
	root.size = Vector2i(1280, 720)
	var region := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	NavigationServer3D.map_set_use_async_iterations(region.get_navigation_map(), false)
	for tick in range(10):
		await physics_frame
		if NavigationServer3D.map_get_iteration_id(region.get_navigation_map()) > 0:
			break
	assert(NavigationServer3D.map_get_iteration_id(region.get_navigation_map()) > 0, "Navigation map is ready")


func _check_infantry_queue() -> void:
	var panel := current_scene.get_node("SelectionLayer/ProductionPanel") as PanelContainer
	var infantry := panel.find_child("TrainInfantry", true, false) as Button
	var tank := panel.find_child("TrainTank", true, false) as Button
	var credits := current_scene.get_node("SelectionLayer/EconomyPanel").find_child("Credits", true, false) as Label
	var queue := panel.find_child("TrainingQueue", true, false) as Label
	var progress := panel.find_child("TrainingProgress", true, false) as ProgressBar
	var units := current_scene.get_node("Units")
	var exit := current_scene.get_node("BlueBarracks/ProductionExit") as Marker3D
	await process_frame

	assert(_balance(credits) >= 500, "The player sees their starting balance")
	await _select("BlueBarracks")
	assert(infantry.is_visible_in_tree() and not infantry.disabled and not tank.is_visible_in_tree())
	await _click(infantry.get_global_rect().get_center(), MOUSE_BUTTON_LEFT)
	await _click(infantry.get_global_rect().get_center(), MOUSE_BUTTON_LEFT)
	var reserved_balance := _balance(credits)
	assert(reserved_balance >= 300 and reserved_balance < 305, "Both clicks immediately reserve their cost")

	assert(queue.text.contains("2. Infantry"), "Both squads enter the same FIFO queue")
	assert(progress.value > 0 and progress.value < progress.max_value, "Training advances its progress bar")
	assert(units.get_child_count() == 6, "Nothing spawns before training")

	for tick in range(160):
		await physics_frame
		if units.has_node("Unit16"):
			break
	var first := units.get_node("Unit16") as Node3D
	assert(first.global_position.is_equal_approx(exit.global_position), "The squad spawns at the barracks exit")

	for tick in range(165):
		await physics_frame
		if queue.text.contains("Exit blocked"):
			break
	assert(queue.text.contains("Exit blocked"), "The next squad waits at the occupied exit")
	assert(progress.value == progress.max_value, "A blocked exit shows completed training")
	assert(units.get_child_count() == 7, "The blocked order does not place another unit")

	var camera := root.get_camera_3d()
	await _click(camera.unproject_position(first.global_position + Vector3.UP), MOUSE_BUTTON_LEFT)
	var destination := exit.global_position + Vector3(0.0, 0.0, 18.0)
	await _click(camera.unproject_position(destination), MOUSE_BUTTON_RIGHT)
	for tick in range(110):
		await physics_frame
		if units.has_node("Unit17"):
			break
	assert(first.global_position.distance_to(exit.global_position) >= 9.5, "The trained squad obeys move orders")
	var second := units.get_node("Unit17") as Node3D
	await _select("BlueBarracks")
	assert(second.global_position.is_equal_approx(exit.global_position), "The next squad spawns after the exit clears")
	assert(units.get_child_count() == 8, "Each training order spawns exactly one squad")
	assert(queue.text == "Idle", "Spawning empties the queue")
	assert(progress.value == 0, "The empty queue resets its progress bar")
	assert(_balance(credits) > reserved_balance, "The HQ keeps paying without a second training charge")


func _check_tank_production() -> void:
	var panel := current_scene.get_node("SelectionLayer/ProductionPanel") as PanelContainer
	var tank := panel.find_child("TrainTank", true, false) as Button
	var credits := current_scene.get_node("SelectionLayer/EconomyPanel").find_child("Credits", true, false) as Label
	var queue := panel.find_child("TrainingQueue", true, false) as Label
	var units := current_scene.get_node("Units")
	var exit := Vector3(-49, 0, 49)
	await process_frame

	await _select("BlueTankFactory")
	assert(tank.is_visible_in_tree() and not tank.disabled)
	await _click(tank.get_global_rect().get_center(), MOUSE_BUTTON_LEFT)
	assert(_balance(credits) < 5, "The factory reserves the entire tank cost")
	assert(queue.text.begins_with("1. Tank ·"), "The tank enters the factory queue")
	assert(units.get_child_count() == 6, "The tank trains before spawning")
	for tick in range(400):
		await physics_frame
		if units.has_node("Unit16"):
			break
	var trained := units.get_node("Unit16") as Node3D
	assert(trained.global_position.is_equal_approx(exit), "The tank spawns at the factory exit")
	assert(queue.text == "Idle", "The factory order completes")
	assert(_balance(credits) >= 100, "The HQ pays while the tank trains without charging again")


func _select(name: String) -> void:
	var building := current_scene.get_node(name) as Node3D
	await _click(root.get_camera_3d().unproject_position(building.global_position + Vector3.UP * 2), MOUSE_BUTTON_LEFT)

func _balance(label: Label) -> int:
	return int(label.text.get_slice(" ", 0))


func _click(point: Vector2, button: MouseButton) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	_send(motion)
	_mouse_button(point, button, true)
	await process_frame
	_mouse_button(point, button, false)
	for tick in range(4):
		await physics_frame


func _mouse_button(point: Vector2, button: MouseButton, pressed: bool) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = button
	event.position = point
	event.global_position = point
	event.pressed = pressed
	if pressed:
		event.button_mask = MOUSE_BUTTON_MASK_LEFT if button == MOUSE_BUTTON_LEFT else MOUSE_BUTTON_MASK_RIGHT
	_send(event)


func _send(event: InputEvent) -> void:
	Input.parse_input_event(event)
	Input.flush_buffered_events()
