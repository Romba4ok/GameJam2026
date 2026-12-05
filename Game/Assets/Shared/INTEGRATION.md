# Контракт игровой части и мира

Код: `Assets/Shared/Contract.cs`. Игровая часть (`Assets/Gameplay/`) и мир (`World/`, `Story/`, `Systems/`, `UI/`) общаются только через него и несколько общих компонентов.

## Персонаж: `IPlayer` (`PlayerController`, тег `Player`)
| Метод | Что делает |
|---|---|
| `ApplyUpgrade(id)` | `true`, только если улучшение известно и применено впервые |
| `HasUpgrade`, `UnlockAbility`, `HasAbility` | улучшения и способности; в начале открыта только `unlock_echo` |
| `TrySpendTime(amount)`, `RestoreTime(amount)` | энергия времени: не ниже 0 и не выше максимума |
| `GetStats()` | health, maxHealth, energy, maxEnergy, ammo, reserveAmmo |
| `SetControlsEnabled(bool)` | при `false` враги и снаряды тоже ждут |
| `SpawnAt(position, rotation, restore)` | очищает историю перемотки и временные эффекты; `restore` возвращает здоровье и энергию и снимает смерть; патроны не выдаёт |
| `ResetRun()` | всё в начальное состояние |
| `Resupply()` | добирает патроны только до одного полного барабана (вызывает временной якорь); остальные подбираются из `AmmoBox` |

Стоимость способности: `player.Cost(base)` учитывает `efficiency_1`. Персонаж сам не перезагружает игру: при смерти шлёт `PlayerDied`.

## События: `GameEvents`
`MemoryCollected(kind, amount, rewardId)`, `EnemyDefeated(id)`, `BossDefeated(id)`, `PlayerDied`, `PlayerStatsChanged(stats)`, `AbilityUsed(id)`, `AbilityUnlocked(id)`, `TemporalObjectChanged(id, state)`, `RicochetKill`, `SacrificeUsed(amount)`, `Hint(text)`.

Награды повторно не выдаются: `GameState.Claimed` хранит `rewardId` и `id` убитых врагов.

## Идентификаторы
- Способности: `unlock_echo`, `unlock_stop`, `unlock_rewind`, `unlock_restore`, `unlock_slow`, `unlock_future_sight` (последняя пока не реализована).
- Улучшения: список и цены в `Systems/Progression/Progression.cs`.

## Объекты уровня
- `EnemySpawn`: тип (`faceless`, `clockwork`, `forgotten`, `time_eater`, `doppelganger`) и уникальный `id`. Сюжет узнаёт врага по началу `id`; идентификаторы арен начинаются с `arena_`.
- `TemporalObject`: `objectId`, объекты `restored` и `broken`. Энергию списывает вызывающий (`GameState.Restore`) с возвратом при неудаче.
- `RicochetSurface`: от объекта отскакивают пули.
- `TimeAffected`: всё, что должно замирать и замедляться (враги, снаряды, ловушки, механизмы). Общие часы: `TimeController`.

## Ввод
Действия и клавиши в `Gameplay/Player/Controls.cs` (старый Input Manager).

## Вместо сцен `.tscn` из задания
Персонаж, враги, босс и осколки воспоминаний создаются из кода: `PlayerController.Create()`, `EnemyFactory.Create(type, id, position)`, `MemoryPickup.Spawn(...)`.

## Временное оформление и его замена
| Что | Где лежит | Чем заменять |
|---|---|---|
| Текстуры и картинки | `World/Placeholder/Textures/` | файлом с тем же именем (`_c` цвет, `_n` нормали, `_m` металл/затенение/гладкость) |
| Интерфейс и шрифт | `World/Placeholder/Resources/UI/`, `Fonts/` | файлом с тем же именем |
| Материалы персонажей и врагов | `World/Placeholder/Resources/Looks/` | настройками материала с тем же именем |
| Постобработка и эффекты времени | `World/Placeholder/Resources/PostFx/` | `SceneBuilder.PostProfiles` |
| Мебель, лампы, окна | `World/Editor/SceneBuilder.Props.cs` | в нужном методе поставить модель вместо деталей, коллайдер `Solid` оставить |
| Двери, персонажи, сюжетные предметы | `World/Editor/SceneBuilder.Rooms.cs` | то же; дочерние объекты с коллайдерами (`Panel`, `Coat`, `Stand`, `Object`) не удалять |
| Игрок и враги | `Gameplay/Effects/Figure.cs`, методы `Build` | моделью целиком |

