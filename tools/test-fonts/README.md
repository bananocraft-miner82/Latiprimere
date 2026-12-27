# Test fonts

`make-test-fonts.py` makes `NotoSansSC-Subset.otf`, the CJK font the embedded fonts' tests set Chinese and Japanese text in ([ADR 0089](../../docs/decisions/0089-embedded-truetype-and-opentype-fonts.md), D13), and the samples their Chinese (D14). It writes the same file to `tests/Latiprimere.Documents.Tests/Fonts/Files` and to `samples/Fonts`. The whole font is 8 MB; the tests and the samples need a few hundred characters of it.

The subset is committed, so building, testing and running Latiprimere's samples needs neither the script nor its input, and the tests never run Python. Run it again only to change which characters the subset holds.

## What it reads

| Input | Where it comes from | Licence |
|---|---|---|
| `NotoSansSC-Regular.otf`, SHA-256 `faa6c9df652116dde789d351359f3d7e5d2285a2b2a1f04a2d7244df706d5ea9` | [notofonts/noto-cjk](https://github.com/notofonts/noto-cjk), `Sans/SubsetOTF/SC/NotoSansSC-Regular.otf` on the `main` branch, 2026-12-25 | SIL Open Font License 1.1, in `Sans/LICENSE`, with no Reserved Font Name |

## What it writes

The font's glyphs for Basic Latin and Latin-1, CJK punctuation, hiragana, katakana, full-width forms, U+4E00 to U+4FFF, and the characters of the sentences the tests and the samples set, with their subroutines, font dictionaries, hints and names as the font has them. It stays CID-keyed, as the font is. The layout and vertical tables are dropped, as the library reads neither.

The subset is a modified version of the font under the licence, whose text goes beside it as `OFL-NotoSansSC.txt`. The font's names are kept: the licence reserves none.

## Running it

Python 3 and fontTools, the version in `requirements.txt`, in a virtual environment of its own. From the repository's root:

```
python -m venv .venv-test-fonts
.venv-test-fonts/Scripts/python -m pip install -r tools/test-fonts/requirements.txt
.venv-test-fonts/Scripts/python tools/test-fonts/make-test-fonts.py <folder holding NotoSansSC-Regular.otf>
```

On Linux and macOS, the environment's Python is `.venv-test-fonts/bin/python`. The script checks the input's SHA-256 before it starts.
