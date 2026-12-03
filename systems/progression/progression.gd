extends RefCounted

# Цены балансируют тестировщики: менять только здесь.
const UPGRADES := {
	"stop_duration_1": {"name": "Остановка: дольше I", "branch": "present", "cost": 3},
	"stop_duration_2": {"name": "Остановка: дольше II", "branch": "present", "cost": 6, "requires": "stop_duration_1"},
	"capacity_1": {"name": "Запас времени", "branch": "present", "cost": 4},
	"efficiency_1": {"name": "Дешевле способности", "branch": "present", "cost": 5},
	"sacrifice_1": {"name": "Сильнее жертва", "branch": "present", "cost": 4},
	"rewind_depth_1": {"name": "Глубина перемотки I", "branch": "past", "cost": 3},
	"rewind_depth_2": {"name": "Глубина перемотки II", "branch": "past", "cost": 6, "requires": "rewind_depth_1"},
	"inheritance_1": {"name": "Наследование", "branch": "past", "cost": 5},
	"temporal_bullet_1": {"name": "Временная пуля I", "branch": "future", "cost": 4},
	"temporal_bullet_2": {"name": "Временная пуля II", "branch": "future", "cost": 8, "requires": "temporal_bullet_1"},
	"echo_shot_1": {"name": "Эхо выстрела", "branch": "future", "cost": 6},
	"ricochet_1": {"name": "Лишний рикошет", "branch": "future", "cost": 5},
}
const START_ABILITIES := ["unlock_echo"]

var abilities: Array = START_ABILITIES.duplicate()
var upgrades: Array = []

func grant(ability_id: String, player: Node) -> void:
	if not abilities.has(ability_id):
		abilities.append(ability_id)
	if is_instance_valid(player):
		player.unlock_ability(ability_id)

func can_buy(upgrade_id: String, inventory: RefCounted) -> bool:
	if not UPGRADES.has(upgrade_id) or upgrades.has(upgrade_id):
		return false
	var info: Dictionary = UPGRADES[upgrade_id]
	if info.has("requires") and not upgrades.has(info["requires"]):
		return false
	return inventory.count("fragment") >= int(info["cost"])

func buy(upgrade_id: String, inventory: RefCounted, player: Node) -> bool:
	if not is_instance_valid(player) or not can_buy(upgrade_id, inventory):
		return false
	if not player.apply_upgrade(upgrade_id):
		return false
	inventory.remove("fragment", int(UPGRADES[upgrade_id]["cost"]))
	upgrades.append(upgrade_id)
	return true

func reapply(player: Node) -> void:
	player.reset_run()
	for ability in abilities:
		player.unlock_ability(ability)
	for upgrade in upgrades:
		player.apply_upgrade(upgrade)

func to_dict() -> Dictionary:
	return {"abilities": abilities.duplicate(), "upgrades": upgrades.duplicate()}

func from_dict(data: Dictionary) -> void:
	abilities = START_ABILITIES.duplicate()
	upgrades = []
	var saved = data.get("abilities")
	if saved is Array:
		for id in saved:
			if id is String and not abilities.has(id):
				abilities.append(id)
	saved = data.get("upgrades")
	if saved is Array:
		for id in saved:
			if UPGRADES.has(id) and not upgrades.has(id):
				upgrades.append(id)
