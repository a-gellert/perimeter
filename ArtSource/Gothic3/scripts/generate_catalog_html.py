#!/usr/bin/env python3
"""Generate a static HTML catalog for the Gothic 3-inspired environment kit.

Run with the system Python (PIL required):
    python ArtSource/Gothic3/scripts/generate_catalog_html.py
"""
from __future__ import annotations

import base64
import json
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
CAT = ROOT / "Catalog"
THUMBS = CAT / "thumbs"
DATA_FILE = CAT / "catalog_data.json"
EXPORTS = ROOT / "Exports" / "EnvironmentPack"
PLAY_MODE = ROOT.parents[1] / "Screenshots"
UNITY_SHOTS = {
    "unity_village": "TaigaPlayableHouses.png",
    "unity_caves": "TaigaCaveInterior.png",
    "unity_gate": "TaigaGateFit.png",
    "unity_door": "TaigaShutterFit.png",
}
UNITY_FOLIAGE = {"G3_Bush_Forest_01", "G3_Bush_Forest_02", "G3_Plant_Grass_01", "G3_Plant_Grass_Dry_01"}

CATEGORY_LABELS = {
    "trees": "Деревья",
    "bushes": "Кусты и трава",
    "rocks": "Камни",
    "cliffs": "Скалы",
    "caves": "Пещеры",
    "buildings": "Постройки",
    "props": "Пропсы",
    "weapons": "Оружие и снасти",
    "arrows": "Стрелы",
}
CATEGORY_ORDER = ["trees", "bushes", "rocks", "cliffs", "caves", "buildings",
                  "props", "weapons", "arrows"]

DISPLAY_ORDER = [
    # hero first, then supporting variants
    "G3_Tree_Oak_Large_01", "G3_Tree_Pine_Tall_01", "G3_Tree_Birch_01",
    "G3_Tree_Beech_01", "G3_Tree_Willow_01", "G3_Tree_Oak_Young_01",
    "G3_Tree_Pine_Young_01", "G3_Tree_Dead_01", "G3_Tree_Dead_Broken_01",
    "G3_Bush_Forest_01", "G3_Bush_Berry_01", "G3_Bush_Flower_01",
    "G3_Bush_Dry_01", "G3_Bush_Forest_02", "G3_Plant_Fern_01",
    "G3_Plant_Grass_01", "G3_Plant_Grass_Dry_01", "G3_Plant_Reed_01",
    "G3_Plant_Wheat_01",
    "G3_Boulder_Large_01", "G3_Boulder_Medium_01", "G3_Rock_Small_01",
    "G3_Rock_Small_02", "G3_Rock_Pile_01", "G3_Rock_Flat_01",
    "G3_Cliff_Wall_01", "G3_Cliff_Spire_01", "G3_Cliff_Arch_01",
    "G3_Cave_Entrance_01", "G3_Cave_Mine_Entrance_01", "G3_Cave_Chamber_01",
    "G3_Cave_Tunnel_01", "G3_Cave_Mine_Support_01", "G3_Cave_Stalagmites_01",
    "G3_Cave_Crystals_01", "G3_Cliff_Overhang_01", "G3_Cliff_Corner_01",
    "G3_Cliff_Stairs_01",
    "G3_Build_Lodge_01", "G3_Build_Hut_01", "G3_Build_Shed_01",
    "G3_Build_Palisade_Gate_01", "G3_Build_Palisade_Straight_01",
    "G3_Build_Palisade_Corner_01", "G3_Build_Watchtower_01",
    "G3_Build_Walkway_01", "G3_Build_Stairs_01", "G3_Build_RuinTower_01",
    "G3_Build_RuinWall_01", "G3_Build_Interior_Room_01",
    "G3_Build_Interior_Wall_01", "G3_Build_Fireplace_01",
    "G3_Build_Table_01", "G3_Build_Bed_01", "G3_Build_Door_01",
    "G3_Build_Ladder_01",
    "G3_Prop_Campfire_01", "G3_Prop_Tent_01", "G3_Prop_Bridge_01",
    "G3_Prop_Well_01", "G3_Prop_Stove_01", "G3_Prop_Cart_01",
    "G3_Prop_Chest_01", "G3_Prop_Signpost_01", "G3_Prop_Bench_01",
    "G3_Prop_Fence_01", "G3_Prop_StandingStone_01", "G3_Prop_RuinPillar_01",
    "G3_Prop_Gravestone_01", "G3_Prop_OreVein_01", "G3_Prop_Log_01",
    "G3_Prop_Stump_01", "G3_Prop_Stump_Oak_Large_01",
    "G3_Prop_Stump_Oak_Young_01", "G3_Prop_Stump_Pine_Tall_01",
    "G3_Prop_Stump_Pine_Young_01", "G3_Prop_Stump_Birch_01",
    "G3_Prop_Stump_Beech_01", "G3_Prop_Stump_Willow_01",
    "G3_Prop_Stump_Dead_01", "G3_Prop_Stump_Dead_Broken_01",
    "G3_Prop_Haystack_01", "G3_Prop_StoneWall_01",
    "G3_Prop_Crate_01", "G3_Prop_Barrel_01", "G3_Prop_Mushrooms_01",
    "G3_Prop_Mushrooms_02", "G3_Prop_Mushrooms_03", "G3_Prop_Mushrooms_04",
    "G3_Prop_Mushrooms_05", "G3_Prop_Flowers_01",
    "G3_Weapon_Bow_01", "G3_Weapon_Crossbow_01", "G3_Weapon_Rifle_01",
    "G3_Weapon_TOZ_01", "G3_Weapon_FishingRod_01",
    "G3_Arrow_Hunting_01", "G3_Arrow_War_01", "G3_Arrow_Fire_01",
    "G3_Quiver_01",
]
ORDER_MAP = {name: i for i, name in enumerate(DISPLAY_ORDER)}

