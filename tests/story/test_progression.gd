extends RefCounted

func run(t) -> bool:
	var s = t.new_state()
	var p = s.player
	t.check(not s.progression.buy("stop_duration_1", s.inventory, p), "без ресурсов не купить")
	s.inventory.add("fragment", 20)
	t.check(not s.progression.buy("stop_duration_2", s.inventory, p), "второй уровень требует первый")
	p.reject_upgrades = true
	t.check(not s.progression.buy("stop_duration_1", s.inventory, p) and s.inventory.count("fragment") == 20, "apply_upgrade false: без списания")
	p.reject_upgrades = false
	t.check(s.progression.buy("stop_duration_1", s.inventory, p) and s.inventory.count("fragment") == 17, "покупка списывает один раз")
	t.check(p.has_upgrade("stop_duration_1"), "улучшение применено")
	t.check(not s.progression.buy("stop_duration_1", s.inventory, p) and s.inventory.count("fragment") == 17, "повторной покупки нет")
	s.inherit()
	s.respawn(Transform3D.IDENTITY)
	t.check(s.progression.upgrades.has("stop_duration_1") and p.has_upgrade("stop_duration_1"), "улучшение переживает смерть")
	var loaded = t.new_state()
	loaded.from_dict(s.to_dict())
	t.check(loaded.player.has_upgrade("stop_duration_1"), "улучшение восстановлено после загрузки")
	s.set_flag("faceless_defeated")
	t.check(p.has_ability("unlock_stop"), "остановка времени выдаётся сюжетом")
	return true
