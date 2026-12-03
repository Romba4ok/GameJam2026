extends Node

# ЗАГЛУШКА TemporalObject, только для тестов.
var object_id := "bridge"
var state := "broken"
var fail := false

func can_restore() -> bool:
	return state == "broken"

func restore_past() -> bool:
	if fail:
		return false
	state = "restored"
	return true
