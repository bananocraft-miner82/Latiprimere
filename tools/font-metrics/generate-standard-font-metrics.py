"""Generates the metrics of PDF's standard 14 fonts for Latiprimere.Documents (ADR 0078, D3).

Reads Adobe's Core 14 AFM files and the Adobe Glyph List, and writes
src/Latiprimere.Documents/Fonts/StandardFontData.cs: each font's widths and kerning pairs by the byte its text is
encoded in, and, for Symbol and ZapfDingbats, which byte shows each Unicode character. See README.md beside this
script for where the files come from and the notices that go with them.

Usage: python -I generate-standard-font-metrics.py <afm-folder> <agl-folder> <output-file>
"""

import io
import os
import sys

# The fonts, by the PdfStandardFont member, the AFM file and the name of the C# field
FONTS = [
    ("Courier", "Courier"),
    ("CourierBold", "Courier-Bold"),
    ("CourierOblique", "Courier-Oblique"),
    ("CourierBoldOblique", "Courier-BoldOblique"),
    ("Helvetica", "Helvetica"),
    ("HelveticaBold", "Helvetica-Bold"),
    ("HelveticaOblique", "Helvetica-Oblique"),
    ("HelveticaBoldOblique", "Helvetica-BoldOblique"),
    ("TimesRoman", "Times-Roman"),
    ("TimesBold", "Times-Bold"),
    ("TimesItalic", "Times-Italic"),
    ("TimesBoldItalic", "Times-BoldItalic"),
    ("Symbol", "Symbol"),
    ("ZapfDingbats", "ZapfDingbats"),
]

# Windows-1252's bytes 0x80 to 0x9F, as PdfWinAnsiEncoding has them; None where the byte is unused
HIGH = [0x20AC, None, 0x201A, 0x0192, 0x201E, 0x2026, 0x2020, 0x2021,
        0x02C6, 0x2030, 0x0160, 0x2039, 0x0152, None, 0x017D, None,
        None, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2013, 0x2014,
        0x02DC, 0x2122, 0x0161, 0x203A, 0x0153, None, 0x017E, 0x0178]


def win_ansi_character(code):
    """The Unicode character of a WinAnsiEncoding byte that PdfWinAnsiEncoding encodes, or None."""
    if 0x20 <= code <= 0x7E or 0xA0 <= code <= 0xFF:
        return code
    if 0x80 <= code <= 0x9F:
        return HIGH[code - 0x80]
    return None


def read_glyph_list(path):
    """Glyph names to the Unicode characters they stand for: a name may have more than one."""
    names = {}
    with io.open(path, encoding="utf-8") as lines:
        for line in lines:
            if line.startswith("#") or not line.strip():
                continue
            name, codes = line.strip().split(";")
            # Only names for one character; sequences can't be one byte of text
            if " " not in codes:
                names.setdefault(name, []).append(int(codes, 16))
    return names


def read_afm(path):
    """A font's header values, its glyphs by name with their codes and widths, and its kerning pairs by name."""
    header = {}
    glyphs = {}
    kerning = []
    notices = []
    with io.open(path, encoding="latin-1") as lines:
        for raw in lines:
            line = raw.strip()
            if not line:
                continue
            key, _, rest = line.partition(" ")
            if key == "C":
                fields = {}
                for part in line.split(";"):
                    words = part.split()
                    if words:
                        fields[words[0]] = words[1:]
                glyphs[fields["N"][0]] = (int(fields["C"][0]), int(fields["WX"][0]))
            elif key == "KPX":
                first, second, value = rest.split()
                kerning.append((first, second, int(value)))
            elif key in ("Ascender", "Descender", "CapHeight", "XHeight", "UnderlinePosition", "UnderlineThickness"):
                header[key] = int(float(rest))
            elif key == "FontBBox":
                header[key] = [int(float(value)) for value in rest.split()]
            elif key in ("Notice", "Comment") and "Copyright" in rest:
                notices.append(rest.strip())
    return header, glyphs, kerning, notices


def encode_win_ansi(glyphs, names):
    """The byte each glyph is shown by in WinAnsiEncoding, by glyph name, and the widths by byte."""
    by_character = {}
    for name in glyphs:
        for character in names.get(name, []):
            by_character.setdefault(character, name)
    codes = {}
    widths = [0] * 256
    for code in range(256):
        character = win_ansi_character(code)
        if character is None:
            continue
        # No-break space and soft hyphen are shown with the space and hyphen glyphs (ISO 32000-1, annex D, notes 6
        # and 7)
        name = {0xA0: "space", 0xAD: "hyphen"}.get(code) or by_character.get(character)
        if name is None:
            raise SystemExit("No glyph for WinAnsiEncoding byte 0x%02X" % code)
        widths[code] = glyphs[name][1]
        codes.setdefault(name, []).append(code)
    return codes, widths


def encode_built_in(glyphs, names):
    """For a font with its own encoding: the widths by byte, and the byte for each Unicode character."""
    widths = [0] * 256
    unicode_map = {}
    for name, (code, width) in glyphs.items():
        if code < 0:
            continue
        widths[code] = width
        for character in names.get(name, []):
            unicode_map.setdefault(character, code)
    return widths, sorted(unicode_map.items())


