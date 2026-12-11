extends SceneTree

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	assert(change_scene_to_file("res://Scenes/Battlefield.tscn") == OK)
	await scene_changed
	var infantry: Dictionary = current_scene.call("ReproduceDirectionalStall", false)
	var trucks: Dictionary = current_scene.call("ReproduceDirectionalStall", true)
	var supply: Dictionary = current_scene.call("ExercisePassageDeliveries")
	print("Issue #60 infantry: ", infantry)
	print("Issue #60 trucks: ", trucks)
	print("Issue #60 deliveries: ", supply)
	assert(infantry.width == 2.5 and trucks.width > 4.79)
	assert(infantry.completed == 20 and trucks.completed == 20 and infantry.ticks <= 1400 and trucks.ticks <= 1400)
	assert(infantry.minimum_separation >= 1.7 and trucks.minimum_separation >= 3.0)
	assert(infantry.restored and trucks.restored and infantry.switches > 0 and trucks.switches > 0)
	assert(supply.restored and supply.switches > 0 and supply.minimum_separation >= 3.0)
	assert(supply.delivered_blue == 300 and supply.delivered_orange == 300 and supply.delivery_actors == 4)
	assert(supply.remaining == 0 and supply.lost == 0)
	var orders: Dictionary = current_scene.call("ExercisePassageCancellation", false)
	var death: Dictionary = current_scene.call("ExercisePassageCancellation", true)
	print("Passage stop and replacement: ", orders)
	print("Passage destruction: ", death)
	assert(orders.ordered_stop and orders.new_endpoint and orders.completed == 19 and orders.restored)
	assert(death.death_in_passage and death.completed == 19 and death.restored)
	var approach: Dictionary = current_scene.call("ExerciseFiringPosition")
	print("Godot rectangle firing approach: ", approach)
	assert(approach.shot and approach.clear_los and approach.paths > 0)
	print("Narrow passage reproduction completed.")
	quit()
