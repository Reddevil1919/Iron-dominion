extends SceneTree

func _initialize() -> void:
	call_deferred("review")

func review() -> void:
	var scene := load("res://tank.glb") as PackedScene
	if not scene:
		quit(1)
		return
	var tank := scene.instantiate() as Node3D
	root.add_child(tank)
	var turret := tank.find_child("Socket_Turret", true, false) as Node3D
	var gun := tank.find_child("GunPivot", true, false) as Node3D
	var muzzle := tank.find_child("Socket_CannonMuzzle", true, false) as Node3D
	var secondary := tank.find_child("Socket_SecondaryMuzzle", true, false) as Node3D
	if not turret or not gun or not muzzle or not secondary or gun.get_parent() != turret \
			or secondary.get_parent() != turret or muzzle.get_parent() != gun \
			or muzzle.global_position.distance_to(Vector3(0, 1.81, -3.82)) > 0.01:
		printerr("Invalid pivot or muzzle transform")
		quit(1)
		return
	var meshes := tank.find_children("*", "MeshInstance3D", true, false)
	var triangles := 0
	var materials := {}
	var bounds := AABB()
	var first := true
	for node: MeshInstance3D in meshes:
		var box := node.global_transform * node.get_aabb()
		bounds = box if first else bounds.merge(box)
		first = false
		triangles += node.mesh.get_faces().size() / 3
		for i in node.mesh.get_surface_count():
			var material := node.mesh.surface_get_material(i)
			if material:
				materials[material.resource_name] = true
	print("Review meshes=", meshes.size(), " triangles=", triangles, " bounds=", bounds, " finishes=", materials.keys())
	if triangles < 1000 or bounds.size.x < 3 or bounds.size.x > 4 or bounds.size.z > 8 \
			or bounds.size.z < 6 or abs(bounds.position.y) > 0.05 or bounds.size.y > 3.5 \
			or not materials.has_all(["Rubber", "Track", "Paint", "Identification", "Optics", "Steel", "Canvas", "BareMetal"]):
		printerr("Unexpected vehicle scale or missing finish")
		quit(1)
		return
	turret.rotation.y = 0.18
	gun.rotation.x = 0.055
	if muzzle.global_position.y < 1.9 or muzzle.global_position.x > -0.4:
		printerr("Muzzle did not follow turret and gun")
		quit(1)
		return
	if DisplayServer.get_name() == "headless":
		quit(0)
		return
	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-44, -38, 0)
	sun.shadow_enabled = true
	sun.light_energy = 0.63
	sun.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL
	sun.directional_shadow_max_distance = 26
	sun.shadow_bias = 0.035
	root.add_child(sun)
	var floor_mesh := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(120, 120)
	floor_mesh.mesh = plane
	var sand := StandardMaterial3D.new()
	sand.albedo_color = Color("756758")
	floor_mesh.material_override = sand
	root.add_child(floor_mesh)
	var camera := Camera3D.new()
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.environment = Environment.new()
	camera.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	camera.environment.ambient_light_color = Color("d4e0ec")
	camera.environment.ambient_light_energy = 0.42
	root.add_child(camera)
	root.msaa_3d = Viewport.MSAA_4X
	for shot in ["front", "rear", "tactical"]:
		camera.size = 32 if shot == "tactical" else 5.3
		camera.position = {"front": Vector3(8, 5, -9), "rear": Vector3(-9, 6, 8),
			"tactical": Vector3(6, 12, -7)}[shot]
		camera.look_at(Vector3(0, 1.24, -0.4))
		await RenderingServer.frame_post_draw
		if root.get_texture().get_image().save_png("res://" + shot + ".png") != OK:
			quit(1)
			return
	print("Rendered three review cameras")
	quit(0)