TITLES = {
    "G3_Arrow_Fire_01": "Огненная стрела",
    "G3_Arrow_Hunting_01": "Охотничья стрела",
    "G3_Arrow_War_01": "Боевая стрела",
    "G3_Boulder_Large_01": "Крупный валун",
    "G3_Boulder_Medium_01": "Средний валун",
    "G3_Bush_Berry_01": "Ягодный куст",
    "G3_Bush_Dry_01": "Сухой куст",
    "G3_Bush_Flower_01": "Цветущий куст",
    "G3_Bush_Forest_01": "Лесной куст",
    "G3_Bush_Forest_02": "Малый лесной куст",
    "G3_Cliff_Arch_01": "Скальная арка",
    "G3_Cliff_Spire_01": "Скальный шпиль",
    "G3_Cliff_Wall_01": "Скальная стена",
    "G3_Plant_Fern_01": "Папоротник",
    "G3_Plant_Grass_01": "Трава",
    "G3_Plant_Grass_Dry_01": "Сухая трава",
    "G3_Plant_Reed_01": "Камыш",
    "G3_Prop_Bench_01": "Скамья",
    "G3_Prop_Campfire_01": "Костёр с котлом",
    "G3_Prop_Cart_01": "Телега",
    "G3_Prop_Fence_01": "Забор",
    "G3_Prop_Flowers_01": "Лесные цветы",
    "G3_Prop_Gravestone_01": "Надгробие",
    "G3_Prop_Log_01": "Бревно с грибами",
    "G3_Prop_Mushrooms_01": "Боровик",
    "G3_Prop_Mushrooms_02": "Мухомор",
    "G3_Prop_Mushrooms_03": "Опята на бревне",
    "G3_Prop_Mushrooms_04": "Гриб-зонтик",
    "G3_Prop_Mushrooms_05": "Чернильный гриб",
    "G3_Prop_Stove_01": "Буржуйка",
    "G3_Prop_Chest_01": "Сундук",
    "G3_Prop_Bridge_01": "Мостик",
    "G3_Prop_Crate_01": "Ящик",
    "G3_Prop_Barrel_01": "Бочка",
    "G3_Prop_Haystack_01": "Стог сена",
    "G3_Prop_StoneWall_01": "Каменная стена",
    "G3_Plant_Wheat_01": "Пшеница",
    "G3_Prop_OreVein_01": "Рудный выход",
    "G3_Prop_RuinPillar_01": "Руинная колонна",
    "G3_Prop_Signpost_01": "Указатель",
    "G3_Prop_StandingStone_01": "Стоячий камень",
    "G3_Prop_Stump_01": "Пень",
    "G3_Prop_Stump_Oak_Large_01": "Пень крупного дуба",
    "G3_Prop_Stump_Oak_Young_01": "Пень молодого дуба",
    "G3_Prop_Stump_Pine_Tall_01": "Пень высокой сосны",
    "G3_Prop_Stump_Pine_Young_01": "Пень молодой сосны",
    "G3_Prop_Stump_Birch_01": "Пень берёзы",
    "G3_Prop_Stump_Beech_01": "Пень бука",
    "G3_Prop_Stump_Willow_01": "Пень ивы",
    "G3_Prop_Stump_Dead_01": "Пень сухого дерева",
    "G3_Prop_Stump_Dead_Broken_01": "Пень сломанного дерева",
    "G3_Prop_Tent_01": "Палатка",
    "G3_Prop_Well_01": "Колодец",
    "G3_Quiver_01": "Колчан",
    "G3_Rock_Flat_01": "Плоская скала",
    "G3_Rock_Pile_01": "Нагромождение камней",
    "G3_Rock_Small_01": "Малый камень",
    "G3_Rock_Small_02": "Камень",
    "G3_Tree_Beech_01": "Бук",
    "G3_Tree_Birch_01": "Берёза",
    "G3_Tree_Dead_01": "Сухое дерево",
    "G3_Tree_Dead_Broken_01": "Сломанный ствол",
    "G3_Tree_Oak_Large_01": "Крупный дуб",
    "G3_Tree_Oak_Young_01": "Молодой дуб",
    "G3_Tree_Pine_Tall_01": "Высокая сосна",
    "G3_Tree_Pine_Young_01": "Молодая сосна",
    "G3_Tree_Willow_01": "Ива",
    # caves and cliffs
    "G3_Cave_Entrance_01": "Вход в пещеру",
    "G3_Cave_Tunnel_01": "Пещерный тоннель",
    "G3_Cave_Chamber_01": "Пещерный зал",
    "G3_Cave_Mine_Entrance_01": "Вход в шахту",
    "G3_Cave_Mine_Support_01": "Крепь шахты",
    "G3_Cliff_Overhang_01": "Скальный навес",
    "G3_Cliff_Corner_01": "Скала — угол",
    "G3_Cliff_Stairs_01": "Скальная лестница",
    "G3_Cave_Stalagmites_01": "Сталагмиты",
    "G3_Cave_Crystals_01": "Кристаллы в породе",
    # construction kit
    "G3_Build_Palisade_Straight_01": "Частокол — секция",
    "G3_Build_Palisade_Corner_01": "Частокол — угол",
    "G3_Build_Palisade_Gate_01": "Ворота частокола",
    "G3_Build_Watchtower_01": "Сторожевая башня",
    "G3_Build_Walkway_01": "Настил на стене",
    "G3_Build_Stairs_01": "Деревянные ступени",
    "G3_Build_Lodge_01": "Длинный дом",
    "G3_Build_Hut_01": "Хижина",
    "G3_Build_Shed_01": "Навес-сарай",
    "G3_Build_RuinTower_01": "Руинная башня",
    "G3_Build_RuinWall_01": "Руинная арка",
    "G3_Build_Interior_Room_01": "Интерьер — комната",
    "G3_Build_Interior_Wall_01": "Интерьерная стена",
    "G3_Build_Fireplace_01": "Каменный камин",
    "G3_Build_Table_01": "Стол со скамьями",
    "G3_Build_Bed_01": "Кровать с соломенным матрасом",
    "G3_Build_Door_01": "Дверь с рамой",
    "G3_Build_Ladder_01": "Лестница-стремянка",
    # weapons and fishing gear
    "G3_Weapon_Bow_01": "Лук",
    "G3_Weapon_Crossbow_01": "Арбалет",
    "G3_Weapon_Rifle_01": "Кремнёвая винтовка",
    "G3_Weapon_FishingRod_01": "Удочка",
    "G3_Weapon_TOZ_01": "Двустволка ТОЗ",
}

