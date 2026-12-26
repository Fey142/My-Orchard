"""Rebuild My Garden Planner's offline search resources with Python 3 and pypdfium2."""
import csv
import gzip
import hashlib
from pathlib import Path
import re
import struct
import unicodedata

import pypdfium2 as pdf
import pypdfium2.raw as api

ROOT = Path(__file__).resolve().parents[1]
FOLD = str.maketrans({"ß": "ss", "ł": "l", "đ": "d", "ø": "o"})


def page_index(page, historical):
    if page.get_rotation():
        raise ValueError("Check rotated page coordinates before indexing")
    left, bottom, right, top = page.get_bbox()
    text = page.get_textpage()
    raw = "".join(chr(api.FPDFText_GetUnicode(text, i)) for i in range(text.count_chars()))
    # Preserve character offsets while joining line-end hyphenation and spaced headings.
    chars = list(raw)
    for m in re.finditer(r"(?<=\w)(?:[¬\-\u00ad]\s*\r?\n\s*|\ufffe)(?=\w)", raw):
        chars[m.start():m.end()] = [""] * len(m[0])
    if historical:
        for m in re.finditer(r"\b\w(?:[ \t]+\w\b){3,}", raw):
            for i in range(m.start(), m.end()):
                if chars[i].isspace():
                    chars[i] = ""
                elif chars[i] == "1" and any(c.isalpha() for c in m[0]):
                    chars[i] = "l"
    letters, boxes = [], bytearray()
    space = False
    for i, char in enumerate(chars):
        if not char:
            continue
        if char.isspace():
            space = bool(letters)
            continue
        key = "".join(c for c in unicodedata.normalize("NFKD", char.lower().translate(FOLD))
                      if c.isalnum() and ord(c) <= 65535)
        if not key:
            continue
        x0, y0, x1, y1 = text.get_charbox(i)
        coords = ((x0-left)/(right-left), (top-y1)/(top-bottom),
                  (x1-left)/(right-left), (top-y0)/(top-bottom))
        if space:
            letters.append(" ")
            boxes.extend(bytes(8))
            space = False
        letters.append(key)
        boxes.extend(struct.pack("<4H", *(round(max(0, min(1, v))*65535) for v in coords))*len(key))
    return "".join(letters), boxes


def build(row):
    path = ROOT / "references" / row["File"]
    year = int(re.search(r"(?:19|20)\d\d", path.name)[0])
    digest = hashlib.sha256(path.read_bytes()).digest()
    if digest.hex().upper() != row["SHA256"]:
        raise ValueError(f"Check references/books.csv for {path.name}")
    output = ROOT / "Catalog" / f"pdf-search-{year}.gz"
    with pdf.PdfDocument(path) as doc, gzip.GzipFile(output, "wb", compresslevel=5, mtime=0) as out:
        out.write(digest + struct.pack("<I", len(doc)))
        counts = []
        for i in range(len(doc)):
            page = doc[i]
            try:
                key, boxes = page_index(page, year < 2000)
            finally:
                page.close()
            encoded = key.encode()
            out.write(struct.pack("<I", len(encoded)) + encoded + boxes)
            counts.append(key.count("belicnik"))
        print(year, len(counts), "pages,", sum(counts), "Belicnik matches", flush=True)


if __name__ == "__main__":
    with (ROOT / "references" / "books.csv").open(encoding="utf-8-sig") as books:
        for book in csv.DictReader(books):
            build(book)