def format_array(kind, values, per_line=16):
    lines = []
    for start in range(0, len(values), per_line):
        lines.append("\t\t" + ", ".join(str(value) for value in values[start:start + per_line]) + ",")
    return "new %s[]\n\t{\n%s\n\t}" % (kind, "\n".join(lines)) if values else "Array.Empty<%s>()" % kind


def main():
    afm_folder, agl_folder, output = sys.argv[1:4]
    glyph_list = read_glyph_list(os.path.join(agl_folder, "glyphlist.txt"))
    dingbats = read_glyph_list(os.path.join(agl_folder, "zapfdingbats.txt"))

    with io.open(os.path.join(afm_folder, "MustRead.html"), encoding="latin-1") as must_read:
        text = must_read.read()
    start = text.index("This file and the 14")
    adobe_paragraph = " ".join(text[start:text.index("<", start)].split())

    with io.open(os.path.join(agl_folder, "glyphlist.txt"), encoding="utf-8") as agl:
        agl_notice = []
        for line in agl:
            if line.startswith("# ---") and agl_notice:
                break
            if line.startswith("# ") or line.strip() == "#":
                agl_notice.append(line[2:].rstrip())

    fields = []
    all_notices = []
    for member, file_name in FONTS:
        header, glyphs, kerning, notices = read_afm(os.path.join(afm_folder, file_name + ".afm"))
        for notice in notices:
            if notice not in all_notices:
                all_notices.append(notice)
        box = header["FontBBox"]
        ascender = header.get("Ascender", box[3])
        descender = header.get("Descender", box[1])
        cap_height = header.get("CapHeight", box[3])
        x_height = header.get("XHeight", box[3] // 2)
        if member in ("Symbol", "ZapfDingbats"):
            widths, unicode_map = encode_built_in(glyphs, glyph_list if member == "Symbol" else dingbats)
            pairs = []
        else:
            codes, widths = encode_win_ansi(glyphs, glyph_list)
            unicode_map = []
            pairs = {}
            for first, second, value in kerning:
                for a in codes.get(first, []):
                    for b in codes.get(second, []):
                        pairs[(a << 8) | b] = value
            pairs = sorted(pairs.items())

        fields.append(
            "\t/// <summary>%s.</summary>\n"
            "\tinternal static readonly StandardFontMetrics %s = new StandardFontMetrics\n"
            "\t(\n"
            "\t\tPdfStandardFont.%s,\n"
            "\t\tascender: %d,\n\t\tdescender: %d,\n\t\tcapHeight: %d,\n\t\txHeight: %d,\n"
            "\t\tunderlinePosition: %d,\n\t\tunderlineThickness: %d,\n"
            "\t\twidths: %s,\n"
            "\t\tkerningPairs: %s,\n"
            "\t\tkerningValues: %s,\n"
            "\t\tunicodeCharacters: %s,\n"
            "\t\tunicodeCodes: %s\n"
            "\t);\n"
            % (file_name, member, member, ascender, descender, cap_height, x_height,
               header["UnderlinePosition"], header["UnderlineThickness"],
               format_array("short", widths).replace("\n", "\n\t"),
               format_array("ushort", [key for key, _ in pairs]).replace("\n", "\n\t"),
               format_array("short", [value for _, value in pairs]).replace("\n", "\n\t"),
               format_array("char", ["'\\u%04X'" % character for character, _ in unicode_map]).replace("\n", "\n\t"),
               format_array("byte", [code for _, code in unicode_map]).replace("\n", "\n\t")))

    notice_lines = "\n".join("//   " + notice for notice in all_notices)
    agl_lines = "\n".join(("//   " + line).rstrip() for line in agl_notice)
    source = (
        "// <auto-generated>\n"
        "// Generated by tools/font-metrics/generate-standard-font-metrics.py. Don't change it by hand: run the script.\n"
        "//\n"
        "// MODIFIED FROM ADOBE'S AFM FILES: these tables are derived from Adobe's Core 14 AFM files, keeping only each\n"
        "// glyph's width and the kerning pairs, rearranged by the byte that shows each glyph in WinAnsiEncoding or the\n"
        "// font's own encoding. The AFM files carry these notices:\n"
        "//\n" + notice_lines + "\n"
        "//\n"
        "// Adobe's notice for the AFM files, unmodified:\n"
        "//\n"
        "//   " + adobe_paragraph + "\n"
        "//\n"
        "// Which Unicode character each glyph stands for comes from the Adobe Glyph List and its list for ITC Zapf\n"
        "// Dingbats, under this licence:\n"
        "//\n" + agl_lines + "\n"
        "// </auto-generated>\n"
        "\n"
        "using Latiprimere.Ipp.Documents;\n"
        "\n"
        "namespace Latiprimere.Documents.Fonts;\n"
        "\n"
        "/// <summary>\n"
        "/// The metrics of PDF's standard 14 fonts, in thousandths of the font's size, from Adobe's AFM files.\n"
        "/// </summary>\n"
        "internal static class StandardFontData\n"
        "{\n" + "\n".join(fields) + "}\n")

    with io.open(output, "w", encoding="utf-8", newline="\r\n") as file:
        file.write(source)


if __name__ == "__main__":
    main()
