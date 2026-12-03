# Заметки разработчика №2 для разработчика №1

`shared/INTEGRATION.md` и ваших файлов в репозитории пока нет. Что нужно согласовать:

1. `project.godot` в этой ветке временный. Ваш главнее. Версия движка предложена: Godot 4.7.2.
2. Autoload `GameEvents`: `systems/story_state/game_state.gd` подключается к нему методом `connect_events(bus)`.
3. `enemy_defeated(enemy_id)`: сейчас предполагается, что id начинается с `faceless` / `clockwork`.
4. Остановка времени: какой сигнал и `ability_id` сообщают миру о начале и конце остановки? Без этого не сделать движущийся механизм.
5. `TemporalObject`: нужен ваш класс (`object_id`, `state`, `can_restore()`, `restore_past()`).
6. Патроны в безопасных точках: в контракте нет метода выдачи резерва, нужен например `ensure_reserve(min: int)`.
