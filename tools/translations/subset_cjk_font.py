"""Regenerate the bundled Simplified Chinese font subset (F20, CONTRACTS <translations>).

Keeps GB 2312 (the 6,763 common hanzi plus its punctuation), ASCII, CJK punctuation, full-width forms and
every character in the translation tables. Run from the repository root after a translation adds a
character the EditMode test GlyphCoverageTests.Translations_UseOnlyBundledGlyphs reports as missing:

    python3 tools/translations/subset_cjk_font.py path/to/NotoSansSC-Regular.otf

Source font: https://github.com/notofonts/noto-cjk/raw/main/Sans/SubsetOTF/SC/NotoSansSC-Regular.otf
(SIL Open Font License 1.1; license text beside the subset). Needs fontTools (pip install fonttools).
"""
import glob
import json
import os
import sys

from fontTools import subset
from fontTools.ttLib import TTFont

TABLES = "Assets/DrMole/Content/Resources/DrMoleContent/Translations/*.json"
OUTPUT = "Assets/DrMole/Resources/DrMoleFonts/NotoSansSC-Regular.otf"


def wanted_characters():
    chars = set()
    for path in glob.glob(TABLES):
        with open(path, encoding="utf-8") as f:
            for entry in json.load(f)["entries"]:
                chars.update(entry["translation"])
    for hi in range(0xA1, 0xF8):
        for lo in range(0xA1, 0xFF):
            try:
                chars.update(bytes([hi, lo]).decode("gb2312"))
            except UnicodeDecodeError:
                pass
    chars.update(chr(c) for c in range(0x20, 0x7F))
    chars.update(chr(c) for c in range(0x3000, 0x3040))
    chars.update(chr(c) for c in range(0xFF00, 0xFFF0))
    chars.update("°·—›→←×÷±≈≤≥−–…“”‘’Å")
    return chars


def main(source):
    font = TTFont(source)
    cmap = font.getBestCmap()
    chars = wanted_characters()
    table_chars = set()
    for path in glob.glob(TABLES):
        with open(path, encoding="utf-8") as f:
            for entry in json.load(f)["entries"]:
                table_chars.update(c for c in entry["translation"] if ord(c) > 127)
    missing = sorted(c for c in table_chars if ord(c) not in cmap)
    if missing:
        print("Not in the source font (choose another character):", " ".join(f"{c} U+{ord(c):X}" for c in missing))
        return 1
    options = subset.Options()
    options.layout_features = ["*"]
    options.name_IDs = ["*"]
    options.name_languages = ["*"]
    options.notdef_outline = True
    options.recalc_bounds = True
    options.drop_tables += ["DSIG"]
    subsetter = subset.Subsetter(options)
    subsetter.populate(unicodes=[ord(c) for c in chars if ord(c) in cmap])
    subsetter.subset(font)
    font.save(OUTPUT)
    print(f"{OUTPUT}: {len(font.getGlyphOrder())} glyphs, {os.path.getsize(OUTPUT):,} bytes")
    return 0


if __name__ == "__main__":
    if len(sys.argv) != 2:
        print(__doc__)
        sys.exit(2)
    sys.exit(main(sys.argv[1]))
