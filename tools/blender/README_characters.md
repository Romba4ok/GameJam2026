# Герой, босс, Пожиратель времени и предметы

Скрипт `characters.py`, превью `previews/characters_*.png`. Образцов от дизайна ещё нет: сделано по `docs/design/*/prompt.md` и по временным моделям в коде. В игру пока не подключены.

| Модель | Файл | Треугольников | Код, который она заменяет |
|---|---|---|---|
| Артур Блэквуд | `Characters/Artur/Artur.fbx` | ~2.8 тыс. | `PlayerModel.cs`, `Figure.cs` |
| Первый Артур, босс | `Characters/Bosses/FirstArtur.fbx` | ~6.2 тыс. | `Doppelganger.cs` |
| Пожиратель времени | `Characters/Enemies/TimeEater.fbx` | ~53 тыс. (из них ~45 тыс. пряди шерсти) | `TimeEater.cs` |
| Магические карманные часы | `Props/MagicPocketWatch.fbx` | ~2.5 тыс. | 13 отметок, голубое свечение |
| Дверь с часовым замком | `Props/ClockDoor.fbx` | ~2 тыс. | |
| Временной якорь | `Props/TimeAnchor.fbx` | ~1.5 тыс. | `BossAnchor.cs` |

## Для внедрения
- 1 = 1 метр, лицом в +Z, начало координат на полу.
- Артур и босс: `Leg_L/R` (±0.12, 0.8, 0), `Arm_L/R` (±0.34, 1.38, 0), как в `Figure.cs`. Рост Артура 2.05 м с цилиндром. Босс в файле крупнее в 1.07 раза (2.2 м).
  - У Артура пустышка `RevolverSlot` у правой руки: туда револьвер `Vanderbilt_M1879`. Часы на поясе светятся (`CH_MagicBlue`), рядом `Light_Magic`.
  - У босса `Gear_1` (у цилиндра) и `Gear_2` (на груди) крутить вокруг локальной Z (40 и −70 °/с, как в коде).
- Пожиратель времени (по эскизу дизайна): лохматое фиолетовое тело, четыре светящихся глаза, костяной рог, круглая пасть с кольцом зубов и светящейся воронкой, длинные руки и короткие ноги со звериными лапами (по четыре пальца с крючковатыми когтями), на спине цепь с шестерёнкой и карманными часами.
  - Шерсть — пряди-карточки (`*_Fur`) с картинкой волосков `Characters/Enemies/TE_FurStrands.png`: материал `TE_FurCards`, Alpha Clip, видны с обеих сторон (настраивает `tools/unity/ApplyArtMaterials.cs`). Пряди причёсаны вниз и назад. Под шерстью рук и ног — тёмные трубки `TE_FurUnder` с кольцами на сгибах, чтобы при ходьбе руки не вылезали из шерсти.
  - Голая кожа (`TE_FurDark`, `TE_Gum`) с текстурой `T_Skin` из `make_textures.py`: складки, бугорки, поры.
  - Скелет `TE_Rig` (22 кости): `Hips` → `Spine` → `Chest` → `Head`; ноги `Thigh_L/R` → `Shin` → `Foot`; руки `UpperArm_L/R` (от `Chest`) → `Forearm` → `Hand`; пасть `Mouth` и воронка `Swirl` (от `Spine`); веки `Eyelid_0…3`. Все сетки — SkinnedMeshRenderer с плавными весами.
  - Анимации в `Characters/Enemies/Animations`: `TimeEater_Idle` (дыхание, воронка крутится, моргание), `TimeEater_Walk` (шаг с коленями и стопами, 1.1 с на два шага), `TimeEater_Attack` (замах, удар лапами, пасть сжимается). Контроллер `TimeEater.controller`: параметр `Speed` > 0.1 — ходьба, триггер `Attack` — удар. Чтобы они играли в игре, на модель нужен `Animator` с этим контроллером (код игры).
  - Клипы создаёт `tools/unity/TimeEaterAnimations.cs` (как его запустить — в начале файла). После пересборки модели клипы пересоздать.
