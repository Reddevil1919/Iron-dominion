extends SceneTree

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	assert(change_scene_to_file("res://Scenes/Battlefield.tscn") == OK)
	await scene_changed
	var infantry: Dictionary = current_scene.call("ReproduceDirectionalStall", false)
	var trucks: Dictionary = current_scene.call("ReproduceDirectionalStall", true)
	print("Issue #60 infantry: ", infantry)
	print("Issue #60 trucks: ", trucks)
	assert(infantry.width == 2.5 and trucks.width > 4.79)
	assert(infantry.ticks <= 1400 and trucks.ticks <= 1400)
	assert(infantry.restored and trucks.restored, "Positions replay identically after restoring during a replan")
	print("Narrow passage reproduction completed.")
	quit()
