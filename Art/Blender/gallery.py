"""Compose labeled review sheets from the Blender renders."""

import argparse
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


INK = "#eee8df"
MUTED = "#a7a5a0"
COPPER = "#d99464"
BACK = "#121519"
PANEL = "#1d242a"
EDGE = "#343d42"

GROUPS = (
    ("02-gameplay", "Объекты режима", (
        ("generator", "Генератор"), ("generator_light", "Фонарь"), ("hook", "Крюк"),
        ("hook_entity", "Шипы Сущности"), ("exit_gate", "Ворота"),
        ("exit_switch", "Рычаг"), ("exit_lights", "Сигнальные лампы"),
    )),
    ("03-future", "Дополнительные пропы", (
        ("pallet", "Паллета"), ("window", "Проём"), ("locker", "Шкафчик"),
        ("totem", "Тотем"), ("chest", "Сундук"), ("hatch", "Люк"),
    )),
    ("04-killers", "Убийцы и оружие", (
        ("killer_tinky", "Тинки"), ("killer_predator", "Хищник-мутант"),
        ("killer_tinky_weapon", "Мачете"), ("killer_predator_weapon", "Наручные лезвия"),
        ("killer_predator_cannon", "Плечевая пушка"),
    )),
)


def font(name, size):
    return ImageFont.truetype(name, size)


def board(source, filename, title, items, output):
    width = 1440
    margin = 40
    header = 156
    gap = 15
    killer = filename == "04-killers"
    sizes = [2,3] if killer else ([4,3] if len(items) == 7 else [3,3])
    row_heights = [518,348] if killer else [359,359]
    height = header + sum(row_heights) + gap * (len(sizes)-1) + 30
    result = Image.new("RGB", (width,height), BACK)
    d = ImageDraw.Draw(result)
    d.text((margin,40), "DEAD BY TUBBIES", font=font("consolab.ttf",22), fill=COPPER)
    d.text((margin,68), title, font=font("arialbd.ttf",46), fill=INK)
    d.text((width-margin,79), "РЕНДЕРЫ BLENDER", font=font("consola.ttf",20), fill=MUTED, anchor="ra")
    d.line((margin,134,width-margin,134), fill=EDGE, width=1)
    y = header
    cursor = 0
    for count, h in zip(sizes, row_heights):
        card_w = (width-2*margin-(count-1)*gap)//count
        for i,(name,label) in enumerate(items[cursor:cursor+count]):
            x = margin+i*(card_w+gap)
            d.rounded_rectangle((x,y,x+card_w,y+h), radius=14, fill=PANEL, outline=EDGE, width=1)
            art = Image.open(source/(name+".png")).convert("RGBA")
            art = art.crop(art.getchannel("A").getbbox())
            art.thumbnail((card_w-43,h-97),Image.Resampling.LANCZOS)
            result.paste(art,(x+(card_w-art.width)//2,y+(h-80-art.height)//2),art)
            d.line((x+20,y+h-70,x+card_w-20,y+h-70), fill=EDGE, width=1)
            d.text((x+20,y+h-58),label,font=font("arialbd.ttf",26),fill=INK)
            d.text((x+20,y+h-28),name,font=font("consola.ttf",17),fill=MUTED)
        y += h+gap
        cursor += count
    output.mkdir(parents=True,exist_ok=True)
    result.save(output/(filename+".png"), optimize=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("source",type=Path)
    parser.add_argument("output",type=Path)
    args = parser.parse_args()
    for name,title,items in GROUPS:
        board(args.source,name,title,items,args.output)
