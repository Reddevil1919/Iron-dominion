extends SceneTree

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	assert(change_scene_to_file("res://Scenes/Battlefield.tscn") == OK)
	await scene_changed
	var region := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	NavigationServer3D.map_set_use_async_iterations(region.get_navigation_map(), false)
	for tick in range(18000):
		await physics_frame
		if paused:
			break
	var outcome: int = current_scene.call("GetValidationOutcome")
	var tick: int = current_scene.call("GetValidationTick")
	var rejected: String = current_scene.call("GetValidationRejections")
	var menu := current_scene.get_node("MatchMenuLayer/MatchMenu")
	var title := menu.find_child("MatchTitle", true, false) as Label
	var summary := title.text if paused else "Timed out"
	print("Fresh Desert Supply duel: ", summary, " at tick ", tick, "; rejections: ", rejected)
	assert(tick > 0 and outcome != 0 and paused and title.text in ["Victory", "Defeat", "Draw"],
		"The fresh match must reach a result before the 18,000-tick limit")
	print("Fresh economy match validation completed.")
	quit()
