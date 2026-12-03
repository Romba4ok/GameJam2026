extends RefCounted

# Всё, что переживает смерть, переходы и сохранение. Персонаж сюда только подключается.
signal changed

const Inventory := preload("res://systems/inventory/inventory.gd")
const Progression := preload("res://systems/progression/progression.gd")
const Investigation := preload("res://systems/investigation/investigation.gd")
const Quests := preload("res://story/quests/quests.gd")
const Endings := preload("res://story/endings/endings.gd")
const ItemDb := preload("res://systems/inventory/item_db.gd")

const ECHO_COST := 8.0
const FLAG_ABILITY := {"faceless_defeated": "unlock_stop", "asylum_anchor": "unlock_restore"}
const QUEST_ABILITY := {"q_workshop": "unlock_rewind"}

var inventory := Inventory.new()
var progression := Progression.new()
var investigation := Investigation.new()
var quests := Quests.new()

var flags := {}
var claimed_rewards := {}
var restored_objects := {}
var cycles := 0
var location := "office"
var checkpoint := "office"
var player: Node = null
var dead := false

func has_flag(flag: String) -> bool:
	return flags.get(flag, false)

func set_flag(flag: String) -> void:
	if has_flag(flag):
		return
	flags[flag] = true
	if FLAG_ABILITY.has(flag):
		progression.grant(FLAG_ABILITY[flag], player)
	for quest in quests.refresh(flags):
		if int(quest["reward"]) > 0:
			inventory.add("fragment", int(quest["reward"]))
		if QUEST_ABILITY.has(quest["id"]):
			progression.grant(QUEST_ABILITY[quest["id"]], player)
	changed.emit()

func give_item(id: String, flag: String = "") -> bool:
	var added := inventory.add(id)
	if flag != "":
		set_flag(flag)
	changed.emit()
	return added

func claim(reward_id: String) -> bool:
	if reward_id == "" or claimed_rewards.has(reward_id):
		return false
	claimed_rewards[reward_id] = true
	return true

# Подключается к GameEvents.memory_collected.
func collect_memory(kind: String, amount: int, reward_id: String) -> void:
	if amount <= 0 or not claim(reward_id):
		return
	inventory.add(kind if ItemDb.ITEMS.has(kind) else "fragment", amount)
	changed.emit()

func conclude(selected: Array) -> Dictionary:
	var result := investigation.submit(selected, inventory, flags)
	if result["ok"]:
		if result["id"] == "alibi":
			inventory.add("key_workshop")
			set_flag("workshop_key")
		set_flag(result["flag"])
	return result

# Энергия списывается только за новое доступное эхо; повторный просмотр бесплатен и без награды.
func view_echo(echo_id: String, evidence_id: String, flag: String) -> Dictionary:
	if not is_instance_valid(player) or not player.has_ability("unlock_echo"):
		return {"ok": false, "new": false}
	if has_flag("seen_" + echo_id):
		return {"ok": true, "new": false}
	if not player.try_spend_time(ECHO_COST):
		return {"ok": false, "new": false}
	flags["seen_" + echo_id] = true
	if evidence_id != "":
		inventory.add(evidence_id)
	if flag != "":
		set_flag(flag)
	changed.emit()
	return {"ok": true, "new": true}

# target следует контракту TemporalObject: object_id, can_restore(), restore_past().
func restore_object(target: Node, cost: float, flag: String = "") -> bool:
	if not is_instance_valid(player) or not player.has_ability("unlock_restore"):
		return false
	if not target.can_restore():
		return false
	var before := float(player.get_stats()["energy"])
	if not player.try_spend_time(cost):
		return false
	var spent := before - float(player.get_stats()["energy"])
	if not target.restore_past():
		player.restore_time(spent)
		return false
	restored_objects[target.object_id] = true
	if flag != "":
		set_flag(flag)
	changed.emit()
	return true

# Выбор у свидетеля: sacrifice спасает, absorb закрывает путь, keep позволяет вернуться.
func resolve_witness(action: String) -> bool:
	if has_flag("witness_saved") or not ["sacrifice", "absorb", "keep"].has(action):
		return false
	if not inventory.use_memory("memory_lullaby", action, true):
		return false
	if action == "sacrifice":
		inventory.add("testimony_witness")
		set_flag("witness_saved")
	set_flag("witness_resolved")
	changed.emit()
	return true

# Подключает сигналы Autoload GameEvents; повторный вызов ничего не дублирует.
func connect_events(bus: Node) -> void:
	for pair in [["memory_collected", collect_memory], ["enemy_defeated", on_enemy_defeated], ["boss_defeated", on_boss_defeated]]:
		if not bus.is_connected(pair[0], pair[1]):
			bus.connect(pair[0], pair[1])

# Предположение до shared/INTEGRATION.md: enemy_id начинается с имени сцены врага.
func on_enemy_defeated(enemy_id: String) -> void:
	if enemy_id.begins_with("faceless"):
		set_flag("faceless_defeated")
	elif enemy_id.begins_with("clockwork"):
		set_flag("armored_defeated")

func on_boss_defeated(boss_id: String) -> void:
	if boss_id == "doppelganger":
		set_flag("boss_defeated")

# Наследование после смерти. Возвращает число потерянных фрагментов, -1 если смерть уже обрабатывается.
func inherit() -> int:
	if dead:
		return -1
	dead = true
	cycles += 1
	var percent := 10 if progression.upgrades.has("inheritance_1") else 30
	var lost := inventory.count("fragment") * percent / 100
	if lost > 0:
		inventory.remove("fragment", lost)
	changed.emit()
	return lost

func respawn(anchor: Transform3D) -> void:
	if not dead or not is_instance_valid(player):
		return
	player.spawn_at(anchor, true)
	player.set_controls_enabled(true)
	dead = false

func available_endings() -> Array:
	return Endings.available(flags, inventory)

func choose_ending(ending_id: String) -> bool:
	if has_flag("ending_chosen") or not available_endings().has(ending_id):
		return false
	flags["ending"] = ending_id
	set_flag("ending_chosen")
	return true

func to_dict() -> Dictionary:
	return {
		"flags": flags.duplicate(), "claimed_rewards": claimed_rewards.duplicate(),
		"restored_objects": restored_objects.duplicate(), "cycles": cycles,
		"location": location, "checkpoint": checkpoint,
		"inventory": inventory.to_dict(), "progression": progression.to_dict(), "quests": quests.to_dict(),
	}

func from_dict(data: Dictionary) -> void:
	flags = {}
	var saved_flags := _dict(data, "flags")
	for key in saved_flags:
		var value = saved_flags[key]
		if value is bool or (key == "ending" and value is String):
			flags[key] = value
	dead = false
	claimed_rewards = _dict(data, "claimed_rewards").duplicate()
	restored_objects = _dict(data, "restored_objects").duplicate()
	var saved_cycles = data.get("cycles")
	cycles = int(saved_cycles) if (saved_cycles is float or saved_cycles is int) else 0
	location = str(data.get("location", "office"))
	checkpoint = str(data.get("checkpoint", "office"))
	inventory.from_dict(_dict(data, "inventory"))
	progression.from_dict(_dict(data, "progression"))
	quests.from_dict(_dict(data, "quests"))
	if is_instance_valid(player):
		progression.reapply(player)
	changed.emit()

func _dict(data: Dictionary, key: String) -> Dictionary:
	var value = data.get(key)
	return value if value is Dictionary else {}
