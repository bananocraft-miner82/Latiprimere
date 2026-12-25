# Fonts for the samples

The fonts the Examples sample and the demo set text in other scripts in ([ADR 0089](../../docs/decisions/0089-embedded-truetype-and-opentype-fonts.md), D14): Greek and Cyrillic in Noto Sans, and Chinese in a subset of Noto Sans SC. The Examples sample copies them beside its build, and the demo carries them inside its executable. They aren't in any of Latiprimere's packages.

| File | Font | From | SHA-256 |
|---|---|---|---|
| `NotoSans-Regular.ttf` | Noto Sans Regular, hinted TrueType | [notofonts.github.io](https://github.com/notofonts/notofonts.github.io/raw/main/fonts/NotoSans/hinted/ttf/NotoSans-Regular.ttf), 2026-12-25 | `478c558ea716033cd60c03438f628dfa75694dcf6b5f6d505a2f05fd2b4f3823` |
| `NotoSans-Bold.ttf` | Noto Sans Bold, hinted TrueType | [notofonts.github.io](https://github.com/notofonts/notofonts.github.io/raw/main/fonts/NotoSans/hinted/ttf/NotoSans-Bold.ttf), 2026-12-25 | `1df075a380fc7cb898acf64c1f7b3b4dd780de3caa860178bf929de35817a913` |
| `NotoSansSC-Subset.otf` | A subset of Noto Sans SC Regular, CID-keyed CFF, made by [tools/test-fonts](../../tools/test-fonts/README.md): the same file as the tests' | [notofonts/noto-cjk](https://github.com/notofonts/noto-cjk/raw/main/Sans/SubsetOTF/SC/NotoSansSC-Regular.otf), 2026-12-25 | `1a4288e6dff9d6bca7900b55a5aa7ca4f56630092fe49817c59516e108c5b283` |

Noto Sans: copyright 2022 The Noto Project Authors (https://github.com/notofonts/latin-greek-cyrillic), under the SIL Open Font License, Version 1.1, in [OFL.txt](OFL.txt), as their project publishes it; kept unchanged.

Noto Sans SC: copyright 2014-2021 Adobe (http://www.adobe.com/), under the SIL Open Font License, Version 1.1, in [OFL-NotoSansSC.txt](OFL-NotoSansSC.txt), as its project publishes it, with no Reserved Font Name. The subset is a modified version: its glyphs for the characters the tests and the samples set, its names kept.

The SIL Open Font License lets these fonts be used, embedded in documents, and shipped with software, sold or not, as long as the licence goes with them and they aren't sold on their own. They aren't under the samples' MIT No Attribution licence. Your own application chooses its own fonts and checks their licences: these are here for the samples.
