extends SceneTree

# godot --headless --path . --script res://tests/story/run_tests.gd
const TestCase := preload("res://tests/story/test_case.gd")
const SUITES := ["inventory", "progression", "quests", "investigation", "inheritance", "endings", "save", "world"]

func _initialize() -> void:
	var t := TestCase.new()
	for name in SUITES:
		print("--- ", name)
		var script = load("res://tests/story/test_%s.gd" % name)
		# Ошибка GDScript прерывает функцию без кода выхода, поэтому набор обязан вернуть true.
		if script == null or not script.can_instantiate() or script.new().run(t) != true:
			t.check(false, "набор %s выполнился до конца" % name)
		t.cleanup()
	print("PASS %d, FAIL %d, SKIP %d" % [t.passed, t.failed, t.skipped])
	quit(1 if t.failed > 0 else 0)
