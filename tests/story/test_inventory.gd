extends RefCounted

func run(t) -> bool:
	var s = t.new_state()
	var inv = s.inventory
	t.check(inv.add("fragment", 3) and inv.count("fragment") == 3, "добавление и количество")
	t.check(inv.add("fragment", 2) and inv.count("fragment") == 5, "увеличение количества")
	t.check(inv.remove("fragment", 5) and inv.count("fragment") == 0, "списание")
	t.check(not inv.remove("fragment", 1) and not inv.add("fragment", -1) and not inv.remove("fragment", -1), "нет отрицательного количества")
	s.collect_memory("fragment", 2, "r1")
	s.collect_memory("fragment", 2, "r1")
	t.check(inv.count("fragment") == 2, "повторный reward_id игнорируется")
	inv.add("memory_lullaby")
	t.check(not inv.actions_for("memory_lullaby").has("sacrifice"), "жертва только в событии свидетеля")
	t.check(inv.use_memory("memory_lullaby", "keep") and inv.count("memory_lullaby") == 1, "сохранение не расходует")
	t.check(inv.use_memory("memory_lullaby", "absorb") and inv.count("fragment") == 7, "поглощение даёт фрагменты")
	t.check(not inv.use_memory("memory_lullaby", "sacrifice", true) and not inv.add("memory_lullaby"), "поглощённое нельзя пожертвовать или получить снова")
	inv.add("memory_clockmaker")
	t.check(inv.use_memory("memory_clockmaker", "restore") and inv.count("echo_customer") == 1, "восстановление даёт улику")
	return true
