"""Makes the dishes' inventory icons from the art: python3 tools/make-icons.py (needs Pillow).

Each art/icons/dish-<name>.png (transparent background) is cropped to its picture and fitted, centred, into the dish's inventory footprint
at 50 px a cell, then saved as HouseOfPancakes/items/icons/houseofpancakes-dish-<name>.png, where the game's Icons group finds it.
"""
from pathlib import Path

from PIL import Image

PIXELS_PER_CELL = 50
MARGIN = 0.06

# The dish's inventory footprint (cells wide, cells high): the Foodcube's, which the dish records copy (Records/KitchenRecords.cs).
FOOTPRINT = (3, 2)

root = Path(__file__).resolve().parent.parent
out = root / "HouseOfPancakes" / "items" / "icons"
out.mkdir(parents=True, exist_ok=True)

for source in sorted((root / "art" / "icons").glob("dish-*.png")):
    art = Image.open(source).convert("RGBA")
    art = art.crop(art.getchannel("A").getbbox())
    width, height = FOOTPRINT[0] * PIXELS_PER_CELL, FOOTPRINT[1] * PIXELS_PER_CELL
    room = (width * (1 - 2 * MARGIN), height * (1 - 2 * MARGIN))
    scale = min(room[0] / art.width, room[1] / art.height)
    art = art.resize((max(1, round(art.width * scale)), max(1, round(art.height * scale))), Image.LANCZOS)
    icon = Image.new("RGBA", (width, height))
    icon.alpha_composite(art, ((width - art.width) // 2, (height - art.height) // 2))
    file = f"houseofpancakes-{source.name}"
    icon.save(out / file, optimize=True)
    print(f"{file} {width}x{height}")
