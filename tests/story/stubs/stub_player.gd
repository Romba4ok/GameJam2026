extends Node

# ЗАГЛУШКА персонажа по контракту, только для тестов разработчика №2.
var abilities := ["unlock_echo"]
var upgrades := []
var energy := 100.0
var max_energy := 100.0
var health := 100.0
var controls := true
var reject_upgrades := false
var spawns := []

func apply_upgrade(upgrade_id: String) -> bool:
	if reject_upgrades or upgrades.has(upgrade_id):
		return false
	upgrades.append(upgrade_id)
	return true

func has_upgrade(upgrade_id: String) -> bool:
	return upgrades.has(upgrade_id)

func unlock_ability(ability_id: String) -> void:
	if not abilities.has(ability_id):
		abilities.append(ability_id)

func has_ability(ability_id: String) -> bool:
	return abilities.has(ability_id)

func try_spend_time(amount: float) -> bool:
	if amount > energy:
		return false
	energy -= amount
	return true

func restore_time(amount: float) -> void:
	energy = minf(max_energy, energy + amount)

func get_stats() -> Dictionary:
	return {"health": health, "max_health": 100.0, "energy": energy, "max_energy": max_energy, "ammo": 6, "reserve_ammo": 12}

func set_controls_enabled(enabled: bool) -> void:
	controls = enabled

func spawn_at(target: Transform3D, restore: bool) -> void:
	spawns.append([target, restore])
	if restore:
		health = 100.0
		energy = max_energy

func reset_run() -> void:
	abilities = ["unlock_echo"]
	upgrades = []
	energy = max_energy
	health = 100.0
