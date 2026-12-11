extends SceneTree

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	assert(change_scene_to_file("res://Scenes/Battlefield.tscn") == OK)
	await scene_changed
	await physics_frame
	var field := current_scene
	var stats: Dictionary = field.call("ValidateGraphicsAssets")
	assert(stats.fallback)
	assert(field.call("ValidateDesertKit"), "The seven meshes fit the original footprints, and scenery adds no colliders")
	assert(stats.tank_close >= 8000 and stats.tank_close <= 15000)
	assert(stats.tank_mid < stats.tank_close and stats.tank_far < stats.tank_mid)
	assert(stats.rifle_far < stats.rifle_close and stats.hq_far < stats.hq_close)
	var camera := root.get_camera_3d()
	camera.size = 20
	field.call("RefreshGraphicsFixture")
	assert(field.call("GetGraphicsDiagnostics").lod == 0)
	var rifle := field.find_child("InfantrySkin", true, false)
	assert(rifle != null and (rifle as MeshInstance3D).skin.get_bind_count() == 64)
	var hq := field.get_node("BlueHQ/Base") as MeshInstance3D
	var local_bounds := hq.get_aabb()
	var collider := field.get_node("BlueHQ/Collision") as CollisionShape3D
	var footprint := (collider.shape as BoxShape3D).size
	assert(local_bounds.size.x <= footprint.z and local_bounds.size.z <= footprint.x)
	camera.size = 200
	field.call("RefreshGraphicsFixture")
	assert(field.call("GetGraphicsDiagnostics").lod == 2)
	assert(hq.get_aabb().size.y <= footprint.y)
	var menu := field.get_node("MatchMenuLayer/MatchMenu")
	(menu.find_child("PauseButton", true, false) as Button).pressed.emit()
	var preset := menu.find_child("GraphicsPreset", true, false) as OptionButton
	assert(preset != null and preset.item_count == 3)
	preset.select(0)
	preset.item_selected.emit(0)
	assert(field.call("GetGraphicsDiagnostics").preset == "Low")
	var preferences := ConfigFile.new()
	assert(preferences.load("user://graphics.cfg") == OK and preferences.get_value("graphics", "preset") == 0)
	assert(menu.find_child("InterfaceScale", true, false) != null)
	(menu.find_child("RestartButton", true, false) as Button).pressed.emit()
	await scene_changed
	assert(current_scene.call("GetGraphicsDiagnostics").preset == "Low")
	assert(current_scene.call("GetGraphicsDiagnostics").active_effects == 0)
	print("Graphics mesh metrics: ", JSON.stringify(stats))
	print("Graphics foundation smoke passed.")
	quit()
