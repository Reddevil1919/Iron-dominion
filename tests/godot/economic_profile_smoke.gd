extends SceneTree

const MAP := "res://Scenes/Battlefield.tscn"
const SLOT := "user://match-desert_supply-economy.json"
const DEPOT := Vector3(-92, 0, 73)
const PLANT := Vector3(-102, 0, 22)


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	assert(not FileAccess.file_exists(SLOT))
	assert(change_scene_to_file(MAP) == OK)
	await scene_changed
	root.size = Vector2i(1280, 720)
	var region := current_scene.get_node("NavigationRegion") as NavigationRegion3D
	NavigationServer3D.map_set_use_async_iterations(region.get_navigation_map(), false)
	await _ticks(12)
	var hud := current_scene.get_node("SelectionLayer")
	var economy := hud.find_child("EconomicReadout", true, false) as Label
	assert(current_scene.get_node("Sectors").get_child_count() == 5)
	assert(current_scene.get_node("Units").get_child_count() == 4)
	assert(current_scene.get_node("Stock_western_cache").visible)
	assert(not current_scene.get_node("Stock_eastern_cache").visible)

	await _build("SupplyCenter", DEPOT)
	await _ticks(135)
	var building_work := _save()
	assert(building_work.schemaVersion == 11)
	var site: Dictionary = building_work.state.session.simulation.constructionSites[0]
	assert(int(site.builder) == 2 and site.remainingTicks > 0)
	_menu("ResumeButton")
	await _ticks(375)
	assert(current_scene.has_node("Building18"), "The bulldozer completed the supply center")

	await _train("Building18", "TrainSupplyTruck")
	await _ticks(40)
	var brownout := _save()
	var remaining: int = int(_building(brownout, 18).queue[0].remainingTicks)
	assert(remaining >= 276 and remaining <= 280, "Brownout must advance at half speed")
	assert(economy.text.contains("LOW"))
	_menu("ResumeButton")

	await _build("PowerPlant", PLANT)
	await _ticks(555)
	assert(current_scene.has_node("Building19"), "The plant was completed")
	assert(economy.text.contains("Power 100/10") and not economy.text.contains("LOW"))

	var built := _save()
	var truck := _id_of(built, 6)
	assert(truck > 0 and int(_building(built, 18).queue.size()) == 0, "Training finished after building power")
	_menu("ResumeButton")
	await _select_actor(_unit(truck))
	await _click(root.get_camera_3d().unproject_position(Vector3(-66, 1, 78)), MOUSE_BUTTON_RIGHT)
	var loaded := false
	for _t in range(230):
		await physics_frame
		if _unit(truck).get_node("Cargo").text == "100":
			loaded = true
			break
	assert(loaded, "A real stockpile command loads a truck")
	await _ticks(4)
	var flight := _save()
	assert(_truck(flight, truck).cargo == 100)
	_menu("LoadButton")
	assert(paused)
	_menu("ResumeButton")
	await _ticks(495)
	var cycles := _save()
	assert(_ledger(cycles, 1).delivered >= 200, "Automated truck delivered multiple times after reloading")
	_conservation(cycles)
	# Train a second truck, then stage the final 120 credits of the western reserve.
	_menu("ResumeButton")
	await _train("Building18", "TrainSupplyTruck")
	await _ticks(375)
	var traffic := _save()
	var trucks: Array = traffic.state.session.simulation.logistics.trucks
	assert(trucks.size() == 2, "One depot produces two trucks through its queue")
	var west := _stock(traffic, "western_cache")
	for index in range(trucks.size()):
		var state: Dictionary = trucks[index]
		if int(state.reserved) > 0:
			var held := _stock(traffic, state.source)
			held.available += state.reserved
			held.reserved -= state.reserved
		_ledger(traffic, 1).lost += state.cargo
		var id := int(state.truck)
		trucks[index] = {"truck": id, "assignment": null, "phase": 0}
		var actor := _saved_unit(traffic, id)
		actor.route = null
		actor.position = {"x": -74 - index * 5, "z": 84 + index * 5}
	traffic.state.session.simulation.movement.traveling = []
	_ledger(traffic, 1).lost += west.available - 120
	west.available = 120
	for discovery in traffic.state.session.simulation.logistics.discovery:
		if discovery.player == 1 and not discovery.nodes.has("south_cache"):
			discovery.nodes.append("south_cache")
	var prior := int(_ledger(traffic, 1).delivered)
	_load(traffic)
	_menu("ResumeButton")
	for state in trucks:
		await _select_actor(_unit(int(state.truck)))
		await _click(root.get_camera_3d().unproject_position(Vector3(-66, 1, 78)), MOUSE_BUTTON_RIGHT)
	await _ticks(880)
	var depleted := _save()
	assert(_stock(depleted, "western_cache").available == 0 and _stock(depleted, "western_cache").reserved == 0,
		"Two concurrent trucks deplete the finite reserve")
	assert(_ledger(depleted, 1).delivered >= prior + 120, "Both queued trucks complete their western deliveries")
	assert(_truck(depleted, int(trucks[0].truck)).source == "south_cache"
		or _truck(depleted, int(trucks[1].truck)).source == "south_cache"
		or _stock(depleted, "south_cache").available < 5000, "A depleted reserve redirects an active truck")
	_conservation(depleted)

	# A staged enemy uses an ordinary weapon shot. The truck already withdrew its cargo.
	var casualty := flight.duplicate(true)
	var casualty_unit := _saved_unit(casualty, truck)
	casualty_unit.hitPoints = 1
	var at: Dictionary = casualty_unit.position
	var extra := _next_id(casualty)
	_add_tank(casualty, extra, 2, Vector3(at.x + 8, 0, at.z), truck)
	_load(casualty)
	_menu("ResumeButton")
	await _ticks(8)
	var loss := _save()
	assert(_unit(truck) == null and _ledger(loss, 1).lost == 100, "Destroyed loaded truck loses the cargo")
	_conservation(loss)

	# Provide a second completed depot, destroy the original, then let the truck route again.
	var reroute := flight.duplicate(true)
	var alternate := _next_id(reroute)
	_add_depot(reroute, alternate)
	_building(reroute, 18).hitPoints = 1
	_add_tank(reroute, alternate + 1, 2, DEPOT + Vector3(-13, 0, 0), 18)
	_load(reroute)
	_menu("ResumeButton")
	await _ticks(45)
	var diverted := _save()
	assert(_building(diverted, 18).hitPoints == 0 and _truck(diverted, truck).cargo == 100,
		"Destroyed depot leaves the cargo aboard")
	assert(_truck(diverted, truck).depot == alternate, "The living alternate depot accepts the next attempt")
	_conservation(diverted)

	var interrupted := building_work.duplicate(true)
	_saved_unit(interrupted, 2).hitPoints = 1
	var builder_point: Dictionary = _saved_unit(interrupted, 2).position
	var attacker := _next_id(interrupted)
	_add_tank(interrupted, attacker, 2, Vector3(builder_point.x + 8, 0, builder_point.z), 2)
	_load(interrupted)
	_menu("ResumeButton")
	await _ticks(7)
	var paused_site := _save()
	assert(paused_site.state.session.simulation.constructionSites[0].get("builder") == null,
		"Losing the assigned builder leaves the site paused")
	_saved_unit(paused_site, attacker).position = {"x": 100, "z": 105}
	_saved_unit(paused_site, attacker).focusedTarget = null
	_load(paused_site)
	_menu("ResumeButton")
	await _train("BlueHQ", "TrainConstructionBulldozer")
	await _ticks(710)
	assert(current_scene.has_node("Building20"), "An HQ replacement completes the already-paid site")
	_menu("PauseButton")

	# Continue an economic match through the normal victory pipeline.
	var finale := cycles.duplicate(true)
	_building(finale, 8).hitPoints = 1
	_add_tank(finale, _next_id(finale), 1, Vector3(80, 0, -48), 8)
	_load(finale)
	_menu("ResumeButton")
	await _ticks(14)
	var title := current_scene.get_node("MatchMenuLayer/MatchMenu").find_child("MatchTitle", true, false) as Label
	assert(paused and title.text == "Victory", "The last HQ falls in the economic profile")
	print("Economic profile live loop passed.")
	print("Economic profile smoke checks passed.")
	quit()


