# Что осталось сделать вместо заглушек

Весь код теперь ведёт один разработчик; ниже список того, что заменить в игровой части.

Временный контракт: `Assets/Story/Contract/Contract.cs`. Перенести в `Assets/Shared` под теми же именами или предложить свой.

1. Персонаж: компонент с `IPlayer`, объект с тегом `Player`, со своей камерой и `AudioListener`. Подключить: `Main.PlayerFactory = ...`.
2. Враги: `Main.EnemyFactory = (type, id, position) => ...`. Типы: faceless, clockwork, forgotten, doppelganger.
3. `GameEvents.RaiseEnemyDefeated(id)` передаёт тот же `id`, что получила фабрика.
4. Остановка времени: сейчас мир ждёт `RaiseAbilityUsed("unlock_stop")` и сам отсчитывает 5 с (+2 с за улучшение). Лучше ваш сигнал начала и конца.
5. `ITemporalObject`: мост лечебницы реализует его сам (`RestorableBridge`).
6. Патроны в безопасных точках: в контракте нет метода выдачи резерва.
7. Бой, перемотку и поведение врагов сейчас изображают заглушки в `Assets/Tests/Story/`. После интеграции убрать `Sandbox` из списка сцен сборки.
8. Ввод: используется старый Input Manager (`UnityEngine.Input`).
