extends RefCounted

const Quests := preload("res://story/quests/quests.gd")

func run(t) -> bool:
	var s = t.new_state()
	t.check(s.quests.current(s.flags)["id"] == "q_letter", "первый квест активен")
	s.set_flag("revolver_taken")
	t.check(s.quests.current(s.flags)["stage"] == 0, "действие вне очереди не ломает этапы")
	s.set_flag("desk_examined")
	t.check(s.quests.current(s.flags)["stage"] == 1, "переход этапа")
	s.set_flag("watch_taken")
	s.set_flag("burnt_doc_restored")
	t.check(s.quests.status("q_letter", s.flags) == "completed", "квест завершён, дверь кабинета открыта")
	t.check(s.quests.current(s.flags)["id"] == "q_murder", "порядок глав")
	for flag in ["body_found", "constable_testimony", "eleanor_testimony", "echo_alley"]:
		s.set_flag(flag)
	var fragments = s.inventory.count("fragment")
	s.set_flag("echo_alley")
	t.check(fragments == 1 and s.inventory.count("fragment") == 1, "награда один раз")
	# Полное прохождение всех флагов: сюжет доходит до конца, способности выданы.
	for quest in Quests.QUESTS:
		for stage in quest["stages"]:
			s.set_flag(stage[0])
	t.check(s.quests.completed.size() == Quests.QUESTS.size(), "все квесты проходимы")
	t.check(s.player.has_ability("unlock_stop") and s.player.has_ability("unlock_rewind"), "обязательные способности получены")
	return true
