extends RefCounted

const GameState := preload("res://systems/story_state/game_state.gd")
const StubPlayer := preload("res://tests/story/stubs/stub_player.gd")

var passed := 0
var failed := 0
var skipped := 0
var nodes: Array = []

func check(condition: bool, title: String) -> void:
	if condition:
		passed += 1
		print("PASS ", title)
	else:
		failed += 1
		print("FAIL ", title)

func skip(title: String, reason: String) -> void:
	skipped += 1
	print("SKIP ", title, ": ", reason)

func new_state() -> GameState:
	var state := GameState.new()
	state.player = track(StubPlayer.new())
	return state

func track(node: Node) -> Node:
	nodes.append(node)
	return node

func cleanup() -> void:
	for node in nodes:
		node.free()
	nodes.clear()
