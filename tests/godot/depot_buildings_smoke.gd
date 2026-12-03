extends SceneTree

const SAVE := "user://match-save.json"
const BUILDINGS := [
	[1500, Vector3(-47, 0, -39)],
	[700, Vector3(-17, 0, -7)],
	[1000, Vector3(-26, 0, 42)],
	[900, Vector3(-19, 0, -43)],
	[750, Vector3(-46, 0, 5)],
]

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	assert(change_scene_to_file("res://Scenes/Battlefield.tscn") == OK)
	await scene_changed
	for tick in range(8):
		await physics_frame

	for faction in ["Blue", "Orange"]:
		var hq := current_scene.get_node(faction + "HQ") as Node3D
		var barracks := current_scene.get_node(faction + "Barracks") as Node3D
		var factory := current_scene.get_node(faction + "TankFactory") as Node3D
		_check_footprint(hq)
		_check_footprint(barracks)
		_check_footprint(factory)
		assert(not hq.get_node("ProductionApron").visible, "New HQs have no production markings")
		var spawn_point: Vector3 = barracks.get_node("ProductionExit").global_position
		assert(barracks.get_node("ProductionApron").global_position.is_equal_approx(spawn_point))
		_check_ground_exit(factory, 0 if faction == "Blue" else 2)

	var pause := InputEventKey.new()
	pause.keycode = KEY_ESCAPE
	pause.pressed = true
	Input.parse_input_event(pause)
	Input.flush_buffered_events()
	await process_frame
	var menu := current_scene.get_node("MatchMenuLayer/MatchMenu")
	menu.find_child("SaveButton", true, false).pressed.emit()
	var checkpoint: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(SAVE))
	for turns in range(4):
		var fixture := checkpoint.duplicate(true)
		var buildings: Array = fixture.state.session.simulation.buildings
		for kind in range(BUILDINGS.size()):
			var spec: Array = BUILDINGS[kind]
			var point: Vector3 = spec[1]
			buildings.append({"id": 16 + kind, "hitPoints": spec[0], "queue": [],
				"placement": {"owner": 1, "kind": kind, "position": {"x": point.x, "z": point.z},
					"quarterTurns": turns}})
		var file := FileAccess.open(SAVE, FileAccess.WRITE)
		file.store_string(JSON.stringify(_integers(fixture), "", true, true))
		file.close()
		menu.find_child("LoadButton", true, false).pressed.emit()
		assert(menu.find_child("MatchDetail", true, false).text == "Saved match loaded.")
		for kind in range(BUILDINGS.size()):
			var building := current_scene.get_node("Building%d" % (16 + kind)) as Node3D
			_check_footprint(building)
			match kind:
				1, 2: _check_ground_exit(building, turns)
				3: _check_helipad(building, turns)
				_: assert(not building.has_node("ProductionApron"))
	print("Depot building art smoke checks passed.")
	quit()

func _check_footprint(building: Node3D) -> void:
	var mesh := building.get_node("Base") as MeshInstance3D
	var bounds := mesh.transform * mesh.get_aabb()
	var collision := building.get_node("Collision") as CollisionShape3D
	var half_size := (collision.shape as BoxShape3D).size * 0.5
	assert(bounds.position.x >= -half_size.x - 0.001 and bounds.end.x <= half_size.x + 0.001)
	assert(bounds.position.z >= -half_size.z - 0.001 and bounds.end.z <= half_size.z + 0.001)
	assert(mesh.mesh.get_surface_count() == 1, "The depot kit batches each building into a single surface")
	var foundation := building.get_node("GroundFoundation") as MeshInstance3D
	var fog := current_scene.get_node("FogOfWar") as MeshInstance3D
	assert(foundation.mesh is PlaneMesh and foundation.global_position.y < fog.global_position.y)
	assert(foundation.cast_shadow == GeometryInstance3D.SHADOW_CASTING_SETTING_OFF,
		"Ground finishes stay decorative and underneath the fog")

func _check_ground_exit(building: Node3D, turns: int) -> void:
	var collision := building.get_node("Collision") as CollisionShape3D
	var depth := (collision.shape as BoxShape3D).size.z
	var direction: Vector3 = [Vector3.BACK, Vector3.RIGHT, Vector3.FORWARD, Vector3.LEFT][turns]
	var expected := building.global_position + direction * (depth / 2 + 5)
	var apron := building.get_node("ProductionApron") as MeshInstance3D
	assert(apron.global_position.is_equal_approx(expected), "The apron endpoint matches the unit spawn")
	var access := apron.get_node("GroundAccess") as MeshInstance3D
	var direction_to_exit := (expected - building.global_position).normalized()
	assert((expected - access.global_position).dot(direction_to_exit) > 0 and access.position.y < 0.08,
		"The asphalt lane leads to the spawn below the fog plane")
	assert(apron.get_aabb().has_point(Vector3(0, 0.05, 0)))

func _check_helipad(building: Node3D, turns: int) -> void:
	var mesh := building.get_node("Base") as MeshInstance3D
	var vertices: PackedVector3Array = mesh.mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
	var crossbar: Array[Vector3] = []
	for vertex in vertices:
		# The horizontal stroke of the H has its top at 0.329 m.
		if is_equal_approx(vertex.y, 0.329):
			crossbar.append(mesh.to_global(vertex))
	assert(not crossbar.is_empty())
	var actual := Vector3.ZERO
	for vertex in crossbar:
		actual += vertex
	actual /= crossbar.size()
	actual.y = building.global_position.y
	var direction: Vector3 = [Vector3.RIGHT, Vector3.FORWARD, Vector3.LEFT, Vector3.BACK][turns]
	assert(actual.is_equal_approx(building.global_position + direction * 2), "The painted H marks the aircraft spawn")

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
