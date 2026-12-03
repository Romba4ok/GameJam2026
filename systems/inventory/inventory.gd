extends RefCounted

const ItemDb := preload("res://systems/inventory/item_db.gd")
const ACTIONS := ["absorb", "restore", "keep", "sacrifice"]

var items := {} # id -> count
var fates := {} # unique memory id -> last action

func count(id: String) -> int:
	return int(items.get(id, 0))

func add(id: String, amount: int = 1) -> bool:
	if amount <= 0 or not ItemDb.ITEMS.has(id):
		return false
	if _is_single(id):
		# Уникальное и сюжетное не складывается и не возвращается после расхода.
		if count(id) > 0 or is_spent(id):
			return false
		amount = 1
	items[id] = count(id) + amount
	return true

func remove(id: String, amount: int = 1) -> bool:
	if amount <= 0 or count(id) < amount:
		return false
	items[id] = count(id) - amount
	if items[id] == 0:
		items.erase(id)
	return true

func is_spent(id: String) -> bool:
	return fates.get(id, "keep") != "keep"

func actions_for(id: String, in_witness_event: bool = false) -> Array:
	var item: Dictionary = ItemDb.ITEMS.get(id, {})
	if count(id) == 0 or item.get("rarity", "") != "unique":
		return []
	var result := ["absorb", "restore", "keep"]
	if in_witness_event and item.get("sacrificable", false):
		result.append("sacrifice")
	return result

func use_memory(id: String, action: String, in_witness_event: bool = false) -> bool:
	if not actions_for(id, in_witness_event).has(action):
		return false
	fates[id] = action
	if action == "keep":
		return true
	remove(id)
	var item: Dictionary = ItemDb.ITEMS[id]
	if action == "absorb":
		add("fragment", int(item["value"]))
	elif action == "restore":
		add(item["restore_evidence"])
	return true

func to_dict() -> Dictionary:
	return {"items": items.duplicate(), "fates": fates.duplicate()}

func from_dict(data: Dictionary) -> void:
	items = {}
	fates = {}
	var saved_items = data.get("items")
	if saved_items is Dictionary:
		for id in saved_items:
			var value = saved_items[id]
			if ItemDb.ITEMS.has(id) and (value is float or value is int) and int(value) > 0:
				items[id] = int(value)
	var saved_fates = data.get("fates")
	if saved_fates is Dictionary:
		for id in saved_fates:
			if ACTIONS.has(saved_fates[id]):
				fates[id] = saved_fates[id]

func _is_single(id: String) -> bool:
	return ItemDb.ITEMS[id]["rarity"] != "common"
