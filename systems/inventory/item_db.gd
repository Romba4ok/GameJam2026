extends RefCounted

# type: memory | document | key | evidence | magic
const ITEMS := {
	"fragment": {"name": "Фрагмент воспоминания", "type": "memory", "rarity": "common", "description": "Чужой миг. Часы принимают его как плату."},
	"memory_clockmaker": {"name": "Воспоминание часовщика", "type": "memory", "rarity": "unique", "value": 4, "restore_evidence": "echo_customer", "description": "Человек в длинном пальто заказывает механизм, возвращающий прошлое."},
	"memory_lullaby": {"name": "Колыбельная", "type": "memory", "rarity": "unique", "value": 5, "sacrificable": true, "restore_evidence": "echo_lullaby", "description": "Редкое воспоминание. Им можно вытащить человека из временной петли."},
	"memory_emily": {"name": "Смех Эмили", "type": "memory", "rarity": "unique", "value": 4, "restore_evidence": "echo_emily", "description": "Девочка с фотографии смеётся. Вы знаете её имя."},

	"doc_letter": {"name": "Письмо самому себе", "type": "document", "rarity": "story", "description": "«Не пытайся найти убийцу. Попытайся вспомнить, почему ты им стал. У тебя осталось меньше времени, чем ты думаешь». Почерк ваш."},
	"doc_address": {"name": "Восстановленный документ", "type": "document", "rarity": "story", "description": "Адрес происшествия: переулок у часовой мастерской."},
	"doc_newspaper": {"name": "Завтрашняя газета", "type": "document", "rarity": "story", "description": "Газета с завтрашней датой: «Исчез детектив Артур Блэквуд»."},
	"doc_second_letter": {"name": "Второе письмо", "type": "document", "rarity": "story", "description": "«Некоторые вещи нельзя вернуть. Но вы продолжаете пытаться». Адрес заброшенной лечебницы."},
	"doc_clock_hint": {"name": "Записка часовщика", "type": "document", "rarity": "story", "description": "«Дверь помнит минуту, когда она родилась: без четверти двенадцать»."},
	"doc_commission": {"name": "Заказ на механизм", "type": "document", "rarity": "story", "description": "Заказ на механизм возвращения прошлого. Подпись заказчика: А. Б."},
	"doc_medical": {"name": "Медицинская карта", "type": "document", "rarity": "story", "description": "Пациент: Артур Блэквуд. Несколько разных дат смерти."},
	"doc_experiments": {"name": "Журнал опытов", "type": "document", "rarity": "story", "description": "«Каждая попытка стирает другую линию. Пропавшие не возвращаются»."},

	"testimony_constable": {"name": "Показания констебля Хейла", "type": "evidence", "rarity": "story", "description": "«Я дежурил на перекрёстке. Никто не заходил в мастерскую после одиннадцати»."},
	"testimony_eleanor": {"name": "Показания Элеоноры", "type": "evidence", "rarity": "story", "description": "«Человек в длинном пальто вошёл без четверти двенадцать. Он был похож на вас»."},
	"testimony_witness": {"name": "Показания из петли", "type": "evidence", "rarity": "story", "description": "«Он хотел вернуть дочь. Сначала исчезали минуты. Потом дни. Потом люди»."},
	"echo_alley": {"name": "Эхо 23:45", "type": "evidence", "rarity": "story", "description": "В 23:45 констебль стоит у мастерской, а не на перекрёстке."},
	"echo_customer": {"name": "Эхо заказчика", "type": "evidence", "rarity": "extra", "description": "Лицо заказчика на миг видно целиком. Это вы."},
	"echo_lullaby": {"name": "Эхо колыбельной", "type": "evidence", "rarity": "extra", "description": "Вы поёте у постели больной девочки."},
	"echo_emily": {"name": "Эхо Эмили", "type": "evidence", "rarity": "extra", "description": "«Папа, а часы можно попросить подождать?»"},
	"photo_emily": {"name": "Фотография Эмили", "type": "evidence", "rarity": "story", "description": "На обороте: «Эмили Блэквуд». Дата смерти зачёркнута."},

	"key_workshop": {"name": "Ключ от мастерской", "type": "key", "rarity": "story", "description": "Констебль отдал его, когда ложь раскрылась."},
	"pocket_watch": {"name": "Карманные часы", "type": "magic", "rarity": "story", "description": "Помнят больше, чем вы."},
	"revolver": {"name": "Револьвер", "type": "magic", "rarity": "story", "description": "Шесть камор. Одна пахнет вчерашним выстрелом."},
}