DESCRIPTIONS = {
    "G3_Arrow_Fire_01": "Стрела с тлеющим наконечником и тёмным оперением.",
    "G3_Arrow_Hunting_01": "Лёгкая охотничья стрела с узким железным наконечником.",
    "G3_Arrow_War_01": "Боевая стрела с широким наконечником и светлым оперением.",
    "G3_Boulder_Large_01": "Крупный валун с камнями-спутниками и мхом на вершине.",
    "G3_Boulder_Medium_01": "Средний гранёный валун для лесных завалов.",
    "G3_Bush_Berry_01": "Куст с мелкими ягодами и густой листвой.",
    "G3_Bush_Dry_01": "Сухой колючий куст для опушек и пустошей.",
    "G3_Bush_Flower_01": "Цветущий куст со светлыми цветами.",
    "G3_Bush_Forest_01": "Плотный лесной куст с тёмной листвой.",
    "G3_Bush_Forest_02": "Малый лесной куст для заполнения подлеска.",
    "G3_Cliff_Arch_01": "Скальная арка-ориентир для входа в ущелье.",
    "G3_Cliff_Spire_01": "Высокий скальный шпиль с мшистыми уступами.",
    "G3_Cliff_Wall_01": "Протяжённая скальная стена для горных гряд.",
    "G3_Plant_Fern_01": "Папоротник для тенистых и влажных мест.",
    "G3_Plant_Grass_01": "Пучок зелёной травы для быстрого заполнения земли.",
    "G3_Plant_Grass_Dry_01": "Пучок сухой травы для осенних и степных зон.",
    "G3_Plant_Reed_01": "Камыш для берегов, болот и мелководья.",
    "G3_Prop_Bench_01": "Простая деревянная скамья для лагеря.",
    "G3_Prop_Campfire_01": "Костёр с каменным кольцом, треногой и котлом.",
    "G3_Prop_Cart_01": "Деревянная телега с четырьмя колёсами и ручками.",
    "G3_Prop_Fence_01": "Секция деревянного забора для лагеря или деревни.",
    "G3_Prop_Flowers_01": "Кластер лесных цветов для лугов и опушек.",
    "G3_Prop_Gravestone_01": "Надгробие с крестом и мхом.",
    "G3_Prop_Log_01": "Старое бревно с грибами, мхом и обломанными ветками.",
    "G3_Prop_Mushrooms_01": "Одиночный боровик с толстой ножкой и коричневой шляпкой.",
    "G3_Prop_Mushrooms_02": "Одиночный красный мухомор с белыми крапинами и юбочкой на ножке.",
    "G3_Prop_Mushrooms_03": "Одиночный опёнок с тонкой ножкой и небольшой шляпкой.",
    "G3_Prop_Mushrooms_04": "Одиночный высокий гриб-зонтик с широкой светлой шляпкой.",
    "G3_Prop_Mushrooms_05": "Одиночный тёмный чернильный гриб с конической шляпкой.",
    "G3_Prop_Stove_01": "Чугунная печь-буржуйка с топкой, колосниками, дверцей и дымоходом.",
    "G3_Prop_Chest_01": "Деревянный сундук с изогнутой крышкой, железными полосами и замком.",
    "G3_Prop_Bridge_01": "Небольшой деревянный мостик с перилами и каменными опорами.",
    "G3_Prop_Crate_01": "Деревянный ящик с железными уголками.",
    "G3_Prop_Barrel_01": "Дубовая бочка с железными обручами.",
    "G3_Prop_Haystack_01": "Стог сена с деревянным шестом.",
    "G3_Prop_StoneWall_01": "Секция низкой каменной стены с мхом.",
    "G3_Plant_Wheat_01": "Плотный пучок спелой пшеницы на alpha-картах.",
    "G3_Prop_OreVein_01": "Рудный выход с кристаллами для шахт и пещер.",
    "G3_Prop_RuinPillar_01": "Руинная колонна с обломанной вершиной.",
    "G3_Prop_Signpost_01": "Деревянный указатель с двумя досками.",
    "G3_Prop_StandingStone_01": "Стоячий камень с рунами и камнями у основания.",
    "G3_Prop_Stump_01": "Пень с корнями, мхом и годовыми кольцами на срезе.",
    "G3_Prop_Stump_Oak_Large_01": "Пень крупного дуба под диаметр ствола, с корнями и годовыми кольцами.",
    "G3_Prop_Stump_Oak_Young_01": "Пень молодого дуба с корнями и кольцами.",
    "G3_Prop_Stump_Pine_Tall_01": "Пень высокой сосны с характерной корой и корнями.",
    "G3_Prop_Stump_Pine_Young_01": "Пень молодой сосны с корнями.",
    "G3_Prop_Stump_Birch_01": "Пень берёзы со светлой корой и годовыми кольцами.",
    "G3_Prop_Stump_Beech_01": "Пень бука с корнями и мхом.",
    "G3_Prop_Stump_Willow_01": "Пень ивы с корнями и мхом.",
    "G3_Prop_Stump_Dead_01": "Пень сухого дерева с тёмной корой и кольцами.",
    "G3_Prop_Stump_Dead_Broken_01": "Низкий пень сломанного дерева с тёмной корой.",
    "G3_Prop_Tent_01": "Походная палатка с деревянным каркасом и лежаком.",
    "G3_Prop_Well_01": "Колодец с каменным кольцом, навесом и ведром.",
    "G3_Quiver_01": "Колчан с тремя стрелами и кожаными ремнями.",
    "G3_Rock_Flat_01": "Плоская скальная плита для троп и уступов.",
    "G3_Rock_Pile_01": "Нагромождение камней для завалов и осыпей.",
    "G3_Rock_Small_01": "Малый камень, покрытый мхом.",
    "G3_Rock_Small_02": "Камень среднего размера для лесной подстилки.",
    "G3_Tree_Beech_01": "Бук с округлой кроной и светлой листвой.",
    "G3_Tree_Birch_01": "Берёза с белой корой и воздушной кроной.",
    "G3_Tree_Dead_01": "Сухое дерево с изогнутыми ветвями.",
    "G3_Tree_Dead_Broken_01": "Сломанный сухой ствол для бурелома.",
    "G3_Tree_Oak_Large_01": "Крупный дуб с широкой кроной, массивным стволом и корнями.",
    "G3_Tree_Oak_Young_01": "Молодой дуб для подлеска и опушек.",
    "G3_Tree_Pine_Tall_01": "Высокая сосна с неправильными ярусами и пучками хвои.",
    "G3_Tree_Pine_Young_01": "Молодая сосна с густой неправильной хвоей.",
    "G3_Tree_Willow_01": "Ива с поникшими ветвями для сырых низин.",
    "G3_Cave_Entrance_01": "Вход в пещеру в скальной массе: тёмный проход, каменный пол и обломки у входа.",
    "G3_Cave_Tunnel_01": "Модульный пещерный тоннель с настоящим сквозным проходом и каменным полом.",
    "G3_Cave_Chamber_01": "Пещерный зал с озерцом, сталагмитами, сталактитами и кристаллами.",
    "G3_Cave_Mine_Entrance_01": "Вход в шахту с деревянной крепью, рельсами, вагонеткой и рудой.",
    "G3_Cave_Mine_Support_01": "Деревянная крепь шахты со стойками, перекладиной и раскосами.",
    "G3_Cliff_Overhang_01": "Скальный навес с опорным столбом и обломками у основания.",
    "G3_Cliff_Corner_01": "Угловая скальная гряда для ущелий и скальных стен.",
    "G3_Cliff_Stairs_01": "Вырубленная в скале лестница с каменными ступенями и бортами.",
    "G3_Cave_Stalagmites_01": "Кластер сталагмитов для пещер, гротов и подземелий.",
    "G3_Cave_Crystals_01": "Кристаллический выход в породе с тёплым свечением.",
    "G3_Build_Palisade_Straight_01": "Секция частокола из заострённых брёвен с поперечинами.",
    "G3_Build_Palisade_Corner_01": "Угловая секция частокола с усиленным угловым столбом.",
    "G3_Build_Palisade_Gate_01": "Ворота с двумя створками, железными кольцами и навесом.",
    "G3_Build_Watchtower_01": "Сторожевая башня на четырёх опорах с настилом, перилами, лестницей и крышей.",
    "G3_Build_Walkway_01": "Поднятый деревянный настил с перилами для стены или перехода.",
    "G3_Build_Stairs_01": "Деревянные ступени со стрингерами и поручнем.",
    "G3_Build_Lodge_01": "Длинный дом с каменным цоколем, фахверком, двускатной крышей и трубой.",
    "G3_Build_Hut_01": "Небольшая хижина с фахверком, соломенной крышей, дверью и окном.",
    "G3_Build_Shed_01": "Открытый навес с односкатной крышей, поленницей и верстаком.",
    "G3_Build_RuinTower_01": "Круглая каменная башня с проломами, бойницами и обрушенным верхом.",
    "G3_Build_RuinWall_01": "Руинная стена с полуциркульной аркой, замковым камнем и осыпью.",
    "G3_Build_Interior_Room_01": "Разрез комнаты: каменный пол, фахверковые стены, камин, стол и кровать с соломенным матрасом.",
    "G3_Build_Interior_Wall_01": "Модульная стена с дверным проёмом, фахверком и приоткрытой дверью.",
    "G3_Build_Fireplace_01": "Каменный камин с топкой, дымоходом и тлеющими углями.",
    "G3_Build_Table_01": "Дубовый стол со скамьями и деревянной посудой.",
    "G3_Build_Bed_01": "Деревянная кровать в духе Gothic 3: соломенный матрас, льняная простыня, шерстяное одеяло, подушка и меховой плед.",
    "G3_Build_Door_01": "Дверь с рамой, порогом, железными петлями и кольцом.",
    "G3_Build_Ladder_01": "Приставная деревянная лестница с железными креплениями.",
    "G3_Weapon_Bow_01": "Деревянный лук с кожаной рукоятью, тетивой и роговыми наконечниками.",
    "G3_Weapon_Crossbow_01": "Арбалет с деревянным ложем, стальными плечами, стременем и заряженным болтом.",
    "G3_Weapon_Rifle_01": "Кремнёвая винтовка с деревянным ложем, стволом, замком и ремнём.",
    "G3_Weapon_FishingRod_01": "Удочка с катушкой, леской, поплавком и крючком.",
    "G3_Weapon_TOZ_01": "Двуствольное ружьё ТОЗ с деревянным прикладом и двумя стволами.",
}


UNITY_CARDS = {
    "G3_Gate_Gabled": ("Ворота заставы", "Навес из досок с двумя скатами, выровненными по фронтону заставы."),
    "Taiga_Arrow": ("Стрела", "Игровая стрела с деревянным древком, оперением и железным наконечником."),
    "Taiga_Bed": ("Кровать смотрителя", "Кровать с изголовьем, матрасом и одеялом. В Unity открывает диалог сна."),
    "Taiga_Bolt": ("Арбалетный болт", "Короткий арбалетный болт, который появляется при выстреле."),
    "Taiga_Cave": ("Природная пещера", "Открытый вход, проходимый тоннель и расширение со сталактитами."),
    "Taiga_DoorLeaf": ("Дверное полотно", "Дощатая дверь с железными накладками. В Unity открывается на петле по E."),
    "Taiga_FieldAxe": ("Походный топор", "Топор с деревянной рукоятью в кожаной обмотке."),
    "Taiga_HuntingBow": ("Охотничий лук", "Деревянный лук. В игре плечи сгибаются, а тетива и стрела движутся при натяжении."),
    "Taiga_HuntingRifle": ("Охотничье ружьё", "Игровая модель ружья с деревянным прикладом и металлическим стволом."),
    "Taiga_Hut": ("Изба", "Вход, пол и остеклённые окна. Ставни вынесены за зону поворота двери."),
    "Taiga_Lodge": ("Дом смотрителя", "Большой дом с остеклением, свободным дверным проёмом и деревянным полом."),
    "Taiga_Mine": ("Старая шахта", "Укреплённый вход, рельсы и проходимый тоннель с деревянными опорами."),
    "Taiga_ReelRod": ("Удочка с катушкой", "Удилище с катушкой и направляющими. Леска и поплавок движутся при забросе в Unity."),
    "Taiga_StockCrossbow": ("Арбалет", "Деревянный арбалет. Тетива и болт управляются игровым контроллером Unity."),
    "Taiga_Workshop": ("Мастерская", "Мастерская с односкатной крышей, верстаком, стеклом и дверью."),
}