- Часы: в 3 раза крупнее настоящих, для крупного плана и инвентаря. `Hand_Hour`, `Hand_Minute` крутить вокруг локальной Z; `Lid` открыта, закрыть поворотом на 180° вокруг локальной X.
- Дверь: `ClockDoor_Leaf` открывается вокруг Y (петли слева при взгляде спереди), стрелка замка `ClockDoor_LockHand` крутится вокруг Z. Проём 1.34 × 2.56 м.
- Якорь: `TimeAnchor_Crystal` и `TimeAnchor_Ring_1…3` с точкой вращения в центре кристалла (Y 1.1): кольца крутить, кристалл покачивать.
- Кроме Пожирателя: текстур, UV, скелета и коллайдеров нет. Свечение и прозрачность (`AN_Crystal`) настроить в URP.

## Пересборка
```powershell
& "C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe" -b --factory-startup --python tools/blender/characters.py -- Game/Assets/Art tools/blender/previews
```

## Первый Артур по эскизу
Сделан по листу персонажа «The Thirteenth Hour»: функция `first_artur()` в `characters.py`; Артур и люди из сюжета не изменились.
Тёмно-бордовое кожаное пальто до колен (сзади полы длиннее и отходят назад), воротник-стойка, портупея через левое плечо,
пояс с латунной пряжкой, подсумок и карманные часы, латунная шестерня на груди и большая у цилиндра, цилиндр с широкой
золотой лентой, бледное серо-сиреневое лицо со светлыми глазами и «слезой», перчатки с раструбами, сапоги с отворотом.

Свои материалы `BS_*` и текстуры из `make_textures.py`: `WornLeather` — потёртая кожа со складками (пальто, ремни,
перчатки, сапоги; плитка 0.9 м), `AgedBrass` — латунь с патиной, `Felt` — фетр цилиндра.

![лист](previews/first_artur_sheet.png)
![спереди](previews/first_artur_front.png)
![лицо](previews/first_artur_face.png)
![3/4](previews/first_artur_34.png)
![сзади](previews/first_artur_back.png)

Превью с текстурами, как в Unity:
```powershell
& "C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe" -b --factory-startup --python tools/blender/first_artur_sheet.py -- tools/blender/previews
```

## Люди из сюжета (`npcs.py`)
Каждый собран из той же модели, что и Артур: функция `hero()` из `characters.py` строит тело, голову, руки и ноги, а `npcs.py` только меняет одежду, цвета и добавляет свои детали. Тот же рост, голова и точки вращения `Leg_L/R` (±0.12, 0.8, 0) и `Arm_L/R` (±0.34, 1.38, 0), как в `Person()` из `SceneBuilder.Rooms.cs`. Превью `previews/npcs_*.png`.

| Модель | Файл | Треугольников | Как выглядит |
|---|---|---|---|
| Констебль Эдвард Хейл | `Characters/People/Constable.fbx` | ~3.6 тыс. | Тёмно-синий мундир, шлем-«бобби» со звездой, дежурная повязка, дубинка, фонарь в руке (`Light_Warm`) |
| Элеонора | `Characters/People/Eleanor.fbx` | ~3.6 тыс. | Бордовое платье без ног (как `dress: true`), накидка, шляпка с пером, капли дождя, зонт и ридикюль |
| Свидетель из петли | `Characters/People/Witness.fbx` | ~6 тыс. | Серая больничная рубаха, босой, ремни на запястьях; за ним `Afterimage_1`, `Afterimage_2` — полупрозрачные голубые повторы (`NP_Afterimage`), их можно смещать и мерцать |

```powershell
& "C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe" -b --factory-startup --python tools/blender/npcs.py -- Game/Assets/Art/Characters/People tools/blender/previews
```
