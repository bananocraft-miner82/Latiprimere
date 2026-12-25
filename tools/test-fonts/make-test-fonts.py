#!/usr/bin/env python3
"""Makes the CJK font for Latiprimere.Documents's embedded fonts' tests (ADR 0089, D13) and its samples (D14).

Subsets Noto Sans SC Regular, a CID-keyed CFF font, to the characters the tests and the samples set: Basic Latin and
Latin-1, CJK punctuation, hiragana, katakana, full-width forms, U+4E00 to U+4FFF, and the sentences' characters. It
writes the same subset to the tests' fonts and to the samples' fonts. Its glyphs,
subroutines, font dictionaries, hints and names are kept as the font has them; its layout tables are dropped, as the
library doesn't read GSUB. Run from the repository's root:

    python tools/test-fonts/make-test-fonts.py <folder holding NotoSansSC-Regular.otf>

It checks the input's SHA-256, so the subset is made again from the same font.
"""

import hashlib
import pathlib
import sys

from fontTools import subset

SOURCE = "NotoSansSC-Regular.otf"
SOURCE_SHA256 = "faa6c9df652116dde789d351359f3d7e5d2285a2b2a1f04a2d7244df706d5ea9"
OUTPUTS = (
    pathlib.Path("tests/Latiprimere.Documents.Tests/Fonts/Files/NotoSansSC-Subset.otf"),
    pathlib.Path("samples/Fonts/NotoSansSC-Subset.otf"),
)

# The sentences the tests set, in Chinese and Japanese, with the punctuation line breaking treats apart
SENTENCES = (
    "汉字测试：你好，世界。中文排版需要换行，标点不能放在行首。"
    "日本語のテキスト、ひらがなとカタカナ。「こんにちは」（テスト）ー小さいゃゅょっ。"
    "東京、大阪、京都。漢字と仮名を混ぜた文章を印刷する。"
    # The samples' thank-you note (samples/Latiprimere.Examples/MakingDocuments.cs and the demo's DocumentSamples.cs)
    "感谢您的订购。如有任何问题，请随时联系我们，我们会尽快回复。"
)

RANGES = (
    (0x0020, 0x007E),  # Basic Latin
    (0x00A0, 0x00FF),  # Latin-1 Supplement
    (0x3000, 0x303F),  # CJK Symbols and Punctuation
    (0x3040, 0x309F),  # Hiragana
    (0x30A0, 0x30FF),  # Katakana
    (0x4E00, 0x4FFF),  # The first 512 CJK Unified Ideographs
    (0xFF01, 0xFF5E),  # Full-width forms
)


def main() -> int:
    if len(sys.argv) != 2:
        print(__doc__)
        return 2

    source = pathlib.Path(sys.argv[1]) / SOURCE
    digest = hashlib.sha256(source.read_bytes()).hexdigest()

    if digest != SOURCE_SHA256:
        print(f"{source} has SHA-256 {digest}, not {SOURCE_SHA256}: not the font the subset is made from.")
        return 1

    characters = {ord(character) for character in SENTENCES}

    for first, last in RANGES:
        characters.update(range(first, last + 1))

    options = subset.Options()
    options.layout_features = []
    options.name_IDs = ["*"]
    options.name_languages = ["*"]
    options.notdef_outline = True
    options.recalc_bounds = True

    font = subset.load_font(str(source), options)
    subsetter = subset.Subsetter(options)
    subsetter.populate(unicodes=sorted(characters))
    subsetter.subset(font)

    for tag in ("GSUB", "GPOS", "GDEF", "BASE", "VORG", "vhea", "vmtx", "DSIG"):
        if tag in font:
            del font[tag]

    for output in OUTPUTS:
        output.parent.mkdir(parents=True, exist_ok=True)
        subset.save_font(font, str(output), options)
        print(f"Wrote {output}: {output.stat().st_size:,} bytes, {len(font.getGlyphOrder()):,} glyphs.")

    return 0


if __name__ == "__main__":
    sys.exit(main())
