extends SceneTree

const BATTLEFIELD := "res://Scenes/Battlefield.tscn"


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var load_result := change_scene_to_file(BATTLEFIELD)
	assert(load_result == OK, "Battlefield loads")
	await scene_changed
	root.size = Vector2i(1280, 720)

	var rig := current_scene.get_node("CameraRig") as Node3D
	var camera := rig.get_node("OverviewCamera") as Camera3D
	assert(camera.is_current(), "The RTS camera is active")
	assert(is_equal_approx(camera.size, 136.0), "The scene starts at the overview zoom")

	var start := rig.global_position
	var right := camera.global_basis.x
	var forward := -camera.global_basis.z
	forward.y = 0.0
	forward = forward.normalized()

	await _hold_key(KEY_D, true, 12)
	assert((rig.global_position - start).dot(right) > 1.0, "The right movement follows the view")
	var moved_right := rig.global_position
	await _hold_key(KEY_W, true, 12)
	assert((rig.global_position - moved_right).dot(forward) > 1.0, "The up movement follows the view")

	await _hold_key(KEY_RIGHT, false, 180)
	assert(rig.global_position.is_equal_approx(Vector3(64.0, 0.0, -64.0)),
		"Right pan stops at both terrain edges")
	await _hold_key(KEY_LEFT, false, 180)
	assert(rig.global_position.is_equal_approx(Vector3(-64.0, 0.0, 64.0)),
		"Left pan stops at both terrain edges")

	var focus := rig.global_position
	var tilt := camera.global_basis
	_scroll(MOUSE_BUTTON_WHEEL_UP)
	assert(camera.size < 136.0 and camera.size > 32.0, "A single wheel step zooms in")
	for i in range(30):
		_scroll(MOUSE_BUTTON_WHEEL_UP)
	assert(is_equal_approx(camera.size, 32.0), "Zoom stops at the close limit")

	_scroll(MOUSE_BUTTON_WHEEL_DOWN)
	assert(camera.size > 32.0 and camera.size < 136.0, "A single reverse wheel step zooms out")
	for i in range(30):
		_scroll(MOUSE_BUTTON_WHEEL_DOWN)
	assert(is_equal_approx(camera.size, 136.0), "Zoom stops at the overview limit")
	assert(rig.global_position.is_equal_approx(focus), "Zoom preserves the ground focus")
	assert(camera.global_basis.is_equal_approx(tilt), "Zoom preserves the camera angle")

	assert(await _verify_right_drag(rig, camera), "Right clicks and drags are distinct")
	print("RTS camera smoke checks passed.")
	quit()


func _verify_right_drag(rig: Node3D, camera: Camera3D) -> bool:
	rig.global_position = Vector3.ZERO
	camera.size = 80
	var squad := current_scene.get_node("Units/Unit1") as Node3D
	var origin := squad.global_position
	await process_frame
	var point := camera.unproject_position(origin + Vector3.UP)
	_mouse_motion(point, 0)
	_mouse_button(point, MOUSE_BUTTON_LEFT, true)
	await process_frame
	_mouse_button(point, MOUSE_BUTTON_LEFT, false)
	for tick in range(3):
		await physics_frame
	assert(squad.get_node("SelectionRing").visible)
	var start := camera.unproject_position(Vector3(-10, 0, 15))
	var end := start + Vector2(85, -39)
	var ground := Plane(Vector3.UP, 0)
	var anchor: Vector3 = ground.intersects_ray(camera.project_ray_origin(start), camera.project_ray_normal(start))
	_mouse_motion(start, 0)
	_mouse_button(start, MOUSE_BUTTON_RIGHT, true)
	for tick in range(4):
		await physics_frame
	assert(squad.global_position.is_equal_approx(origin), "A held right button has not issued an order")
	_mouse_motion(end)
	var dragged := rig.global_position
	assert(dragged.length() > 1, "Right drag moves the camera")
	var followed: Vector3 = ground.intersects_ray(camera.project_ray_origin(end), camera.project_ray_normal(end))
	assert(anchor.distance_to(followed) < 0.05, "The initial ground point follows the pointer")
	_mouse_button(end, MOUSE_BUTTON_RIGHT, false)
	for tick in range(4):
		await physics_frame
	assert(squad.global_position.is_equal_approx(origin), "Releasing a drag does not move the selected squad")
	assert(rig.global_position.is_equal_approx(dragged) and squad.get_node("SelectionRing").visible)

	var destination := camera.unproject_position(origin + Vector3(0, 0, -5))
	_mouse_motion(destination, 0)
	_mouse_button(destination, MOUSE_BUTTON_RIGHT, true)
	_mouse_motion(destination + Vector2(2, 0))
	_mouse_button(destination + Vector2(2, 0), MOUSE_BUTTON_RIGHT, false)
	for tick in range(10):
		await physics_frame
	assert(squad.global_position.distance_to(origin) > 0.2, "A click with slight pointer jitter still gives an order")
	assert(rig.global_position.is_equal_approx(dragged))
	return true


func _mouse_button(point: Vector2, button: MouseButton, pressed: bool) -> void:
	var event := InputEventMouseButton.new()
	event.position = point
	event.global_position = point
	event.button_index = button
	event.pressed = pressed
	if pressed:
		event.button_mask = MOUSE_BUTTON_MASK_LEFT if button == MOUSE_BUTTON_LEFT else MOUSE_BUTTON_MASK_RIGHT
	Input.parse_input_event(event)
	Input.flush_buffered_events()


func _mouse_motion(point: Vector2, mask := MOUSE_BUTTON_MASK_RIGHT) -> void:
	var event := InputEventMouseMotion.new()
	event.position = point
	event.global_position = point
	event.button_mask = mask
	Input.parse_input_event(event)
	Input.flush_buffered_events()


func _hold_key(code: Key, physical: bool, frames: int) -> void:
	_key(code, physical, true)
	for i in range(frames):
		await process_frame
	_key(code, physical, false)


func _key(code: Key, physical: bool, pressed: bool) -> void:
	var event := InputEventKey.new()
	if physical:
		event.physical_keycode = code
	else:
		event.keycode = code
	event.pressed = pressed
	Input.parse_input_event(event)
	Input.flush_buffered_events()


func _scroll(button: MouseButton) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = button
	event.pressed = true
	event.factor = 1.0
	Input.parse_input_event(event)
	Input.flush_buffered_events()