Материалы и профили пересоздаются при каждой пересборке сцен: ручные правки в `World/Materials/` пропадут, меняйте `SceneBuilder.Look.cs`.

## Журнал заданий
- Экран: `UI/Quests/GameUI.Quests.cs` (IMGUI), разметка и выборка: `QuestLog.cs` в пикселях макета `image/quests.new.png`. Данные берутся из `Quests.All`, `S.Quests` и сюжетных флагов; своего хранилища и сохранения нет.
- Новое дело добавляется только в `Story/Quests/Quests.cs`. Награда фрагментами показывается сама; особую награду (способность и т. п.) добавь и в `GameState.SetFlag`, и в `QuestLog.Rewards`, иначе упадёт тест.
- О выполнении дела сообщает событие `GameState.QuestClosed` (звук и золотой блик галочки).
- Картинки: положи новый макет и запусти `python -E tools/menu/prepare_quests.py`; под панелью и листом он подставляет фон главного меню.

## Главное меню
- Разметка в пикселях макета 1672x941: `UI/MainMenu/MenuLayout.cs`. Экран меню: `GameUI.Menu.cs`; настройки и диалоги: `GameUI.Options.cs`; управление: `GameUI.Controls.cs`.
- Картинки не правятся руками: положи новые `image/menu.png`, `image/settings.png` и `image/controls.png` и запусти `python -E tools/menu/prepare.py`. Координаты в скрипте привязаны к текущим макетам.
- Живой фон (дождь, туман, фонари, шестерня, стрелки Биг-Бена): `UI/MainMenu/Resources/Menu/MenuScene.shader`; позиции фонарей в `GameUI.Menu.cs`.
- Настройки — только три ползунка громкости, как на макете. Звук идёт через `Assets/Audio/Resources/GameMixer.mixer`: Master → Music и SFX, внутри SFX — Ambience; открытые параметры `MasterVolume`, `MusicVolume`, `SFXVolume`. Выбранное хранится в PlayerPrefs под теми же именами (`Sounds`).
- Новому `AudioSource` назначай группу микшера (звукам в локациях: `Sounds.Place`), иначе ползунки «Музыка» и «Эффекты» на него не подействуют.
- Новое действие в `Controls.Map` добавь строкой в `MenuLayout.ControlRows`, иначе упадёт тест. Подписи клавиш экран берёт из `Controls.Map` сам.

## Инвентарь
- Экран: `UI/Inventory/GameUI.Inventory.cs` (IMGUI, как меню), разметка и категории: `InventoryLayout.cs` в пикселях макета `image/inventory.png`. Предметы берутся из `ItemDb` и `S.Inventory`, своего хранилища и сохранения у экрана нет.
- Новый предмет: запись в `ItemDb` и картинка `Resources/Inventory/Icons/<id>.png` (без неё покажется `unknown` и упадёт тест).
- Замена временной картинки: положить файл с тем же именем. `python -E tools/menu/prepare_inventory.py` перезаписывает всю папку по макету, ручные замены после него нужно вернуть.
- Страницы по 12 предметов появляются сами, когда предметов в категории больше.

## Доска расследования
- Экран: `UI/Investigation/GameUI.Board.cs` (IMGUI), разметка и расстановка: `BoardLayout.cs` в пикселях 1920x1080.
- На доске все предметы `ItemDb` с типом `document` или `evidence` и карманные часы, только из `S.Inventory`. Новый предмет появится сам; свой портрет добавляется в `BoardPortrait` и `BoardCaption`.
- Выводы по-прежнему в `Investigation.All` и `GameState.Conclude`. Нити, места карточек и показанные улики лежат в `GameState.Board` (`BoardNotes`) и сохраняются в `SaveData`.
- Картинки временные: `python -E tools/menu/prepare_investigation.py`; замена — положить файл с тем же именем и убрать его из скрипта.

