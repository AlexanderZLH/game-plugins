#!/usr/bin/env python3
"""Build the PitGuide bitmap subset locally with Pillow 11.3.0.

Usage: python3 dev/glyphs.py /path/to/NotoSansCJKsc-Medium.otf
The unmodified SIL license is read from OFL.txt beside the OTF.
"""
import argparse
import gzip
import hashlib
import io
import struct
from bisect import bisect_right
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
FONT_HASH = "ca094f6b0001fb048ca39ddd797a0cdb0179e1e55c6561e111c49c3e6a61d7b7"
LICENSE_HASH = "6a73f9541c2de74158c0e7cf6b0a58ef774f5a780bf191f2d7ec9cc53efe2bf2"
EM, WIDTH, HEIGHT, BASELINE = 36, 40, 44, 36
NOTICE = """PitGuide Glyphs
© 2014-2021 Adobe (http://www.adobe.com/).

Original font: Noto Sans CJK SC Medium, version 2.004 (Adobe)
Source: https://github.com/notofonts/noto-cjk/blob/main/Sans/OTF/SimplifiedChinese/NotoSansCJKsc-Medium.otf
SHA-256: {font_hash}

PitGuide Glyphs is a modified bitmap subset of the original font.
Selected characters were rasterized at 36 pixels per em and stored as
compressed 8-bit coverage masks with advance widths. The vertical bar
is shifted up to fit its cell. The subset retains the SIL Open Font
License, version 1.1, reproduced below.

"""


def verified(path, expected):
    data = path.read_bytes()
    if hashlib.sha256(data).hexdigest() != expected:
        raise ValueError(f"Unexpected SHA-256 for {path}")
    return data


def charset():
    codes = set(range(0x20, 0x7F)) | {0x25A1}
    for name in ("balls.tsv", "passives.tsv", "Book.cs", "Panel.cs"):
        text = (ROOT / "src" / name).read_text(encoding="utf-8-sig")
        codes.update(ord(c) for c in text if ord(c) > 127)
    if max(codes) > 0xFFFF:
        raise ValueError("PGF1 stores only BMP code points")
    return sorted(codes)


def metrics(data):
    # This pinned face provides a format-12 Unicode cmap (platform 3, encoding
    # 10). Use that map to reject missing glyphs and take unrounded advance
    # widths directly from hmtx even when Pillow uses integer text positions.
    def u16(at):
        return struct.unpack_from(">H", data, at)[0]

    def u32(at):
        return struct.unpack_from(">I", data, at)[0]

    offsets = {data[i:i + 4]: u32(i + 8) for i in range(12, 12 + 16 * u16(4), 16)}
    cmap = offsets[b"cmap"]
    sub = next(cmap + u32(i + 4)
               for i in range(cmap + 4, cmap + 4 + 8 * u16(cmap + 2), 8)
               if (u16(i), u16(i + 2)) == (3, 10))
    if u16(sub) != 12:
        raise ValueError("Expected format 12 character map")
    groups = [struct.unpack_from(">III", data, sub + 16 + 12 * i)
              for i in range(u32(sub + 12))]
    starts = [a for a, _, _ in groups]
    upem = u16(offsets[b"head"] + 18)
    last = u16(offsets[b"hhea"] + 34) - 1

    def advance(code):
        index = bisect_right(starts, code) - 1
        start, end, first = groups[index]
        glyph = first + code - start
        if index < 0 or code > end or glyph == 0:
            raise ValueError(f"Missing glyph U+{code:04X}")
        units = u16(offsets[b"hmtx"] + min(last, glyph) * 4)
        return (units * EM * 64 + upem // 2) // upem

    return advance


def raster(face, code, advance):
    # Draw in a guard band before cutting the cell, so edge-touching pixels
    # are distinguishable from actual clipping. Pillow stores rows top-first.
    guard = EM
    canvas = Image.new("L", (WIDTH + 2 * guard, HEIGHT + 2 * guard))
    x = round((WIDTH - advance / 64) / 2)
    shift = 2 if code == ord("|") else 0
    ImageDraw.Draw(canvas).text((guard + x, guard + BASELINE - shift),
                                chr(code), font=face, fill=255, anchor="ls")
    cell = (guard, guard, guard + WIDTH, guard + HEIGHT)
    box = canvas.getbbox()
    if box is not None and (box[0] < cell[0] or box[1] < cell[1] or
                            box[2] > cell[2] or box[3] > cell[3]):
        raise ValueError(f"Clipped glyph U+{code:04X}: {box}")
    if (box is None) != (code == 0x20):
        raise ValueError(f"Unexpected blank or nonblank glyph U+{code:04X}")
    return canvas.crop(cell).tobytes()


def generate(data):
    advance = metrics(data)
    face = ImageFont.truetype(io.BytesIO(data), EM, layout_engine=ImageFont.Layout.BASIC)
    codes = charset()
    raw = bytearray(struct.pack("<4sH", b"PGF1", len(codes)))
    masks = {}
    for code in codes:
        width = advance(code)
        if not 0 < width <= WIDTH * 64:
            raise ValueError(f"Invalid advance U+{code:04X}")
        masks[code] = raster(face, code, width)
        raw.extend(struct.pack("<HH", code, width))
        raw.extend(masks[code])
    for code, mask in masks.items():
        if code not in (0x3F, 0x25A1) and mask in (masks[0x3F], masks[0x25A1]):
            raise ValueError(f"Placeholder instead of U+{code:04X}")
    if len(raw) != 6 + len(codes) * (4 + WIDTH * HEIGHT):
        raise ValueError("Unexpected payload size")
    buf = io.BytesIO()
    with gzip.GzipFile(fileobj=buf, mode="wb", compresslevel=9, mtime=0) as archive:
        archive.write(raw)
    encoded = buf.getvalue()
    if gzip.decompress(encoded) != raw:
        raise ValueError("Gzip round-trip mismatch")
    print(f"PGF1: {len(codes)} glyphs, {len(raw)} bytes raw, {len(encoded)} bytes gzip")
    print("SHA-256", hashlib.sha256(encoded).hexdigest())
    return encoded


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("font", type=Path)
    args = parser.parse_args()
    data = verified(args.font, FONT_HASH)
    license_text = verified(args.font.with_name("OFL.txt"), LICENSE_HASH)
    payload = generate(data)
    notice = NOTICE.format(font_hash=FONT_HASH).encode("utf-8") + license_text
    (ROOT / "deploy/third-party/PitGuide-Glyphs-OFL.txt").write_bytes(notice)
    (ROOT / "src/PitGuide.glyphs").write_bytes(payload)


if __name__ == "__main__":
    main()
