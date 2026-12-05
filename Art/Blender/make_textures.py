"""Build Unity/Blender PBR maps from the original 4 by 4 imagegen swatch sheet."""

from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter, ImageDraw


ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Textures"
TILE = 204
HEIGHT = 256


def byte(data):
    return np.clip(data, 0, 255).astype(np.uint8)


def build():
    OUT.mkdir(parents=True, exist_ok=True)
    source = Image.open(OUT / "Swatches.png").convert("RGB")
    albedo = Image.new("RGB", (1024, 1024))
    normal = Image.new("RGB", albedo.size, (128, 128, 255))
    roughness = Image.new("L", albedo.size)
    metal = Image.new("L", albedo.size)
    packed = Image.new("RGBA", albedo.size)
    emission = Image.new("RGB", albedo.size)
    base_roughness = [0.75, 0.57, 0.67, 0.93, 0.85, 0.7, 0.73, 0.79, 0.31, 0.94,
                      0.58, 0.67, 0.92, 0.42, 0.78, 0.69, 0.3, 0.29, 0.25, 0.38]
    metal_values = [0.04, 0.64, 0.65, 0, 0, 0.03, 0.03, 0, 0, 0, 0, 0, 0, 0.64, 0, 0, 0, 0, 0, 0.1]
    strength = [2.0, 0.65, 1.1, 2.1, 2.2, 1.7, 1.75, 1.0, 1.9, 2.4, 1.4, 1.9, 1.8, 1.05, 1.75, 1.65, 0.1, 0.1, 0.1, 0.2]
    for i in range(20):
        dx, dy = i % 5 * TILE, i // 5 * HEIGHT
        if i < 16:
            x, y = i % 4, i // 4
            src = source.crop((round(x * source.width / 4) + 3, round(y * source.height / 4) + 3,
                               round((x + 1) * source.width / 4) - 3, round((y + 1) * source.height / 4) - 3))
            tile = src.resize((TILE, HEIGHT), Image.Resampling.LANCZOS)
        else:
            color = [(186, 103, 30), (151, 31, 18), (31, 124, 171), (46, 56, 54)][i - 16]
            tile = Image.new("RGB", (TILE, HEIGHT), color)
            if i == 19:
                draw = ImageDraw.Draw(tile)
                for y in range(4, HEIGHT, 6):
                    draw.line((0, y, TILE, y), fill=(37, 49, 46), width=2)
        lum = np.asarray(tile.convert("L"), dtype=np.float32) / 255
        soft = np.asarray(tile.convert("L").filter(ImageFilter.GaussianBlur(7)), dtype=np.float32) / 255
        height = (lum - 0.69 * soft) * strength[i]
        gy, gx = np.gradient(height)
        xyz = np.stack((-gx, gy, np.ones_like(gx)), -1)
        xyz /= np.linalg.norm(xyz, axis=-1, keepdims=True)
        gloss = np.clip(base_roughness[i] + (soft - lum) * 0.8, 0.08, 1.0)
        # Oxides and dirt are dielectric even when the underlying metal is not.
        rgb = np.asarray(tile, dtype=np.float32)
        oxidation = np.clip((rgb[:, :, 0] - rgb[:, :, 2]) / 45, 0, 1)
        conduct = metal_values[i] * (1 - oxidation * 0.84)
        r = byte(gloss * 255)
        m = byte(conduct * 255)
        albedo.paste(tile, (dx, dy))
        normal.paste(Image.fromarray(byte((xyz * 0.5 + 0.5) * 255)), (dx, dy))
        roughness.paste(Image.fromarray(r), (dx, dy))
        metal.paste(Image.fromarray(m), (dx, dy))
        packed.paste(Image.fromarray(np.stack((m, m, m, 255-r), -1)), (dx, dy))
        if i in (16, 17, 18):
            emission.paste(tile, (dx, dy))

    for name, image in {"Albedo": albedo, "Normal": normal, "Roughness": roughness, "Metallic": metal,
                        "MetallicSmoothness": packed, "Emission": emission}.items():
        image.save(OUT / ("DBT_" + name + ".png"))


if __name__ == "__main__":
    build()