def convert_images(data: list[dict]) -> None:
    THUMBS.mkdir(parents=True, exist_ok=True)
    converted = 0
    for item in data:
        name = item["name"]
        png = THUMBS / (name + ".png")
        webp = THUMBS / (name + ".webp")
        if not png.exists():
            if not webp.exists():
                print("MISSING THUMBNAIL:", png)
            continue
        img = Image.open(png).convert("RGBA")
        img.thumbnail((640, 640), Image.LANCZOS)
        img.save(webp, "WEBP", quality=88, method=6)
        converted += 1
    print("converted thumbnails:", converted)

    hero_src = EXPORTS / "EnvironmentKit_Diorama.png"
    if hero_src.exists():
        hero = Image.open(hero_src).convert("RGB")
        hero.thumbnail((1600, 1600), Image.LANCZOS)
        hero.save(CAT / "hero.webp", "WEBP", quality=88, method=6)
        print("wrote hero.webp", hero.size)
    camp_src = EXPORTS / "EnvironmentKit_Camp.png"
    if camp_src.exists():
        camp = Image.open(camp_src).convert("RGB")
        camp.thumbnail((1200, 1200), Image.LANCZOS)
        camp.save(CAT / "camp.webp", "WEBP", quality=88, method=6)
        print("wrote camp.webp", camp.size)
    for name, filename in (("village", "Preview_Village.png"),
                           ("caves", "Preview_Caves.png")):
        src = EXPORTS / filename
        if src.exists():
            img = Image.open(src).convert("RGB")
            img.thumbnail((1200, 1200), Image.LANCZOS)
            img.save(CAT / (name + ".webp"), "WEBP", quality=88, method=6)
            print("wrote", name + ".webp", img.size)
    for name, filename in UNITY_SHOTS.items():
        raw = PLAY_MODE / filename
        if not raw.is_file():
            continue
        with Image.open(raw) as source:
            img = source.convert("RGB")
        img.thumbnail((1200, 1200), Image.LANCZOS)
        img.save(CAT / (name + ".webp"), "WEBP", quality=86, method=6)


def merge_data(data: list[dict]) -> list[dict]:
    merged = []
    for item in data:
        name = item["name"]
        cat = item["category"]
        item = dict(item)
        item["title"], item["description"] = UNITY_CARDS.get(name, (TITLES.get(name, name), DESCRIPTIONS.get(name, "")))
        if name in UNITY_FOLIAGE:
            item["unity"] = True
        item["category_label"] = CATEGORY_LABELS.get(cat, cat)
        item["category_order"] = CATEGORY_ORDER.index(cat) if cat in CATEGORY_ORDER else 99
        item["display_order"] = ORDER_MAP.get(name, 999)
        item["height"] = item["dims"][2]
        item["thumb"] = "thumbs/" + name + ".webp"
        item.pop("image", None)
        merged.append(item)
    merged.sort(key=lambda a: (a["category_order"], a["display_order"], a["name"]))
    return merged