func _build(kind: String, where: Vector3) -> void:
	var hud := current_scene.get_node("SelectionLayer")
	var toggle := hud.get_node("ConstructionButton") as Button
	toggle.pressed.emit()
	await process_frame
	var entry := hud.get_node("ConstructionPanel").find_child("Place" + kind, true, false) as Button
	assert(entry != null and not entry.disabled, "Construction is available for " + kind)
	entry.pressed.emit()
	await process_frame
	await _click(root.get_camera_3d().unproject_position(where))
	assert(current_scene.has_node("ConstructionSite"), "Valid builder site for " + kind)


func _train(producer: String, action: String) -> void:
	await _select_actor(current_scene.get_node(producer))
	var panel := current_scene.get_node("SelectionLayer/ProductionPanel")
	var button := panel.find_child(action, true, false) as Button
	assert(button != null and button.is_visible_in_tree() and not button.disabled, "Producer shows " + action)
	button.pressed.emit()
	await _ticks(4)


func _select_actor(actor: Node3D) -> void:
	await _click(root.get_camera_3d().unproject_position(actor.global_position + Vector3.UP))


func _building(save: Dictionary, id: int) -> Dictionary:
	for building in save.state.session.simulation.buildings:
		if building.id == id:
			return building
	return {}


func _truck(save: Dictionary, id: int) -> Dictionary:
	for truck in save.state.session.simulation.logistics.trucks:
		if truck.truck == id:
			return truck
	return {}


