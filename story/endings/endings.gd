extends RefCounted

const ENDINGS := {
	"redemption": {"name": "Искупление", "text": "Артур принимает прошлое и уничтожает механизм. Дождь прекращается. Часы впервые показывают обычное время. Эмили остаётся в прошлом."},
	"last_sacrifice": {"name": "Последняя жертва", "text": "Артур отдаёт все воспоминания и исчезает из истории. Пропавшие возвращаются. Никто не помнит детектива."},
	"time_lord": {"name": "Властелин времени", "text": "Артур поглощает силу Первого Артура. Часы показывают бесконечность. Лондон остаётся в петле."},
	"midnight": {"name": "Снова полночь", "text": "Тринадцать ударов. Артур просыпается в кабинете. На письме новая строка: «Ты обещал, что больше не будешь этого делать»."},
}

# time_lord и midnight доступны всегда после босса: тупика без концовки не бывает.
static func available(flags: Dictionary, inventory: RefCounted) -> Array:
	if not flags.get("boss_defeated", false):
		return []
	var result: Array = []
	if flags.get("alibi_solved", false) and flags.get("witness_saved", false) and flags.get("machine_proven", false):
		result.append("redemption")
	if flags.get("witness_saved", false) \
			and inventory.fates.get("memory_clockmaker", "") == "restore" \
			and inventory.fates.get("memory_emily", "") == "restore":
		result.append("last_sacrifice")
	result.append("time_lord")
	result.append("midnight")
	return result
