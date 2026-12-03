extends RefCounted

const CONCLUSIONS := {
	"alibi": {"title": "Констебль солгал о своём местонахождении", "flag": "alibi_solved",
		"evidence": ["testimony_constable", "testimony_eleanor", "echo_alley"]},
	"machine": {"title": "Артур связан с созданием временного механизма", "flag": "machine_proven",
		"evidence": ["doc_commission", "doc_medical", "photo_emily"]},
}

# Только точное совпадение набора улик: никакой случайности.
func submit(selected: Array, inventory: RefCounted, flags: Dictionary) -> Dictionary:
	for id in selected:
		if inventory.count(id) == 0:
			return {"ok": false, "message": "Этой улики у вас нет."}
	var best := 0
	for key in CONCLUSIONS:
		var conclusion: Dictionary = CONCLUSIONS[key]
		if flags.get(conclusion["flag"], false):
			continue
		var matched := 0
		for id in conclusion["evidence"]:
			if selected.has(id):
				matched += 1
		if matched == conclusion["evidence"].size() and selected.size() == matched:
			return {"ok": true, "id": key, "flag": conclusion["flag"], "message": conclusion["title"]}
		best = maxi(best, matched)
	if best >= 2:
		return {"ok": false, "message": "Связь есть, но набор неполон или в нём лишнее."}
	return {"ok": false, "message": "Эти улики не складываются в вывод. Попробуйте иначе."}
