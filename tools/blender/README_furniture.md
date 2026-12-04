# Мебель и обстановка

Замена временных фигур из `SceneBuilder.Props.cs` и `SceneBuilder.Rooms.cs`. Модели в `Game/Assets/Art/Props/Furniture/`, скрипт `furniture.py`, превью `previews/furniture_*.png`. В игру пока не подключены.

## Как подставлять
- Имена совпадают с функциями SceneBuilder: `Desk`, `Chair`, `Cabinet`, `Bookshelf`, `Crate`, `Barrel`, `Suitcase`, `Bed`, `CoatStand`, `Workbench`, `Screen`, `Gate`, `Door` → `GrandDoor`, `AjarDoor`, `Column`, `Mirror`, `Banner`, `Lamp(post: true)` → `StreetLamp`.
- Размеры те же, что у временных фигур. Начало координат на полу, лицевая сторона в +Z, как у `Node(..., yaw)`. Поэтому достаточно поставить модель в ту же точку с тем же поворотом.
- Масштабируемые: `Crate` 1 м (умножить на `size`), `Bookshelf` 1.6 × 2.4 м (масштаб по X = width/1.6, по Y = height/2.4), `Column` 8.2 м, радиус 0.65.
- Коллайдеров нет: `Solid(...)` из SceneBuilder можно оставить как есть.

## Подвижные части
- `GrandDoor_L`, `GrandDoor_R`: створки, ось у внешнего края (X ±1.5), открывать вокруг Y. Над дверью фонарь с `Light_Warm`.
- `AjarDoor_Hinge`: створка, ось у левого края (−0.54, 0, 0.09), угол приоткрытия задаёт игра.
- `Screen_Leaf_1…3`: створки ширмы.
- `Banner_Cloth`: ткань знамени, качать вокруг X (как `Sway` в игре).
- `Mirror_Crack`: трещина на зеркале, спрятать для целого зеркала.
- `Workbench` и `StreetLamp`: `Light_Warm` у свечи и в фонаре.

## Пересборка
```powershell
& "C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe" -b --factory-startup --python tools/blender/furniture.py -- Game/Assets/Art/Props/Furniture tools/blender/previews
```
