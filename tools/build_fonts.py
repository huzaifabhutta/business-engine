#!/usr/bin/env python3
"""Makes the font files of the program from the two complete fonts of Google Fonts (ofl/archivo and ofl/notonastaliqurdu).

    python3 -I tools/build_fonts.py ARCHIVO.ttf NASTALIQ.ttf

Needs the packages fonttools and brotli. The browser gets one small file for all weights. The Windows app gets one file for each
weight, because WPF cannot use variable fonts. Run it again only for a new version of the fonts.
"""
import io
import pathlib
import sys

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

ROOT = pathlib.Path(__file__).resolve().parent.parent
BROWSER = ROOT / "src/Shared/App.Screens/Pages/shared/fonts"
WINDOWS = ROOT / "src/Apps/App.Windows/Fonts"
LATIN = [*range(0x20, 0x7F), *range(0xA0, 0x180), *range(0x2010, 0x2027), 0x2032, 0x2033, 0x2039, 0x203A, 0x20AC, *range(0x2190, 0x2194), 0x2212]
URDU = [0x20, *range(0x600, 0x700), *range(0x750, 0x780), *range(0x200C, 0x2010), *range(0xFB50, 0xFE00), *range(0xFE70, 0xFEFF)]


def cut(font, letters):
    # Written and read once, because a font that was just narrowed down still lists letters that no longer vary.
    file = io.BytesIO()
    font.save(file)
    font = TTFont(io.BytesIO(file.getvalue()))
    options = subset.Options(layout_features=["*"], name_IDs=["*"], notdef_outline=True)
    cutter = subset.Subsetter(options)
    cutter.populate(unicodes=letters)
    cutter.subset(font)
    return font


def save(font, path, flavor=None):
    font.flavor = flavor
    font.save(path)
    print(f"{path.relative_to(ROOT)}: {path.stat().st_size // 1024} KB")


def main(archivo, nastaliq):
    save(cut(instancer.instantiateVariableFont(TTFont(archivo), {"wght": (400, 600, 800), "wdth": (75, 100)}), LATIN), BROWSER / "archivo.woff2", "woff2")
    save(cut(instancer.instantiateVariableFont(TTFont(nastaliq), {"wght": (400, 700)}), URDU), BROWSER / "nastaliq.woff2", "woff2")
    for name, source, letters, axes in [
        ("Archivo-Medium", archivo, LATIN, {"wght": 500, "wdth": 100}),
        ("Archivo-Bold", archivo, LATIN, {"wght": 700, "wdth": 100}),
        ("NotoNastaliqUrdu-Medium", nastaliq, URDU, {"wght": 500}),
        ("NotoNastaliqUrdu-Bold", nastaliq, URDU, {"wght": 700}),
    ]:
        save(cut(instancer.instantiateVariableFont(TTFont(source), axes, updateFontNames=True), letters), WINDOWS / f"{name}.ttf")


if __name__ == "__main__":
    main(*sys.argv[1:])
