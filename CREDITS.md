# Ресурсы
Картинки экрана «Улучшения» (`Game/Assets/UI/Upgrades/Resources/Upgrades/`) вырезаны скриптом `tools/menu/prepare_upgrades.py` из макета, предоставленного Romba4ok; значки и кнопки взяты из уже имеющихся экранов.

Временное окружение собирается кодом, звуки синтезируются (`World/Atmosphere/Sounds.cs`). Сторонние текстуры (ambientCG, CC0) и шрифт Old Standard TT (OFL) перечислены в `Game/Assets/World/Placeholder/LICENSES.md`.
Основой проекта служит шаблон Unity Universal 3D.
Картинки журнала заданий (`Game/Assets/UI/Quests/Resources/Quests/`) нарезаны скриптом `tools/menu/prepare_quests.py` из макета `quests.new`, предоставленного Romba4ok, и фона главного меню.
Картинки главного меню и настроек (`Game/Assets/UI/MainMenu/Resources/Menu/`) нарезаны скриптом `tools/menu/prepare.py` из двух макетов, предоставленных Romba4ok. Шрифт меню Tinos: SIL Open Font License 1.1 (`OFL-Tinos.txt` рядом), источник https://github.com/google/fonts/tree/main/ofl/tinos.
Картинки инвентаря (`Game/Assets/UI/Inventory/Resources/Inventory/`) готовит `tools/menu/prepare_inventory.py`: фон, книга, рамки, часы, ключ, газета и осколок вырезаны из макета, предоставленного Romba4ok; осколки воспоминаний перекрашены из него же; документы, показания, дневник, фотографии и «эхо» нарисованы самим скриптом как временные; револьвер вырезан из снимка собственной модели проекта (`tools/blender/previews/side.png`).
Картинки доски расследования (`Game/Assets/UI/Investigation/Resources/Investigation/`) рисует `tools/menu/prepare_investigation.py`: бумаги, рамка, кнопка, нить, чертёж и временные портреты нарисованы самим скриптом; дерево взято из ambientCG Wood067 (CC0, см. `World/Placeholder/LICENSES.md`), пергамент и гравюра с часовой башней — из картинок инвентаря (макет Romba4ok).
Картинки игрового HUD (`Game/Assets/UI/Hud/Resources/Hud/`) целиком нарисованы скриптом `tools/menu/prepare_hud.py`: из макета `image/hud.png`, предоставленного Romba4ok, взяты только формы, цвета и расположение, пиксели макета не копировались.
Картинки экрана «Время истекло» (`Game/Assets/UI/TimeExpired/Resources/TimeExpired/`) нарезаны скриптом `tools/menu/prepare_time_expired.py` из макета, предоставленного Romba4ok; целый обод собран из дуги того же циферблата. Звуки экрана синтезируются кодом.
Модели револьвера и патронов (`Game/Assets/Art/Weapons/Vanderbilt/`) построены скриптом `tools/blender/vanderbilt_revolver.py` в Blender по концепт-листу «Vanderbilt M.1879».
Модели героя, босса, врагов, людей из сюжета, мебели, предметов (`Game/Assets/Art/Characters/Artur`, `Bosses`, `Enemies`, `Game/Assets/Art/Props/`) и локаций с реквизитом (`Game/Assets/Art/Locations/`) построены скриптами из `tools/blender/` в Blender; локации по образцам дизайна (картинки от участника, в репозиторий не кладутся).
Модель персонажа Reginald Vanderbilt и трости (`Game/Assets/Art/Characters/Reginald/`) построена скриптом `tools/blender/reginald_character.py` в Blender по концепт-листу «Reginald Vanderbilt».
Модель главного героя «Артур (II)» (в ветке художника — финальный босс) и его анимации (`Game/Assets/Art/Characters/Bosses/SecondArtur/`) построены скриптами `tools/blender/arthur_character.py`, `arthur_boss_anim.py` и `arthur_export_unity.py` в Blender по эскизу «Артур (II)»; лицо по фотографии, предоставленной участником команды.

Музыка меню, кабинета и Лондона (`Game/Assets/World/Atmosphere/Resources/Music/`) — собственная композиция, написанная и синтезированная скриптом `tools/music/make_music.py`; чужих записей и сэмплов нет.

Вывески над дверями (`World/Placeholder/Textures/sign_*.png`) рисует `tools/visuals/gen_signs.py` по образцу, присланному Romba4ok.
Окна и разговоры (`Papers/ui_*.png`: рамка, кнопки, портреты Элеоноры, констебля и Первого Артура, предметы, экран концовки) вырезаны скриптом `tools/menu/prepare_windows.py` из макетов, присланных Romba4ok. Отпечаток ладони `palm.png` рисует `tools/visuals/gen_palm.py`.

- Окна документов (`Game/Assets/UI/Documents/Resources/Papers/`) вырезаны скриптом `tools/menu/prepare_papers.py` из макетов, предоставленного Romba4ok.
