extends SceneTree

const BATTLEFIELD := "res://Scenes/Battlefield.tscn"


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	assert(change_scene_to_file(BATTLEFIELD) == OK)
	await scene_changed
	root.size = Vector2i(960, 540)
	var region := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	NavigationServer3D.map_set_use_async_iterations(region.get_navigation_map(), false)
	for tick in range(60):
		await physics_frame
		if NavigationServer3D.map_get_iteration_id(region.get_navigation_map()) > 0:
			break
	assert(NavigationServer3D.map_get_iteration_id(region.get_navigation_map()) > 0)

	var audio := current_scene.get_node("BattlefieldAudio")
	var ambience := audio.get_node("DepotAmbience") as AudioStreamPlayer
	var listener := audio.get_node("TacticalListener") as AudioListener3D
	var stream := ambience.stream as AudioStreamWAV
	assert(listener.is_current() and is_equal_approx(listener.global_position.y, 8.0),
		"The audio listener is near ground instead of at the orthographic camera altitude")
	assert(ambience.playing and stream.loop_mode == AudioStreamWAV.LOOP_FORWARD
		and stream.data.size() == stream.loop_end * 2, "The depot starts a complete looping PCM stream")
	assert(AudioServer.get_bus_effect(0, 0) is AudioEffectHardLimiter, "The master mix has a limiter")

	var menu := current_scene.get_node("MatchMenuLayer/MatchMenu")
	var effects := menu.find_child("EffectsVolume", true, false) as HSlider
	var ambience_level := menu.find_child("AmbienceVolume", true, false) as HSlider
	var save := menu.find_child("SaveButton", true, false) as Button
	var load_save := menu.find_child("LoadButton", true, false) as Button
	await _escape()
	assert(paused and ambience.stream_paused and effects.is_visible_in_tree(), "Pause suspends the soundtrack")
	assert(Rect2(Vector2.ZERO, Vector2(root.size)).encloses(effects.get_global_rect()),
		"Audio controls fit the small viewport")
	var initial_gain := ambience.volume_db
	ambience_level.value = 0
	assert(ambience.volume_db < initial_gain - 70.0)
	ambience_level.value = 100
	assert(is_equal_approx(ambience.volume_db, initial_gain))
	save.pressed.emit()
	assert(not load_save.disabled, "Saving enables load")
	await _escape()
	assert(not paused and not ambience.stream_paused, "The ambience resumes with the match")

	root.size = Vector2i(1280, 720)
	await process_frame
	var camera := root.get_camera_3d()
	var tank := current_scene.get_node("Units/Unit3") as Node3D
	var firing_position := Vector3(24, 0, -3)
	await _click(camera.unproject_position(tank.global_position + Vector3.UP), MOUSE_BUTTON_LEFT)
	await _click(camera.unproject_position(firing_position), MOUSE_BUTTON_RIGHT)

	var cues := {}
	var enemy_visible := false
	var ordered_attack := false
	for tick in range(650):
		await physics_frame
		for child in audio.get_children():
			var voice := child as AudioStreamPlayer3D
			if voice == null or voice.stream == null:
				continue
			cues[voice.stream.resource_name] = true
			if voice.stream.resource_name == "Cannon":
				var report := voice.stream as AudioStreamWAV
				assert(report.mix_rate == 48000 and report.get_length() >= 1.15,
					"The cannon loads the high-resolution report with a long reflection tail")
				assert(voice.volume_db >= -5.0, "The cannon is mixed above the impact")
		for unit_id in [4, 5, 6]:
			var orange := current_scene.get_node_or_null("Units/Unit%d" % unit_id) as Node3D
			enemy_visible = enemy_visible or (orange != null and orange.visible)
		if not ordered_attack and tank.global_position.distance_to(firing_position) < 0.08:
			var target := current_scene.get_node_or_null("Units/Unit4") as Node3D
			if target != null:
				await _click(camera.unproject_position(target.global_position + Vector3.UP), MOUSE_BUTTON_RIGHT)
			ordered_attack = true
		if cues.has("Cannon") and cues.has("ShellImpact"):
			break
		if not enemy_visible:
			assert(cues.is_empty(), "Unseen opponents emit no combat voices")
	assert(enemy_visible and cues.has("Cannon") and cues.has("ShellImpact"),
		"Expected visible combat audio, got %s at tank position %s" % [cues, tank.global_position])

	await _escape()
	effects.value = 0
	await process_frame
	load_save.pressed.emit()
	assert(paused and ambience.stream_paused and effects.value == 0, "Load leaves audio settings and pause intact")
	for child in audio.get_children():
		var voice := child as AudioStreamPlayer3D
		assert(voice == null or voice.stream == null, "Loading removes all cues from the old timeline")
	await _escape()
	assert(not ambience.stream_paused)

	# Restart twice via the same pause-menu action available to the player.
	for _cycle in range(2):
		await _escape()
		var restart := current_scene.find_child("RestartButton", true, false) as Button
		restart.pressed.emit()
		await scene_changed
		await process_frame
		assert(not paused and not is_instance_valid(audio), "Restart frees the previous audio scene")
		audio = current_scene.get_node("BattlefieldAudio")
		ambience = audio.get_node("DepotAmbience") as AudioStreamPlayer
		assert(ambience.playing and not ambience.stream_paused, "The new match starts its own ambience")
		for child in audio.get_children():
			var voice := child as AudioStreamPlayer3D
			assert(voice == null or voice.stream == null, "The new match has no old positional streams")

	print("Battlefield audio smoke checks passed.")
	quit()


func _escape() -> void:
	var key := InputEventKey.new()
	key.keycode = KEY_ESCAPE
	key.pressed = true
	_send(key)
	await process_frame
	key = InputEventKey.new()
	key.keycode = KEY_ESCAPE
	_send(key)
	await process_frame


func _click(point: Vector2, button: MouseButton) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	_send(motion)
	for pressed: bool in [true, false]:
		var mouse := InputEventMouseButton.new()
		mouse.position = point
		mouse.global_position = point
		mouse.button_index = button
		mouse.pressed = pressed
		if pressed:
			mouse.button_mask = MOUSE_BUTTON_MASK_LEFT if button == MOUSE_BUTTON_LEFT else MOUSE_BUTTON_MASK_RIGHT
		_send(mouse)
		await process_frame


func _send(event: InputEvent) -> void:
	Input.parse_input_event(event)
	Input.flush_buffered_events()
