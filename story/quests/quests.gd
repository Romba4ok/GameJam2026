extends RefCounted

# Этапы закрываются сюжетными флагами, а не событиями: порядок действий игрока
# внутри квеста и раньше квеста не может заблокировать сюжет.
const QUESTS := [
	{"id": "q_letter", "name": "Письмо самому себе", "description": "Осмотреть кабинет и понять, кто написал письмо.", "reward": 0, "stages": [
		["desk_examined", "Прочитайте письмо на столе"],
		["watch_taken", "Возьмите карманные часы"],
		["revolver_taken", "Возьмите револьвер"],
		["burnt_doc_restored", "Восстановите обгоревший документ эхом прошлого (T)"]]},
	{"id": "q_murder", "name": "Убийство, которого ещё не было", "description": "Расследовать происшествие в переулке.", "reward": 1, "stages": [
		["body_found", "Выйдите на улицу и осмотрите переулок"],
		["constable_testimony", "Поговорите с констеблем"],
		["eleanor_testimony", "Поговорите с Элеонорой"],
		["echo_alley", "Восстановите эхо в переулке (T)"]]},
	{"id": "q_alibi", "name": "Ложное алиби", "description": "Сопоставить показания с прошлым.", "reward": 2, "stages": [
		["alibi_solved", "Свяжите улики на доске расследования (J)"]]},
	{"id": "q_workshop", "name": "Мастерская потерянных секунд", "description": "Пройти мастерскую часовщика.", "reward": 3, "stages": [
		["faceless_defeated", "Победите Безликого"],
		["mechanism_passed", "Остановите время и пройдите механизм"],
		["armored_defeated", "Найдите уязвимость бронированного противника"],
		["clock_puzzle_solved", "Откройте часовой замок"],
		["clockmaker_memory_found", "Найдите воспоминание часовщика"]]},
	{"id": "q_price", "name": "Цена прошлого", "description": "Вернуться в кабинет и узнать новый адрес.", "reward": 2, "stages": [
		["upgrades_seen", "Осмотрите стол улучшений в кабинете"],
		["second_letter_read", "Прочитайте новое письмо"],
		["asylum_reached", "Отправляйтесь в лечебницу"]]},
	{"id": "q_witness", "name": "Исчезнувший свидетель", "description": "Найти человека, застрявшего в петле.", "reward": 2, "stages": [
		["bridge_restored", "Восстановите разрушенный проход"],
		["lullaby_found", "Найдите редкое воспоминание"],
		["witness_resolved", "Решите судьбу свидетеля"]]},
	{"id": "q_man", "name": "Человек, которого не существует", "description": "Узнать правду в архиве разрушенных линий.", "reward": 2, "stages": [
		["medical_read", "Изучите медицинскую карту"],
		["emily_photo_found", "Найдите фотографию девочки"],
		["machine_proven", "Докажите на доске связь Артура с механизмом"]]},
	{"id": "q_thirteen", "name": "Тринадцатый час", "description": "Положить конец временным циклам.", "reward": 0, "stages": [
		["cathedral_entered", "Спуститесь в подземный собор"],
		["boss_defeated", "Победите Первого Артура"],
		["ending_chosen", "Сделайте выбор"]]},
]

var completed: Array = []

# Возвращает квесты, завершённые этим вызовом (каждый ровно один раз).
func refresh(flags: Dictionary) -> Array:
	var done_now: Array = []
	for quest in QUESTS:
		if completed.has(quest["id"]):
			continue
		if _stage_index(quest, flags) < quest["stages"].size():
			break
		completed.append(quest["id"])
		done_now.append(quest)
	return done_now

func current(flags: Dictionary) -> Dictionary:
	for quest in QUESTS:
		if completed.has(quest["id"]):
			continue
		var index := _stage_index(quest, flags)
		var objective := ""
		if index < quest["stages"].size():
			objective = quest["stages"][index][1]
		return {"id": quest["id"], "name": quest["name"], "stage": index, "objective": objective}
	return {}

func status(quest_id: String, flags: Dictionary) -> String:
	if completed.has(quest_id):
		return "completed"
	return "active" if current(flags).get("id", "") == quest_id else "locked"

func to_dict() -> Dictionary:
	return {"completed": completed.duplicate()}

func from_dict(data: Dictionary) -> void:
	completed = []
	var saved = data.get("completed")
	if saved is Array:
		for id in saved:
			if id is String:
				completed.append(id)

func _stage_index(quest: Dictionary, flags: Dictionary) -> int:
	var index := 0
	for stage in quest["stages"]:
		if not flags.get(stage[0], false):
			break
		index += 1
	return index
