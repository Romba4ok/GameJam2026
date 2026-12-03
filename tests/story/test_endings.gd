extends RefCounted

func run(t) -> bool:
	var s = t.new_state()
	s.flags = {"alibi_solved": true, "witness_saved": true, "machine_proven": true}
	t.check(s.available_endings().is_empty() and not s.choose_ending("midnight"), "до победы над боссом концовок нет")
	s.on_boss_defeated("doppelganger")
	t.check(s.available_endings().has("redemption"), "искупление при всех условиях")
	t.check(s.available_endings().has("midnight"), "снова полночь доступна")
	t.check(not s.available_endings().has("last_sacrifice"), "жертва требует восстановленных воспоминаний")
	s.inventory.fates = {"memory_clockmaker": "restore", "memory_emily": "restore"}
	t.check(s.available_endings().has("last_sacrifice"), "последняя жертва")
	t.check(s.available_endings().has("time_lord"), "властелин времени")
	s.inventory.fates["memory_emily"] = "absorb"
	t.check(not s.available_endings().has("last_sacrifice"), "поглощённое воспоминание закрывает жертву")
	s.flags.erase("witness_saved")
	t.check(not s.available_endings().has("redemption"), "без свидетеля нет искупления")
	t.check(not s.choose_ending("redemption"), "недоступную нельзя выбрать")
	s.flags = {"boss_defeated": true}
	t.check(s.available_endings().has("midnight"), "без улик тупика нет")
	t.check(s.choose_ending("midnight") and not s.choose_ending("time_lord"), "выбор один раз")
	return true
