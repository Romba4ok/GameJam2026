extends RefCounted

const SaveSystem := preload("res://systems/save/save_system.gd")
const PATH := "user://test_save.json"

func run(t) -> bool:
	SaveSystem.erase(PATH)
	t.check(SaveSystem.read(PATH).is_empty(), "нет сохранения")
	var s = t.new_state()
	s.inventory.add("fragment", 7)
	s.claim("monster_1")
	s.set_flag("witness_saved")
	s.location = "asylum"
	s.restored_objects["bridge"] = true
	t.check(SaveSystem.write(s.to_dict(), PATH) and SaveSystem.write(s.to_dict(), PATH), "запись и перезапись")
	var loaded = t.new_state()
	loaded.from_dict(SaveSystem.read(PATH))
	loaded.from_dict(SaveSystem.read(PATH))
	t.check(loaded.inventory.count("fragment") == 7 and loaded.location == "asylum", "повторная загрузка")
	t.check(loaded.has_flag("witness_saved") and loaded.restored_objects.has("bridge") and not loaded.claim("monster_1"), "решения, объекты, награды")
	for broken in ["{мусор", "[]", "{\"version\": 99, \"data\": {}}"]:
		var file := FileAccess.open(PATH, FileAccess.WRITE)
		file.store_string(broken)
		file.close()
		t.check(SaveSystem.read(PATH).is_empty(), "повреждённое сохранение: " + broken)
	loaded.from_dict({"flags": 5, "inventory": "x", "cycles": [], "progression": {"upgrades": 3}})
	t.check(loaded.cycles == 0 and loaded.flags.is_empty(), "неверные типы не роняют игру")
	var fresh = t.new_state()
	t.check(fresh.inventory.items.is_empty() and fresh.flags.is_empty(), "новая игра пустая")
	SaveSystem.erase(PATH)
	return true
