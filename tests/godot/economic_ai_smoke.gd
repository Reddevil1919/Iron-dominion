extends SceneTree

func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	assert(change_scene_to_file("res://Scenes/Battlefield.tscn") == OK)
	await scene_changed
	var map := (current_scene.get_node("NavigationRegion") as NavigationRegion3D).get_navigation_map()
	NavigationServer3D.map_set_use_async_iterations(map, false)
	for _tick in range(2750):
		await physics_frame
	var menu := current_scene.get_node("MatchMenuLayer/MatchMenu")
	(menu.find_child("PauseButton", true, false) as Button).pressed.emit()
	(menu.find_child("SaveButton", true, false) as Button).pressed.emit()
	var save: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("user://match-desert_supply-economy.json"))
	var state: Dictionary = save.state.session.simulation
	var facilities := {}
	for building in state.buildings:
		if building.placement != null and building.placement.owner == 2:
			facilities[int(building.placement.kind)] = true
	var improved_army := false
	var truck := false
	for unit in state.units:
		if unit.owner == 2:
			improved_army = improved_army or (unit.id > 17 and unit.kind in [0.0, 1.0, 4.0, 5.0])
			truck = truck or unit.kind == 6
	var income := 0
	for ledger in state.logistics.ledgers:
		if ledger.player == 2:
			income = int(ledger.delivered)
	assert(facilities.has(5) and facilities.has(6) and facilities.has(1),
		"The opponent completed a depot, power plant and barracks using its own builder")
	assert(truck and income >= 100 and improved_army, "The opponent funds logistics and produces military units")
	print("Economic AI smoke checks passed.")
	quit()