func _ledger(save: Dictionary, id: int) -> Dictionary:
	for ledger in save.state.session.simulation.logistics.ledgers:
		if ledger.player == id:
			return ledger
	return {}


func _id_of(save: Dictionary, kind: int) -> int:
	for unit in save.state.session.simulation.units:
		if unit.kind == kind and unit.owner == 1 and unit.hitPoints > 0:
			return int(unit.id)
	return 0


func _conservation(save: Dictionary) -> void:
	var logistics: Dictionary = save.state.session.simulation.logistics
	var sum := 0
	for node in logistics.nodes:
		sum += int(node.available) + int(node.reserved)
	for truck in logistics.trucks:
		sum += int(truck.cargo)
	for ledger in logistics.ledgers:
		sum += int(ledger.delivered) + int(ledger.lost)
	assert(sum == 25000, "All five economic stockpiles conserve resources in the saved match")


func _save() -> Dictionary:
	_menu("PauseButton")
	_menu("SaveButton")
	assert(paused and FileAccess.file_exists(SLOT))
	return JSON.parse_string(FileAccess.get_file_as_string(SLOT))
func _unit(id: int) -> Node3D:
	return current_scene.get_node_or_null("Units/Unit%d" % id) as Node3D


func _menu(name: String) -> void:
	var button := current_scene.get_node("MatchMenuLayer/MatchMenu").find_child(name, true, false) as Button
	button.pressed.emit()


func _ticks(count: int) -> void:
	for _tick in range(count):
		await physics_frame


func _click(position: Vector2, button := MOUSE_BUTTON_LEFT) -> void:
	assert(root.get_visible_rect().has_point(position), "World input must be on screen")
	var motion := InputEventMouseMotion.new()
	motion.position = position
	motion.global_position = position
	Input.parse_input_event(motion)
	for pressed in [true, false]:
		var click := InputEventMouseButton.new()
		click.position = position
		click.global_position = position
		click.button_index = button
		click.pressed = pressed
		if pressed:
			click.button_mask = MOUSE_BUTTON_MASK_LEFT if button == MOUSE_BUTTON_LEFT else MOUSE_BUTTON_MASK_RIGHT
		Input.parse_input_event(click)
		Input.flush_buffered_events()
		await process_frame
	await _ticks(3)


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


func _saved_unit(save: Dictionary, id: int) -> Dictionary:
	for unit in save.state.session.simulation.units:
		if unit.id == id:
			return unit
	return {}


func _next_id(save: Dictionary) -> int:
	var highest := 17
	for unit in save.state.session.simulation.units:
		highest = maxi(highest, int(unit.id))
	for building in save.state.session.simulation.buildings:
		highest = maxi(highest, int(building.id))
	return highest + 1


func _add_tank(save: Dictionary, id: int, owner: int, point: Vector3, target: int) -> void:
	var position := {"x": point.x, "z": point.z}
	save.state.session.simulation.units.append({
		"id": id, "owner": owner, "kind": 1, "spawnPosition": position,
		"position": position, "startingHitPoints": 600, "hitPoints": 600,
		"route": null, "focusedTarget": target, "nextShot": null
	})


func _add_depot(save: Dictionary, id: int) -> void:
	save.state.session.simulation.buildings.append({"id": id, "hitPoints": 900, "queue": [],
		"placement": {"owner": 1, "kind": 5, "position": {"x": -105, "z": 100}, "quarterTurns": 0}
	})


func _load(save: Dictionary) -> void:
	assert(paused)
	var file := FileAccess.open(SLOT, FileAccess.WRITE)
	assert(file != null)
	file.store_string(JSON.stringify(_integers(save), "", true, true))
	file.close()
	_menu("LoadButton")
	var detail := current_scene.get_node("MatchMenuLayer/MatchMenu").find_child("MatchDetail", true, false) as Label
	assert(detail != null and detail.text == "Saved match loaded.", "The staged economic checkpoint is valid")


func _stock(save: Dictionary, id: String) -> Dictionary:
	for stock in save.state.session.simulation.logistics.nodes:
		if stock.id == id:
			return stock
	return {}