def build_html(data: list[dict]) -> str:
    total_faces = sum(a["faces"] for a in data)
    total_verts = sum(a["verts"] for a in data)
    cat_counts = {c: sum(1 for a in data if a["category"] == c) for c in CATEGORY_ORDER}
    data_json = json.dumps(data, ensure_ascii=False)
    cat_json = json.dumps(CATEGORY_LABELS, ensure_ascii=False)
    order_json = json.dumps(CATEGORY_ORDER, ensure_ascii=False)

    html = r"""<!doctype html>
<html lang="ru">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<link rel="icon" href="data:,">
<title>Gothic 3 · Environment Kit — каталог моделей</title>
<style>
:root{
  --bg:#0a0e08;
  --bg2:#0f150c;
  --panel:#151c10;
  --panel2:#1c2617;
  --line:rgba(201,164,92,.20);
  --line2:rgba(201,164,92,.42);
  --gold:#c9a45c;
  --gold2:#e8cb91;
  --text:#eae4d3;
  --muted:#9aa38c;
  --green:#7e9c57;
  --danger:#c86b4e;
  --shadow:0 24px 60px rgba(0,0,0,.45);
  --radius:16px;
}
*{box-sizing:border-box}
html{scroll-behavior:smooth}
body{
  margin:0;
  color:var(--text);
  font-family:"Segoe UI",Roboto,Arial,sans-serif;
  background:
    radial-gradient(1100px 620px at 12% -10%, rgba(78,108,55,.24), transparent 60%),
    radial-gradient(900px 520px at 100% 0%, rgba(141,104,47,.12), transparent 60%),
    var(--bg);
  min-height:100vh;
}
body::before{
  content:"";
  position:fixed;
  inset:0;
  pointer-events:none;
  z-index:0;
  opacity:.35;
  background-image:
    repeating-linear-gradient(0deg, rgba(255,255,255,.012) 0 1px, transparent 1px 3px),
    repeating-linear-gradient(90deg, rgba(0,0,0,.02) 0 1px, transparent 1px 4px);
  mix-blend-mode:overlay;
}
a{color:var(--gold2);text-decoration:none}
a:hover{text-decoration:underline}
button,input,select{font:inherit}
button{color:inherit}
.shell{position:relative;z-index:1}
.hero{
  position:relative;
  min-height:560px;
  display:flex;
  align-items:flex-end;
  background:
    linear-gradient(90deg, rgba(6,10,5,.96) 0%, rgba(6,10,5,.78) 34%, rgba(6,10,5,.30) 66%, rgba(6,10,5,.55) 100%),
    linear-gradient(0deg, var(--bg) 0%, transparent 38%),
    url("hero.webp") center 48% / cover no-repeat;
  border-bottom:1px solid var(--line);
}
.hero-inner{
  width:min(1280px, calc(100% - 40px));
  margin:0 auto;
  padding:84px 0 56px;
}
.eyebrow{
  display:inline-flex;
  align-items:center;
  gap:10px;
  font-size:12px;
  letter-spacing:.22em;
  text-transform:uppercase;
  color:var(--gold);
  border:1px solid var(--line2);
  background:rgba(12,17,9,.55);
  padding:8px 12px;
  border-radius:999px;
  backdrop-filter:blur(8px);
}
.eyebrow::before{
  content:"";
  width:7px;height:7px;border-radius:50%;
  background:var(--gold);
  box-shadow:0 0 14px rgba(201,164,92,.9);
}
h1{
  font-family:Georgia,"Times New Roman",serif;
  font-weight:600;
  font-size:clamp(42px,6.2vw,78px);
  line-height:1.02;
  margin:22px 0 16px;
  letter-spacing:-.02em;
  background:linear-gradient(180deg,#f7edd6 0%,#d9bd82 55%,#a98643 100%);
  -webkit-background-clip:text;
  background-clip:text;
  color:transparent;
  text-shadow:0 18px 40px rgba(0,0,0,.25);
}
.hero p.lead{
  max-width:720px;
  margin:0;
  color:#cfd4c2;
  font-size:clamp(15px,1.4vw,18px);
  line-height:1.65;
}
.hero p.lead strong{color:var(--gold2);font-weight:600}
.hero-stats{
  display:grid;
  grid-template-columns:repeat(4,minmax(0,1fr));
  gap:12px;
  max-width:780px;
  margin:28px 0 0;
}
.stat{
  border:1px solid var(--line);
  background:rgba(12,17,9,.58);
  border-radius:12px;
  padding:12px 14px;
  backdrop-filter:blur(8px);
}
.stat b{
  display:block;
  font-family:Georgia,serif;
  font-size:24px;
  color:var(--gold2);
  font-weight:600;
  line-height:1.1;
}
.stat span{font-size:11px;letter-spacing:.09em;text-transform:uppercase;color:var(--muted)}
.hero-actions{display:flex;flex-wrap:wrap;gap:10px;margin-top:26px}
.btn{
  display:inline-flex;
  align-items:center;
  gap:9px;
  border:1px solid var(--line2);
  border-radius:10px;
  padding:11px 16px;
  background:rgba(22,29,17,.72);
  color:var(--text);
  cursor:pointer;
  transition:transform .18s ease, background .18s ease, border-color .18s ease;
  font-size:14px;
}
.btn:hover{transform:translateY(-1px);background:rgba(36,47,27,.9);border-color:var(--gold);text-decoration:none}
.btn.primary{background:linear-gradient(180deg,#d5b571,#a9843c);color:#1a160d;border-color:#e3c98f;font-weight:700}
.btn.primary:hover{background:linear-gradient(180deg,#e4c787,#bb9550)}
.btn svg{width:16px;height:16px;flex:none}

.toolbar-wrap{
  position:sticky;
  top:0;
  z-index:30;
  backdrop-filter:blur(16px);
  background:rgba(9,13,8,.82);
  border-bottom:1px solid var(--line);
}
.toolbar{
  width:min(1280px, calc(100% - 40px));
  margin:0 auto;
  padding:14px 0;
  display:flex;
  align-items:center;
  gap:14px;
  flex-wrap:wrap;
}
.search{
  position:relative;
  flex:1 1 280px;
  min-width:220px;
}
.search svg{
  position:absolute;
  left:13px;top:50%;transform:translateY(-50%);
  width:17px;height:17px;opacity:.55;pointer-events:none;
}
.search input{
  width:100%;
  border:1px solid var(--line);
  background:#10160c;
  color:var(--text);
  border-radius:10px;
  padding:11px 14px 11px 40px;
  outline:none;
  transition:border-color .18s ease, box-shadow .18s ease;
}
.search input::placeholder{color:#6f7966}
.search input:focus{border-color:var(--gold);box-shadow:0 0 0 3px rgba(201,164,92,.13)}
.chips{display:flex;gap:7px;flex-wrap:wrap}
.chip{
  border:1px solid var(--line);
  background:rgba(20,27,15,.75);
  color:#c8cdbb;
  border-radius:999px;
  padding:8px 12px;
  cursor:pointer;
  font-size:13px;
  transition:all .18s ease;
  white-space:nowrap;
}
.chip small{opacity:.55;margin-left:5px;font-size:11px}
.chip:hover{border-color:var(--line2);color:var(--text)}
.chip.active{
  background:linear-gradient(180deg,#d5b571,#a9843c);
  border-color:#e3c98f;
  color:#1b170d;
  font-weight:700;
}
.chip.active small{opacity:.7}
.sort{
  border:1px solid var(--line);
  background:#10160c;
  color:var(--text);
  border-radius:10px;
  padding:10px 12px;
  outline:none;
  cursor:pointer;
}
.sort:focus{border-color:var(--gold)}
.count{
  color:var(--muted);
  font-size:13px;
  margin-left:auto;
  white-space:nowrap;
}

main{width:min(1280px, calc(100% - 40px));margin:0 auto;padding:34px 0 80px}
.intro{
  display:grid;
  grid-template-columns:1.4fr .9fr;
  gap:28px;
  align-items:center;
  margin:4px 0 34px;
  padding:22px 24px;
  border:1px solid var(--line);
  background:linear-gradient(135deg, rgba(27,36,20,.72), rgba(12,17,9,.5));
  border-radius:var(--radius);
}
.intro h2{
  font-family:Georgia,serif;
  font-size:clamp(22px,2.4vw,30px);
  font-weight:600;
  margin:0 0 8px;
  color:var(--gold2);
}
.intro p{margin:0;color:#bfc5b4;line-height:1.6;font-size:14px}
.intro p b{color:var(--text);font-weight:600}
.intro-visual{
  position:relative;
  border-radius:12px;
  overflow:hidden;
  border:1px solid var(--line);
  aspect-ratio:16/9;
  background:#0c1108;
}
.intro-visual img{width:100%;height:100%;object-fit:cover;display:block;opacity:.92}
.intro-visual span{
  position:absolute;left:10px;bottom:10px;
  background:rgba(5,8,4,.72);
  border:1px solid var(--line);
  border-radius:7px;
  padding:5px 8px;
  font-size:11px;
  color:#d9d2bf;
  letter-spacing:.04em;
}
.location-row{
  display:grid;
  grid-template-columns:1fr 1fr;
  gap:20px;
  margin:0 0 34px;
}
.location{
  position:relative;
  border:1px solid var(--line);
  border-radius:12px;
  overflow:hidden;
  aspect-ratio:16/9;
  background:#0c1108;
}
.location img{width:100%;height:100%;object-fit:cover;display:block;opacity:.94}
.location span{
  position:absolute;left:10px;bottom:10px;
  background:rgba(5,8,4,.72);
  border:1px solid var(--line);
  border-radius:7px;
  padding:5px 8px;
  font-size:11px;
  color:#d9d2bf;
  letter-spacing:.04em;
}

.grid{
  display:grid;
  grid-template-columns:repeat(auto-fill,minmax(255px,1fr));
  gap:20px;
}
.card{
  position:relative;
  border:1px solid var(--line);
  border-radius:var(--radius);
  overflow:hidden;
  background:linear-gradient(180deg,var(--panel2),var(--panel));
  cursor:pointer;
  transition:transform .22s ease, border-color .22s ease, box-shadow .22s ease;
  outline:none;
}
.card:hover,.card:focus-visible{
  transform:translateY(-5px);
  border-color:var(--line2);
  box-shadow:var(--shadow);
}
.card:focus-visible{box-shadow:0 0 0 3px rgba(201,164,92,.25), var(--shadow)}
.thumb{
  position:relative;
  aspect-ratio:1/1;
  background:
    radial-gradient(circle at 50% 30%, rgba(95,126,70,.24), rgba(6,9,5,0) 62%),
    linear-gradient(180deg,#1b2416 0%,#0d120a 100%);
  overflow:hidden;
}
.thumb::after{
  content:"";
  position:absolute;
  left:16%;right:16%;bottom:8%;
  height:10%;
  border-radius:50%;
  background:radial-gradient(ellipse at center, rgba(0,0,0,.55), transparent 70%);
  filter:blur(4px);
  opacity:.75;
  pointer-events:none;
}
.thumb img{
  position:relative;
  z-index:1;
  width:100%;height:100%;
  object-fit:contain;
  padding:7%;
  filter:drop-shadow(0 18px 22px rgba(0,0,0,.55));
  transition:transform .35s ease;
}
.card:hover .thumb img{transform:scale(1.045) translateY(-2px)}
.badge-cat{
  position:absolute;
  top:10px;left:10px;
  z-index:3;
  font-size:10px;
  letter-spacing:.08em;
  text-transform:uppercase;
  color:#e7ddc5;
  background:rgba(7,10,6,.72);
  border:1px solid var(--line);
  border-radius:6px;
  padding:4px 7px;
  backdrop-filter:blur(6px);
}
.badge-3d{
  position:absolute;
  top:10px;right:10px;
  z-index:3;
  font-size:10px;
  letter-spacing:.12em;
  font-weight:700;
  color:#19150c;
  background:linear-gradient(180deg,#dfc48b,#b28d47);
  border-radius:5px;
  padding:4px 7px;
  box-shadow:0 4px 12px rgba(0,0,0,.3);
}
.thumb-name{
  position:absolute;
  z-index:3;
  left:9px;right:9px;bottom:9px;
  overflow:hidden;
  text-overflow:ellipsis;
  white-space:nowrap;
  font-family:ui-monospace,SFMono-Regular,Consolas,"Liberation Mono",monospace;
  font-size:11px;
  letter-spacing:.01em;
  color:#f5ecd8;
  background:rgba(6,9,5,.82);
  border:1px solid rgba(201,164,92,.40);
  border-radius:6px;
  padding:6px 8px;
  backdrop-filter:blur(6px);
}
.card-body{padding:13px 14px 15px}
.card-body h3{
  margin:0 0 5px;
  font-family:Georgia,serif;
  font-size:19px;
  font-weight:600;
  color:#f1ead8;
  line-height:1.2;
}
.card-body .desc{
  margin:0 0 11px;
  color:#aeb6a0;
  font-size:12.5px;
  line-height:1.45;
  min-height:36px;
}
.mini-stats{display:flex;gap:6px;flex-wrap:wrap}
.pill{
  font-size:10.5px;
  color:#b9c0aa;
  border:1px solid rgba(255,255,255,.07);
  background:rgba(255,255,255,.035);
  border-radius:999px;
  padding:3px 7px;
  white-space:nowrap;
}
.pill b{color:#e3d7bd;font-weight:600}
.empty{
  grid-column:1/-1;
  padding:70px 20px;
  text-align:center;
  border:1px dashed var(--line);
  border-radius:var(--radius);
  color:var(--muted);
}
.file-warning{
  margin:0 0 24px;
  padding:13px 16px;
  border:1px solid rgba(201,164,92,.45);
  border-radius:12px;
  background:linear-gradient(135deg, rgba(70,58,28,.35), rgba(30,38,20,.35));
  color:#d9d2bf;
  font-size:13px;
  line-height:1.55;
}
.file-warning b{color:var(--gold2)}
.file-warning code{font-family:ui-monospace,Consolas,monospace;color:#f0e4c8;font-size:12px}

footer{
  border-top:1px solid var(--line);
  background:rgba(7,10,6,.72);
  position:relative;
  z-index:1;
}
.footer-inner{
  width:min(1280px, calc(100% - 40px));
  margin:0 auto;
  padding:34px 0;
  display:flex;
  gap:20px;
  align-items:flex-start;
  justify-content:space-between;
  flex-wrap:wrap;
  color:#aeb6a0;
  font-size:13px;
  line-height:1.65;
}
.footer-inner b{color:var(--gold2)}
.footer-links{display:flex;gap:16px;flex-wrap:wrap}
.footer-links a{color:#c9d0bb}
.footer-links a:hover{color:var(--gold2)}

.modal{
  position:fixed;
  inset:0;
  z-index:80;
  display:none;
  align-items:center;
  justify-content:center;
  padding:24px;
  background:rgba(3,5,3,.82);
  backdrop-filter:blur(12px);
}
.modal.open{display:flex}
.modal-card{
  width:min(1120px,100%);
  max-height:min(92vh,900px);
  overflow:auto;
  border:1px solid var(--line2);
  border-radius:20px;
  background:
    radial-gradient(900px 400px at 20% 0%, rgba(65,90,45,.18), transparent 60%),
    linear-gradient(180deg,#1b2416,#0d120a);
  box-shadow:0 40px 120px rgba(0,0,0,.7);
  position:relative;
}
.modal-close{
  position:absolute;
  top:12px;right:12px;
  z-index:5;
  width:38px;height:38px;
  border-radius:50%;
  border:1px solid var(--line);
  background:rgba(7,10,6,.72);
  color:#e8dfcc;
  font-size:20px;
  cursor:pointer;
  display:grid;place-items:center;
  transition:all .18s ease;
}
.modal-close:hover{border-color:var(--gold);background:rgba(32,42,25,.9)}
.modal-grid{display:grid;grid-template-columns:1.02fr .98fr;min-height:420px}
.modal-art{
  position:relative;
  background:
    radial-gradient(circle at 50% 35%, rgba(95,126,70,.28), rgba(5,8,4,0) 65%),
    linear-gradient(180deg,#1f2a18,#0b1008);
  min-height:460px;
  overflow:hidden;
}
#modal-img{
  position:absolute;
  inset:0;
  width:100%;
  height:100%;
  object-fit:contain;
  padding:34px;
  filter:drop-shadow(0 26px 30px rgba(0,0,0,.6));
  z-index:0;
  opacity:.96;
}
#modal-viewer{
  position:relative;
  z-index:2;
  width:100%;
  height:min(58vh,560px);
  min-height:420px;
  background:transparent;
  --poster-color:transparent;
}
.viewer-name{
  position:absolute;
  z-index:4;
  left:14px;
  top:14px;
  max-width:calc(100% - 90px);
  overflow:hidden;
  text-overflow:ellipsis;
  white-space:nowrap;
  font-family:ui-monospace,SFMono-Regular,Consolas,monospace;
  font-size:10.5px;
  color:#f5ecd8;
  background:rgba(5,8,4,.72);
  border:1px solid rgba(201,164,92,.4);
  border-radius:6px;
  padding:5px 8px;
  backdrop-filter:blur(6px);
}
.viewer-hint{
  position:absolute;
  z-index:4;
  left:50%;
  bottom:12px;
  transform:translateX(-50%);
  white-space:nowrap;
  font-size:11px;
  letter-spacing:.03em;
  color:#cfd6c0;
  background:rgba(5,8,4,.66);
  border:1px solid rgba(255,255,255,.08);
  border-radius:999px;
  padding:5px 11px;
  backdrop-filter:blur(6px);
}

.modal-info{padding:36px 34px 34px}
.modal-info .cat{font-size:11px;letter-spacing:.14em;text-transform:uppercase;color:var(--gold)}
.modal-info h2{
  margin:7px 0 12px;
  font-family:Georgia,serif;
  font-weight:600;
  font-size:clamp(27px,3vw,40px);
  line-height:1.08;
  color:#f4ecd9;
}
.modal-info .tech{
  display:flex;
  align-items:center;
  gap:8px;
  flex-wrap:wrap;
  margin:0 0 16px;
}
.modal-info .tech code{
  font-family:ui-monospace,SFMono-Regular,Consolas,monospace;
  font-size:12px;
  color:#f0e4c8;
  background:rgba(0,0,0,.35);
  border:1px solid rgba(201,164,92,.32);
  border-radius:6px;
  padding:5px 8px;
}
.copy-btn{
  border:1px solid var(--line);
  background:rgba(255,255,255,.035);
  color:#cbd2bd;
  border-radius:6px;
  padding:5px 9px;
  font-size:11px;
  cursor:pointer;
}
.copy-btn:hover{border-color:var(--gold);color:var(--gold2)}
.modal-info .desc{color:#b8c0aa;line-height:1.65;font-size:14px;margin:0 0 20px}
.spec-grid{display:grid;grid-template-columns:1fr 1fr;gap:10px;margin:0 0 20px}
.spec{
  border:1px solid rgba(255,255,255,.06);
  background:rgba(255,255,255,.025);
  border-radius:9px;
  padding:9px 11px;
}
.spec span{display:block;font-size:10px;text-transform:uppercase;letter-spacing:.1em;color:#818b73;margin-bottom:3px}
.spec b{font-size:13px;color:#e7ddc7;font-weight:600}
.materials-title{font-size:10px;letter-spacing:.13em;text-transform:uppercase;color:#818b73;margin:0 0 7px}
.materials{display:flex;gap:6px;flex-wrap:wrap}
.mat{
  font-family:ui-monospace,Consolas,monospace;
  font-size:10px;
  color:#b9c3a8;
  border:1px solid rgba(255,255,255,.07);
  background:rgba(0,0,0,.22);
  border-radius:5px;
  padding:4px 6px;
}

@media (max-width: 900px){
  .hero{min-height:500px}
  .hero-stats{grid-template-columns:repeat(2,1fr)}
  .intro{grid-template-columns:1fr}
  .intro-visual{max-width:520px}
  .location-row{grid-template-columns:1fr}
  .modal-grid{grid-template-columns:1fr}
  .modal-art{min-height:360px}
  #modal-viewer{height:min(50vh,460px);min-height:340px}
}
@media (max-width: 620px){
  .hero-inner{padding:64px 0 40px}
  .toolbar,.hero-inner,main,.footer-inner{width:calc(100% - 24px)}
  .count{width:100%;margin-left:0}
  .grid{grid-template-columns:repeat(auto-fill,minmax(220px,1fr));gap:14px}
  .modal{padding:10px}
}
@media (prefers-reduced-motion: reduce){
  *{scroll-behavior:auto!important;transition:none!important;animation:none!important}
}
</style>
</head>
<body>
<div class="shell">
  <header class="hero">
    <div class="hero-inner">
      <div class="eyebrow">Gothic 3 · Environment Kit</div>
      <h1>Каталог моделей</h1>
      <p class="lead">
        Модели окружения, зданий, пещер, оружия и снастей для Perimeter.
        Фильтр «В Unity» показывает модели, которые уже используются в игре.
      </p>
      <div class="hero-stats">
        <div class="stat"><b>__COUNT__</b><span>моделей</span></div>
        <div class="stat"><b>__FACES__</b><span>полигонов</span></div>
        <div class="stat"><b>__VERTS__</b><span>вершин</span></div>
        <div class="stat"><b>__CATCOUNT__</b><span>категорий</span></div>
      </div>
      <div class="hero-actions">
        <a class="btn primary" href="#catalog">Смотреть модели</a>
        <a class="btn" href="../Gothic3_Environment_Kit.blend">Открыть .blend</a>
        <a class="btn" href="../ENVIRONMENT_KIT.md">Манифест</a>
        <a class="btn" href="../Exports/EnvironmentPack/">FBX-экспорт</a>
      </div>
    </div>
  </header>

  <div class="toolbar-wrap">
    <div class="toolbar">
      <div class="search">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8"><circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/></svg>
        <input id="search" type="search" placeholder="Поиск: дуб, скала, G3_Tree_Oak..." autocomplete="off">
      </div>
      <div class="chips" id="chips"></div>
      <select class="sort" id="sort" aria-label="Сортировка">
        <option value="category">По категориям</option>
        <option value="name">По имени</option>
        <option value="faces">По полигонам</option>
        <option value="height">По высоте</option>
      </select>
      <div class="count" id="count"></div>
    </div>
  </div>

  <main id="catalog">
    <div class="file-warning" id="file-warning" hidden>
      Для вращения 3D-моделей нужен локальный сервер: запусти <code>start_catalog.bat</code>
      (или <code>python serve.py</code>) в папке <b>Catalog</b> и открой
      <code>http://127.0.0.1:8765/Catalog/index.html</code>. Статичные превью работают и без него.
    </div>
    <section class="intro">
      <div>
        <h2>Как смотреть</h2>
        <p>
          Каждая карточка — отдельная 3D-модель с подписанным техническим именем.
          Нажми на карточку, чтобы открыть крупный план, размеры, полигонаж и материалы.
          В разговоре можешь называть модель по имени — например, <b>G3_Tree_Oak_Large_01</b>.
        </p>
      </div>
      <div class="intro-visual">
        <img src="camp.webp" alt="Лагерь в лесу — пример сборки из комплекта" loading="lazy" decoding="async">
        <span>Диорама из этих же ассетов</span>
      </div>
    </section>

    <section class="location-row">
      <div class="location">
        <img src="unity_village.webp" alt="Дом смотрителя, изба и мастерская в игре" loading="lazy" decoding="async">
        <span>Дом смотрителя, изба и мастерская в Unity</span>
      </div>
      <div class="location">
        <img src="unity_caves.webp" alt="Тоннель и сталактиты внутри природной пещеры" loading="lazy" decoding="async">
        <span>Проходимый тоннель природной пещеры</span>
      </div>
      <div class="location">
        <img src="unity_gate.webp" alt="Ворота с исправленным двускатным навесом" loading="lazy" decoding="async">
        <span>Ворота после исправления навеса</span>
      </div>
      <div class="location">
        <img src="unity_door.webp" alt="Открытая дверь рядом со ставнями избы" loading="lazy" decoding="async">
        <span>Зазор между открытой дверью и ставней</span>
      </div>
    </section>

    <section class="grid" id="grid" aria-live="polite"></section>
  </main>

  <footer>
    <div class="footer-inner">
      <div>
        <b>Gothic 3 · Environment Kit</b><br>
        1 единица = 1 метр · origin в центре основания · +Z вверх · листва через alpha-карты.
      </div>
      <div class="footer-links">
        <a href="../Gothic3_Environment_Kit.blend">.blend</a>
        <a href="../ENVIRONMENT_KIT.md">манифест</a>
        <a href="../Exports/EnvironmentPack/">FBX</a>
        <a href="../Exports/EnvironmentPack/EnvironmentKit_Diorama.png">превью диорамы</a>
      </div>
    </div>
  </footer>
</div>

<div class="modal" id="modal" role="dialog" aria-modal="true" aria-labelledby="modal-title">
  <div class="modal-card">
    <button class="modal-close" id="modal-close" aria-label="Закрыть">×</button>
    <div class="modal-grid">
      <div class="modal-art">
        <img id="modal-img" alt="">
        <model-viewer id="modal-viewer" camera-controls auto-rotate
                      rotation-per-second="24deg" shadow-intensity="0.7"
                      environment-image="neutral" exposure="1.0" loading="eager"
                      interaction-prompt="auto" touch-action="pan-y"></model-viewer>
        <div class="viewer-name" id="viewer-name"></div>
        <div class="viewer-hint">Крути мышью / пальцем · колесо — зум</div>
      </div>
      <div class="modal-info">
        <div class="cat" id="modal-cat"></div>
        <h2 id="modal-title"></h2>
        <div class="tech">
          <code id="modal-name"></code>
          <button class="copy-btn" id="copy-btn">Скопировать имя</button>
        </div>
        <p class="desc" id="modal-desc"></p>
        <div class="spec-grid">
          <div class="spec"><span>Размер</span><b id="modal-dims"></b></div>
          <div class="spec"><span id="modal-face-label">Полигоны</span><b id="modal-faces"></b></div>
          <div class="spec"><span>Вершины</span><b id="modal-verts"></b></div>
          <div class="spec"><span>Высота</span><b id="modal-height"></b></div>
        </div>
        <div class="materials-title">Материалы</div>
        <div class="materials" id="modal-materials"></div>
      </div>
    </div>
  </div>
</div>

<script src="vendor/model-viewer-umd.js"></script>
<script>
const ASSETS = __DATA__;
const CATEGORY_LABELS = __CATS__;
const CATEGORY_ORDER = __ORDER__;
const CAN_PREVIEW_3D = location.protocol !== "file:";
const state = { cat: "all", q: "", sort: "category" };
const $ = (s) => document.querySelector(s);
const grid = $("#grid");
const chips = $("#chips");
const count = $("#count");
const modal = $("#modal");
let activeName = null;
let lastFocus = null;

const nf = new Intl.NumberFormat("ru-RU");
const fmt = (n) => nf.format(n);
const esc = (s) => String(s).replace(/[&<>"']/g, (c) => ({ "&":"&amp;", "<":"&lt;", ">":"&gt;", '"':"&quot;", "'":"&#039;" }[c]));
const dims = (d) => d.map((v) => Number(v).toLocaleString("ru-RU", { maximumFractionDigits: 2 })).join(" × ") + " м";

function matches(a) {
  const q = state.q.trim().toLowerCase();
  if (!q) return true;
  const hay = [a.name, a.title, a.description, a.category_label, a.unity ? "Unity" : "", ...(a.materials || [])].join(" ").toLowerCase();
  return hay.includes(q);
}

function visible() {
  let list = ASSETS.filter((a) => (state.cat === "all" || (state.cat === "unity" ? a.unity : a.category === state.cat)) && matches(a));
  if (state.sort === "name") list.sort((a, b) => a.name.localeCompare(b.name));
  else if (state.sort === "faces") list.sort((a, b) => b.faces - a.faces);
  else if (state.sort === "height") list.sort((a, b) => b.height - a.height);
  else list.sort((a, b) => (a.category_order - b.category_order) || (a.display_order - b.display_order) || a.name.localeCompare(b.name));
  return list;
}

function card(a) {
  return `<article class="card" data-name="${esc(a.name)}" tabindex="0" role="button" aria-label="Открыть ${esc(a.name)}">
    <div class="thumb">
      <span class="badge-cat">${esc(a.category_label)}</span>
      ${a.unity || CAN_PREVIEW_3D ? `<span class="badge-3d">${a.unity ? "Unity" : "3D"}</span>` : ""}
      <img src="${esc(a.thumb)}" alt="${esc(a.title)} — ${esc(a.name)}" loading="lazy" decoding="async">
      <span class="thumb-name" title="${esc(a.name)}">${esc(a.name)}</span>
    </div>
    <div class="card-body">
      <h3>${esc(a.title)}</h3>
      <p class="desc">${esc(a.description)}</p>
      <div class="mini-stats">
        <span class="pill"><b>${fmt(a.faces)}</b> ${a.face_unit === "triangles" ? "треуг." : "пол."}</span>
        <span class="pill">${esc(dims(a.dims))}</span>
      </div>
    </div>
  </article>`;
}

function renderChips() {
  const counts = {};
  for (const a of ASSETS) counts[a.category] = (counts[a.category] || 0) + 1;
  let html = `<button class="chip ${state.cat === "all" ? "active" : ""}" data-cat="all">Все <small>${ASSETS.length}</small></button>`;
  const inUnity = ASSETS.filter((a) => a.unity).length;
  if (inUnity) html += `<button class="chip ${state.cat === "unity" ? "active" : ""}" data-cat="unity">В Unity <small>${inUnity}</small></button>`;
  for (const c of CATEGORY_ORDER) {
    html += `<button class="chip ${state.cat === c ? "active" : ""}" data-cat="${c}">${esc(CATEGORY_LABELS[c] || c)} <small>${counts[c] || 0}</small></button>`;
  }
  chips.innerHTML = html;
  chips.querySelectorAll(".chip").forEach((b) => b.addEventListener("click", () => {
    state.cat = b.dataset.cat;
    renderChips();
    render();
  }));
}

function render() {
  const list = visible();
  grid.innerHTML = list.length ? list.map(card).join("") : `<div class="empty">Ничего не найдено. Попробуй другой запрос или категорию.</div>`;
  count.textContent = `Показано ${list.length} из ${ASSETS.length}`;
  grid.querySelectorAll(".card").forEach((el) => {
    const open = () => openModal(el.dataset.name);
    el.addEventListener("click", open);
    el.addEventListener("keydown", (e) => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); open(); } });
  });
}

function openModal(name) {
  const a = ASSETS.find((x) => x.name === name);
  if (!a) return;
  activeName = name;
  lastFocus = document.activeElement;
  $("#modal-img").src = a.thumb;
  $("#modal-img").alt = `${a.title} — ${a.name}`;
  const preview = CAN_PREVIEW_3D && customElements.get("model-viewer");
  $("#modal-img").style.display = preview ? "none" : "block";
  const viewer = $("#modal-viewer");
  viewer.style.display = preview ? "" : "none";
  if (preview) {
    viewer.setAttribute("loading", "eager");
    viewer.setAttribute("src", "models/" + a.name + ".glb");
    viewer.setAttribute("poster", a.thumb);
    viewer.setAttribute("alt", `${a.title} — ${a.name} · 3D`);
    viewer.setAttribute("camera-orbit", "35deg 65deg auto");
    viewer.setAttribute("field-of-view", "28deg");
  }
  $("#viewer-name").textContent = a.name;
  const hint = document.querySelector(".viewer-hint");
  if (hint) hint.style.display = preview ? "" : "none";
  $("#modal-cat").textContent = a.category_label + (a.unity ? " · В Unity" : "");
  $("#modal-title").textContent = a.title;
  $("#modal-name").textContent = a.name;
  $("#modal-desc").textContent = a.description;
  $("#modal-dims").textContent = dims(a.dims);
  $("#modal-faces").textContent = fmt(a.faces);
  $("#modal-face-label").textContent = a.face_unit === "triangles" ? "Треугольники" : "Полигоны";
  $("#modal-verts").textContent = fmt(a.verts);
  $("#modal-height").textContent = a.height.toLocaleString("ru-RU", { maximumFractionDigits: 2 }) + " м";
  $("#modal-materials").innerHTML = (a.materials || []).map((m) => `<span class="mat">${esc(m)}</span>`).join("");
  $("#copy-btn").textContent = "Скопировать имя";
  modal.classList.add("open");
  document.body.style.overflow = "hidden";
  $("#modal-close").focus();
}

function closeModal() {
  modal.classList.remove("open");
  document.body.style.overflow = "";
  const viewer = $("#modal-viewer");
  if (viewer) {
    viewer.removeAttribute("src");
    viewer.removeAttribute("poster");
  }
  activeName = null;
  if (lastFocus && lastFocus.focus) lastFocus.focus();
}

$("#modal-close").addEventListener("click", closeModal);
modal.addEventListener("click", (e) => { if (e.target === modal) closeModal(); });
document.addEventListener("keydown", (e) => {
  if (e.key === "Escape" && modal.classList.contains("open")) closeModal();
});
$("#copy-btn").addEventListener("click", async () => {
  if (!activeName) return;
  try {
    await navigator.clipboard.writeText(activeName);
    $("#copy-btn").textContent = "Скопировано";
  } catch {
    const ta = document.createElement("textarea");
    ta.value = activeName;
    document.body.appendChild(ta);
    ta.select();
    document.execCommand("copy");
    ta.remove();
    $("#copy-btn").textContent = "Скопировано";
  }
});
$("#search").addEventListener("input", (e) => { state.q = e.target.value; render(); });
$("#sort").addEventListener("change", (e) => { state.sort = e.target.value; render(); });

if (location.protocol === "file:") {
  document.getElementById("file-warning").hidden = false;
}
renderChips();
render();
</script>
</body>
</html>
"""
    html = html.replace("__DATA__", data_json)
    html = html.replace("__CATS__", cat_json)
    html = html.replace("__ORDER__", order_json)
    html = html.replace("__COUNT__", str(len(data)))
    html = html.replace("__FACES__", f"{total_faces:,}".replace(",", " "))
    html = html.replace("__VERTS__", f"{total_verts:,}".replace(",", " "))
    html = html.replace("__CATCOUNT__", str(len(CATEGORY_ORDER)))
    return html


