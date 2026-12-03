extends RefCounted

func run(t) -> bool:
	var s = t.new_state()
	s.inventory.add("fragment", 11)
	s.inventory.add("doc_letter")
	s.claim("monster_1")
	s.set_flag("witness_resolved")
	s.player.set_controls_enabled(false)
	t.check(s.inherit() == 3 and s.inventory.count("fragment") == 8, "потеря 30% вниз")
	t.check(s.inherit() == -1 and s.cycles == 1, "смерть обрабатывается один раз")
	s.respawn(Transform3D.IDENTITY)
	t.check(s.player.spawns.size() == 1 and s.player.spawns[0][1] == true and s.player.controls, "возрождение и управление")
	t.check(s.inventory.count("doc_letter") == 1 and s.has_flag("witness_resolved"), "документы и решения сохранены")
	t.check(not s.claim("monster_1"), "награда не выдаётся повторно")
	s.progression.upgrades.append("inheritance_1")
	s.inventory.add("fragment", 12)
	t.check(s.inherit() == 2 and s.inventory.count("fragment") == 18, "потеря 10% с inheritance_1")
	return true
