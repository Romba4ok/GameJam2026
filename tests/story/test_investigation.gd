extends RefCounted

const StubObject := preload("res://tests/story/stubs/stub_temporal_object.gd")
const ALIBI := ["testimony_constable", "testimony_eleanor", "echo_alley"]

func run(t) -> bool:
	var s = t.new_state()
	t.check(not s.conclude(ALIBI)["ok"], "без улик вывода нет")
	s.give_item("testimony_constable", "constable_testimony")
	s.give_item("testimony_eleanor", "eleanor_testimony")
	t.check(not s.give_item("testimony_eleanor") and s.inventory.count("testimony_eleanor") == 1, "улика один раз")
	s.player.energy = 4.0
	t.check(not s.view_echo("alley", "echo_alley", "echo_alley")["ok"] and s.player.energy == 4.0, "мало энергии: нет эха и списания")
	s.player.energy = 100.0
	t.check(s.view_echo("alley", "echo_alley", "echo_alley")["new"] and s.player.energy == 92.0, "эхо стоит 8 и даёт улику")
	t.check(not s.view_echo("alley", "echo_alley", "echo_alley")["new"] and s.player.energy == 92.0, "повтор без списания и награды")
	t.check(not s.conclude(["testimony_constable", "echo_alley"])["ok"], "неполный набор отклонён")
	t.check(s.conclude(ALIBI)["ok"], "алиби раскрыто после ошибки")
	t.check(s.has_flag("alibi_solved") and s.inventory.count("key_workshop") == 1, "ключ мастерской получен")
	var bridge = t.track(StubObject.new())
	t.check(not s.restore_object(bridge, 10.0) and s.player.energy == 92.0, "без способности не списывается")
	s.set_flag("asylum_anchor")
	bridge.fail = true
	t.check(not s.restore_object(bridge, 10.0) and s.player.energy == 92.0, "неудача возвращает энергию")
	bridge.fail = false
	t.check(s.restore_object(bridge, 10.0, "bridge_restored") and s.player.energy == 82.0, "восстановление")
	t.check(not s.restore_object(bridge, 10.0) and s.player.energy == 82.0, "восстановленное не списывает")
	s.inherit()
	t.check(s.has_flag("alibi_solved") and s.inventory.count("echo_alley") == 1, "расследование переживает смерть")
	return true
