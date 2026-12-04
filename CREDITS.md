# Ресурсы

Временное окружение собирается кодом, звуки синтезируются (`World/Atmosphere/Sounds.cs`). Сторонние текстуры (ambientCG, CC0) и шрифт Old Standard TT (OFL) перечислены в `Game/Assets/World/Placeholder/LICENSES.md`.
Основой проекта служит шаблон Unity Universal 3D.
Картинки журнала заданий (`Game/Assets/UI/Quests/Resources/Quests/`) нарезаны скриптом `tools/menu/prepare_quests.py` из макета `quests.new`, предоставленного Romba4ok, и фона главного меню (разрешены ли джемом такие картинки, нужно подтвердить).
Картинки главного меню и настроек (`Game/Assets/UI/MainMenu/Resources/Menu/`) нарезаны скриптом `tools/menu/prepare.py` из двух макетов, предоставленных Romba4ok. Чем они сгенерированы и разрешает ли такие картинки джем, нужно подтвердить. Шрифт меню Tinos: SIL Open Font License 1.1 (`OFL-Tinos.txt` рядом), источник https://github.com/google/fonts/tree/main/ofl/tinos.
Модели револьвера и патронов (`Game/Assets/Art/Weapons/Vanderbilt/`) построены скриптом `tools/blender/vanderbilt_revolver.py` в Blender с помощью Claude (ИИ) по концепт-листу «Vanderbilt M.1879».
