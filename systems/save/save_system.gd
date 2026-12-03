extends RefCounted

const VERSION := 1
const PATH := "user://save.json"

static func write(data: Dictionary, path: String = PATH) -> bool:
	var temp := path + ".tmp"
	var file := FileAccess.open(temp, FileAccess.WRITE)
	if file == null:
		return false
	file.store_string(JSON.stringify({"version": VERSION, "data": data}))
	file.close()
	# Сначала временный файл: обрыв записи не портит прошлое сохранение.
	return DirAccess.rename_absolute(temp, path) == OK

# Пустой словарь = сохранения нет, оно повреждено или другой версии.
static func read(path: String = PATH) -> Dictionary:
	if not FileAccess.file_exists(path):
		return {}
	var json := JSON.new()
	if json.parse(FileAccess.get_file_as_string(path)) != OK:
		return {}
	var root = json.data
	if not (root is Dictionary) or not (root.get("data") is Dictionary):
		return {}
	var version = root.get("version")
	if not (version is float) or int(version) != VERSION:
		return {}
	return root["data"]

static func erase(path: String = PATH) -> void:
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)