def standalone_html(html: str, data: list[dict]) -> str:
    def uri(path: Path) -> str:
        return "data:image/webp;base64," + base64.b64encode(path.read_bytes()).decode("ascii")

    hero = CAT / "hero.webp"
    camp = CAT / "camp.webp"
    if hero.exists():
        html = html.replace('url("hero.webp")', f'url("{uri(hero)}")')
    if camp.exists():
        html = html.replace('src="camp.webp"', f'src="{uri(camp)}"')
    for name in (*UNITY_SHOTS, "village", "caves"):
        p = CAT / (name + ".webp")
        if p.exists():
            html = html.replace(f'src="{name}.webp"', f'src="{uri(p)}"')
    for item in data:
        path = CAT / item["thumb"]
        if path.exists():
            html = html.replace(item["thumb"], uri(path))
    return html.replace('<script src="vendor/model-viewer-umd.js"></script>', "").replace(
        'const CAN_PREVIEW_3D = location.protocol !== "file:";', "const CAN_PREVIEW_3D = false;")


def main():
    data = json.loads(DATA_FILE.read_text(encoding="utf-8"))
    convert_images(data)
    merged = merge_data(data)
    missing_titles = [a["name"] for a in merged if a["name"] not in TITLES and a["name"] not in UNITY_CARDS]
    if missing_titles:
        print("MISSING TITLES:", missing_titles)
    html = build_html(merged)
    out = CAT / "index.html"
    out.write_text(html, encoding="utf-8")
    print("wrote", out, f"({out.stat().st_size / 1024:.1f} KB)")
    standalone = standalone_html(html, merged)
    out2 = CAT / "index_standalone.html"
    out2.write_text(standalone, encoding="utf-8")
    print("wrote", out2, f"({out2.stat().st_size / 1024 / 1024:.2f} MB)")
    print("assets:", len(merged), "faces:", sum(a["faces"] for a in merged))


if __name__ == "__main__":
    main()
