extends SceneTree

const SAVE := "user://match-desert_supply-economy.json"

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	assert(change_scene_to_file("res://Scenes/Battlefield.tscn") == OK)
	await scene_changed
	var region := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	NavigationServer3D.map_set_use_async_iterations(region.get_navigation_map(), false)
	var menu := current_scene.get_node("MatchMenuLayer/MatchMenu")
	var tested_save := false
	for tick in range(18000):
		await physics_frame
		if paused:
			break
		if tick == 1800:
			(menu.find_child("PauseButton", true, false) as Button).pressed.emit()
			(menu.find_child("SaveButton", true, false) as Button).pressed.emit()
			var before: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(SAVE))
			(menu.find_child("LoadButton", true, false) as Button).pressed.emit()
			assert((menu.find_child("MatchDetail", true, false) as Label).text == "Saved match loaded.")
			(menu.find_child("SaveButton", true, false) as Button).pressed.emit()
			var after: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(SAVE))
			assert(JSON.stringify(before.state.session) == JSON.stringify(after.state.session), "Reload changed authoritative match state")
			tested_save = true
			(menu.find_child("ResumeButton", true, false) as Button).pressed.emit()
	var report: Dictionary = JSON.parse_string(current_scene.call("GetGateReport"))
	report["SaveLoadEqual"] = tested_save
	print("G1_REPORT ", JSON.stringify(report))
	quit()
