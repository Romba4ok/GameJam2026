# Артур (II): финальный босс

Модель и анимации делаются скриптами Blender. В Unity идёт один `Arthur.fbx` и четыре текстуры,
они лежат в `Game/Assets/Art/Characters/Bosses/SecondArtur/`. В `.meta` уже выставлены Humanoid и циклы.

| Файл | Что внутри |
|---|---|
| `Arthur.fbx` | персонаж со скелетом Unity Humanoid. Меши: `Body`, `Hair`, `FacialHair`, `Glasses`. Шесть клипов анимации |
| `Arthur_Eye.png`, `Arthur_Lips.png` | текстуры глаз и губ |
| `Arthur_HairStrands.png`, `Arthur_HairBase.png` | волосы, с прозрачностью (alpha clip) |

## Клипы

| Клип | Длина | Цикл | Что делает |
|---|---|---|---|
| `Arthur_idle` | 5,0 с | да | стоит, дышит, оглядывается |
| `Arthur_walk` | 1,6 с | да | неторопливый шаг, 1,2 м за цикл |
| `Arthur_taunt` | 3,7 с | нет | разводит руки и смеётся |
| `Arthur_shoot` | 3,7 с | нет | три выстрела правой рукой: 1,13 с, 1,79 с и 2,46 с от начала клипа |
| `Arthur_hit` | 1,3 с | нет | отшатывается от удара на полшага назад |
| `Arthur_death` | 4,0 с | нет | падает на колени и оседает |

## Настройки импорта в Unity

- Rig: Animation Type **Humanoid**, Avatar **Create From This Model**.
- Animation: для `Arthur_idle` и `Arthur_walk` включить **Loop Time**.
- Перемещение записано в движение таза. С включённым **Apply Root Motion** у Animator босс сам идёт вперёд в `Arthur_walk` и отшатывается в `Arthur_hit`.
- В `Arthur_death` выключить **Root Transform Position (Y) → Bake Into Pose**, иначе он не опустится на колени.
- Револьвер в клипах нет. Для `Arthur_shoot` прикрепите `Vanderbilt_M1879` к кости `RightHand`.
- Материалы как у Реджинальда: URP/Lit. Волосам включить Alpha Clipping и двустороннюю отрисовку, стёклам очков нужна прозрачность.

## Пересборка

```
blender -b --factory-startup --python arthur_character.py -- <папка FBX> <папка превью>
blender -b --factory-startup --python arthur_export_unity.py -- <папка превью>/arthur.blend <папка FBX>/Arthur.fbx
```

`arthur_boss_anim.py` описывает позы и рендерит видео клипов.
