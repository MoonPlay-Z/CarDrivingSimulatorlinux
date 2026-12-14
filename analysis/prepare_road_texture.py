#!/usr/bin/env python3
"""Extract a clean, repeatable asphalt patch from the supplied street atlas."""

import argparse
from pathlib import Path

from PIL import Image, ImageEnhance, ImageOps


ASPHALT_CROP = (340, 0, 660, 220)  # Clean cracked-asphalt panel, above the manhole.


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input", required=True, type=Path, help="Street-atlas JPEG")
    parser.add_argument("--output", required=True, type=Path, help="Destination PNG")
    args = parser.parse_args()

    with Image.open(args.input) as source:
        if source.width < ASPHALT_CROP[2] or source.height < ASPHALT_CROP[3]:
            raise ValueError(f"{args.input} is too small to contain the asphalt patch")
        asphalt = source.convert("RGB").crop(ASPHALT_CROP)

    asphalt = ImageOps.grayscale(asphalt)
    asphalt = ImageEnhance.Contrast(asphalt).enhance(1.08)
    asphalt = ImageEnhance.Brightness(asphalt).enhance(0.95)
    asphalt = Image.merge("RGB", (
        asphalt.point(lambda value: min(255, round(value * 1.01))),
        asphalt.point(lambda value: round(value * 0.99)),
        asphalt.point(lambda value: round(value * 0.92)),
    ))

    args.output.parent.mkdir(parents=True, exist_ok=True)
    asphalt.save(args.output, format="PNG", optimize=True)
    print(f"Saved {asphalt.width}x{asphalt.height} asphalt texture to {args.output}")


if __name__ == "__main__":
    main()
