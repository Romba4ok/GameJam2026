# Материалы URP для моделей

Все модели из `Art/Locations`, `Art/Characters` и `Art/Props` уже связаны с готовыми материалами URP из `Game/Assets/Art/Materials/` (170 штук). Ставишь модель в сцену — цвета, металл, свечение и прозрачность уже на месте, руками ничего настраивать не надо.

- Свечение (`_EMISSION`): пламя, лампы, окна, циферблаты, магия, ядро Часового, глаза и трещины. Сила в 0.4 раза от Blender, не больше 4: под блумом этого хватает.
- Прозрачные (`Transparent`): стекло, бутылки, дождь, туман Забытого, кристалл якоря, повторы Свидетеля.
- Связь задана в `.meta` моделей (`externalObjects`), поэтому сохраняется при пересборке FBX.
- У револьвера и патронов свои материалы в `Art/Weapons/Vanderbilt/Materials`, их это не трогает.

## Если поменял цвета в скриптах
1. Собрать материалы из всех скриптов в один файл:
   ```powershell
   python tools/blender/collect_materials.py tools/blender/materials.json
   ```
2. Скопировать `tools/unity/ApplyArtMaterials.cs` во временную папку `Game/Assets/ArtTmpEditor/Editor/`, закрыть редактор Unity и выполнить:
   ```powershell
   & "C:\Program Files\Unity\Hub\Editor\6000.0.62f1\Editor\Unity.exe" -projectPath "$PWD\Game" -executeMethod ApplyArtMaterials.Run -quit -logFile unity.log
   ```
3. Удалить `Game/Assets/ArtTmpEditor` вместе с `.meta`: это не код игры, в репозиторий его не коммитить.

## Экспорт из Blender
`export()` в `location_kit.py` теперь делит многоугольники больше четырёх углов на треугольники. Раньше Unity выбрасывал 236 граней фасадов Лондона после вырезов окон как «самопересекающиеся».
