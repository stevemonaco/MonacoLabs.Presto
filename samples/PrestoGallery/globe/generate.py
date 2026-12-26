"""Rasterizes the Natural Earth land polygons into the Live orders globe's land mask.

    python -I samples/PrestoGallery/globe/generate.py ne_50m_land.geojson samples/PrestoGallery/PrestoGallery/Assets/Globe/land.png

Needs Pillow. The mask is equirectangular, white for land: column 0 starts at longitude -180, row 0 at latitude 90.
It is drawn at SS times its size, and a pixel is land when at least half of it is.
"""
import json
import sys

from PIL import Image, ImageDraw

WIDTH, HEIGHT, SS = 720, 360, 8


def pixels(ring):
    return [((p[0] + 180) / 360 * WIDTH * SS, (90 - p[1]) / 180 * HEIGHT * SS) for p in ring]


def extent(polygon):
    xs, ys = zip(*(p[:2] for p in polygon[0]))
    return (max(xs) - min(xs)) * (max(ys) - min(ys))


def polygons(collection):
    for feature in collection["features"]:
        geometry = feature["geometry"]
        yield from [geometry["coordinates"]] if geometry["type"] == "Polygon" else geometry["coordinates"]


def main(source, target):
    with open(source, encoding="utf-8") as file:
        land = list(polygons(json.load(file)))
    image = Image.new("L", (WIDTH * SS, HEIGHT * SS))
    draw = ImageDraw.Draw(image)
    # Largest first, so that an island is drawn after the hole it lies in.
    for exterior, *holes in sorted(land, key=extent, reverse=True):
        draw.polygon(pixels(exterior), fill=255)
        for hole in holes:
            draw.polygon(pixels(hole), fill=0)
    mask = image.reduce(SS).point(lambda value: 255 if value >= 128 else 0)
    mask.convert("1", dither=Image.Dither.NONE).save(target, optimize=True)


if __name__ == "__main__":
    main(*sys.argv[1:])