## Игровой HUD
- Панели: `UI/Hud/GameUI.HudPanels.cs` (IMGUI), разметка в пикселях макета `image/hud.png` (1600x900): `UI/Hud/HudLayout.cs`. Прицел и эффекты поверх картинки остались в `UI/GameUI.Hud.cs`.
- HUD только читает игрока, `TimeController`, `Quests`, инвентарь и `M.Focus`; своей игровой логики и сохранения у него нет. Под любым окном (`Panel != ""`) он скрыт.
- Картинки рисует `python -E tools/menu/prepare_hud.py` в `UI/Hud/Resources/Hud/`. Замена: файл с тем же именем; повторный запуск скрипта перезапишет ручные замены.
- Новому этапу квеста добавь значок в `HudLayout.Goals`, иначе упадёт тест.
- Новая способность: запись в `hudSlots` и расчёт в `HudAbilityState`, значок в `Resources/Hud/Icons/`.

## «Время истекло»
- Конец цикла в игре один: гибель персонажа (`GameEvents.PlayerDied` → `GameState.Inherit`). `Main` сразу пишет сохранение и ждёт, пока экран не отмотает часы (`GameUI.ExpiredHolding`), потом перезагружает локацию. Своих таймеров и штрафов у экрана нет.
- Экран: `UI/TimeExpired/GameUI.TimeExpired.cs`, разметка и этапы: `ExpiredLayout.cs` в пикселях макета `image/time_expired.png`. Другая причина конца цикла: вызвать `UI.ExpiredOpen(потеряно)` после `Inherit` тем же путём, что в `Main.OnPlayerDied`.
- Картинки не правятся руками: `python -E tools/menu/prepare_time_expired.py`; координаты скрипта и `ExpiredLayout` привязаны к макету.

## Модели
Файлы лежат в `Assets/Art/` (их ведёт monami66, не перемещать). Подключение:
1. поле в `Gameplay/Components/GameplayConfig.cs` и строка `Link(...)` в `SceneBuilder.GameplayAssets`;
2. `Unity -batchmode -quit -projectPath Game -executeMethod SceneBuilder.GameplayAssets` (сцены не перезаписывает);
3. поставить модель в методе `Build` нужного класса, добавить проверку направления и частей.

Подключены:
- главный герой «Артур (II)» (поле `heroModel`, префаб `Gameplay/Hero/Arthur.prefab`): материалы и префаб в позе T собирает `SceneBuilder.Hero.cs` из FBX художника. `PlayerModel` поворачивает кости гуманоидного скелета кодом, клипы из FBX пока не подключены. Материалы `Characters/Reginald` и его трость остаются в игре: на них собраны Элеонора и трость;
- шесть локаций целиком (`SceneBuilder.Locations.cs`, `Environment`): коллайдеры по сеткам, огни на пустышках `Light_*`, стрелки и шестерни крутятся; провал в лечебнице и проём в мастерской вырезаются из сеток (`Assets/World/Meshes`);
- револьвер (в руке героя, барабан, курок, патроны, точка `Muzzle`) и три патрона (гильзы при перезарядке, выбранная пуля при V и X): `PlayerModel.BuildGun`;
- Первый Артур, Часовой, Безликий, Забытый, Пожиратель времени и якорь босса: методы `Build` своих классов, части ищет `Fx.Find` (Blender добавляет к повторным именам хвост `.001`);
- Элеонора (`Art/Characters/Eleanor`, гуманоидный скелет): `SceneBuilder.Heroine` опускает руки из позы T и собирает материалы глаз, губ и волос (`World/Materials/Eleanor_*`); оживляет `Lively`;
- констебль и свидетель из петли (`Art/Characters/People`): `SceneBuilder.Constable`, `Person`, `Witness`. Призраки эха и тело в переулке остаются фигурами из кода (`Figure`);
- вся мебель `Art/Props/Furniture` вместо деталей из кода (`SceneBuilder.Furniture`, коллайдеры прежние);
- настенные часы, временной якорь локаций и карманные часы.

Материалы моделей лежат в `Art/Materials` и назначены в `.meta` самих моделей (`tools/blender/README_materials.md`): в коде их не настраивают.
Реквизит `Locations/*/Props` (кроме настенных часов), прежняя модель Артура и `ClockDoor` импортированы, но в игре не стоят.
