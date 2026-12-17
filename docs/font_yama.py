# Gochi Hand'e eksik Türkçe harfleri (ğ Ğ ş Ş İ) fontun kendi parçalarından ekler; ek kütüphane gerekmez.
# OFL "Reserved Font Name" gereği değiştirilen sürümün adı "Kartopu Hand" olur (telif satırı aynen kalır).
# Kullanım: python docs/font_yama.py <GochiHand-Regular.ttf> <KartopuHand-Regular.ttf>
import struct, sys

source, target = sys.argv[1], sys.argv[2]
data = open(source, "rb").read()
u16 = lambda b, o: struct.unpack(">H", b[o:o + 2])[0]
s16 = lambda b, o: struct.unpack(">h", b[o:o + 2])[0]

tables = {}
order = []
for i in range(u16(data, 4)):
    tag, _, offset, length = struct.unpack(">4sIII", data[12 + i * 16:28 + i * 16])
    tables[tag] = bytearray(data[offset:offset + length])
    order.append(tag)

head, maxp, hhea = tables[b"head"], tables[b"maxp"], tables[b"hhea"]
long_loca = s16(head, 50) == 1
count = u16(maxp, 4)
loca = [struct.unpack(">I", tables[b"loca"][i * 4:i * 4 + 4])[0] if long_loca else u16(tables[b"loca"], i * 2) * 2
        for i in range(count + 1)]
glyphs = [bytes(tables[b"glyf"][loca[i]:loca[i + 1]]) for i in range(count)]
metric_count = u16(hhea, 34)
metrics = []
for i in range(count):
    if i < metric_count:
        metrics.append((u16(tables[b"hmtx"], i * 4), s16(tables[b"hmtx"], i * 4 + 2)))
    else:
        metrics.append((metrics[metric_count - 1][0], s16(tables[b"hmtx"], metric_count * 4 + (i - metric_count) * 2)))


def read_cmap():
    cmap = tables[b"cmap"]
    for i in range(u16(cmap, 2)):
        platform, encoding, offset = struct.unpack(">HHI", cmap[4 + i * 8:12 + i * 8])
        if (platform, encoding) != (3, 1) or u16(cmap, offset) != 4:
            continue
        size = u16(cmap, offset + 6)
        ends, starts = offset + 14, offset + 16 + size
        deltas, ranges = starts + size, starts + 2 * size
        result = {}
        for k in range(0, size, 2):
            for code in range(u16(cmap, starts + k), u16(cmap, ends + k) + 1):
                if code == 0xFFFF:
                    continue
                if u16(cmap, ranges + k):
                    at = ranges + k + u16(cmap, ranges + k) + 2 * (code - u16(cmap, starts + k))
                    glyph = u16(cmap, at)
                    if glyph:
                        glyph = (glyph + s16(cmap, deltas + k)) & 0xFFFF
                else:
                    glyph = (code + s16(cmap, deltas + k)) & 0xFFFF
                if glyph:
                    result[code] = glyph
        return result
    raise SystemExit("cmap bulunamadı")


chars = read_cmap()


def box(glyph):
    return struct.unpack(">4h", glyphs[glyph][2:10])


def compose(char, base_char, mark_char, mark_bottom=None, mark_top=None, shift=0):
    """char = taban harf + işaret. İşaret tabana göre yatay ortalanır; dikey yeri alt ya da üst kenarıyla verilir."""
    if ord(char) in chars:
        return
    base, mark = chars[ord(base_char)], chars[ord(mark_char)]
    bx0, by0, bx1, by1 = box(base)
    mx0, my0, mx1, my1 = box(mark)
    dx = int((bx0 + bx1) / 2 - (mx0 + mx1) / 2) + shift
    dy = (mark_bottom - my0) if mark_bottom is not None else (mark_top - my1)
    x0, y0 = min(bx0, mx0 + dx), min(by0, my0 + dy)
    x1, y1 = max(bx1, mx1 + dx), max(by1, my1 + dy)
    glyph = struct.pack(">5h", -1, x0, y0, x1, y1)
    glyph += struct.pack(">HHhh", 0x0001 | 0x0002 | 0x0004 | 0x0020 | 0x0200, base, 0, 0)  # 0x200: genişlik tabandan
    glyph += struct.pack(">HHhh", 0x0001 | 0x0002 | 0x0004, mark, dx, dy)
    if len(glyph) % 2:
        glyph += b"\0"
    chars[ord(char)] = len(glyphs)
    glyphs.append(glyph)
    metrics.append((metrics[base][0], x0))


compose("ğ", "g", "˘", mark_bottom=box(chars[ord("g")])[3] + 90, shift=30)
compose("Ğ", "G", "˘", mark_bottom=box(chars[ord("G")])[3] + 70, shift=40)
compose("ş", "s", "¸", mark_top=box(chars[ord("s")])[1] + 110, shift=-20)
compose("Ş", "S", "¸", mark_top=box(chars[ord("S")])[1] + 100)
compose("İ", "I", "˙", mark_bottom=box(chars[ord("I")])[3] + 90)

# glyf / loca / hmtx / maxp / hhea
glyf, offsets = bytearray(), [0]
for glyph in glyphs:
    glyf += glyph
    if len(glyf) % 2:
        glyf += b"\0"
    offsets.append(len(glyf))
tables[b"glyf"] = glyf
struct.pack_into(">h", head, 50, 1)  # uzun loca
tables[b"loca"] = bytearray(struct.pack(">%dI" % len(offsets), *offsets))
tables[b"hmtx"] = bytearray(b"".join(struct.pack(">Hh", *m) for m in metrics))
struct.pack_into(">H", maxp, 4, len(glyphs))
struct.pack_into(">H", maxp, 28, max(u16(maxp, 28), 2))  # maxComponentElements
struct.pack_into(">H", maxp, 30, max(u16(maxp, 30), 2))  # maxComponentDepth
struct.pack_into(">H", hhea, 34, len(glyphs))
struct.pack_into(">H", hhea, 10, max(m[0] for m in metrics))
struct.pack_into(">h", head, 38, min(s16(head, 38), min(box(i)[1] for i, g in enumerate(glyphs) if g)))
struct.pack_into(">h", head, 42, max(s16(head, 42), max(box(i)[3] for i, g in enumerate(glyphs) if g)))

# cmap: tek format 4 alt tablosu, iki platform kaydı da onu gösterir
segments = []
for code in sorted(chars):
    delta = (chars[code] - code) & 0xFFFF
    if segments and code == segments[-1][1] + 1 and delta == segments[-1][2]:
        segments[-1][1] = code
    else:
        segments.append([code, code, delta])
segments.append([0xFFFF, 0xFFFF, 1])
n = len(segments)
power = 1
while power * 2 <= n:
    power *= 2
sub = struct.pack(">7H", 4, 16 + 8 * n, 0, n * 2, power * 2, power.bit_length() - 1, n * 2 - power * 2)
sub += struct.pack(">%dH" % n, *[s[1] for s in segments]) + b"\0\0"
sub += struct.pack(">%dH" % n, *[s[0] for s in segments])
sub += struct.pack(">%dH" % n, *[s[2] for s in segments])
sub += struct.pack(">%dH" % n, *([0] * n))
tables[b"cmap"] = bytearray(struct.pack(">HH", 0, 2) + struct.pack(">HHI", 0, 3, 20) + struct.pack(">HHI", 3, 1, 20) + sub)

# post: glif adları gerekmez
tables[b"post"] = bytearray(struct.pack(">I", 0x00030000) + bytes(tables[b"post"][4:32]))
os2 = tables[b"OS/2"]
struct.pack_into(">I", os2, 42, struct.unpack(">I", os2[42:46])[0] | 0x4)  # Latin Extended-A
struct.pack_into(">H", os2, 66, min(max(chars), 0xFFFF))

# name: ayrılmış ad değişir, telif/lisans satırları (0, 7, 13, 14) aynen kalır
old = tables[b"name"]
records = u16(old, 2)
strings_at = u16(old, 4)
entries, storage = [], bytearray()
for i in range(records):
    platform, encoding, language, name_id, length, offset = struct.unpack(">6H", old[6 + i * 12:18 + i * 12])
    raw = bytes(old[strings_at + offset:strings_at + offset + length])
    if name_id in (1, 3, 4, 6, 16, 18, 20, 21):
        codec = "utf-16-be" if platform in (0, 3) else "mac-roman"
        text = raw.decode(codec).replace("Gochi Hand", "Kartopu Hand").replace("GochiHand", "KartopuHand").replace("Gochi", "Kartopu")
        raw = text.encode(codec)
    entries.append(struct.pack(">6H", platform, encoding, language, name_id, len(raw), len(storage)))
    storage += raw
tables[b"name"] = bytearray(struct.pack(">HHH", 0, records, 6 + 12 * records) + b"".join(entries) + storage)


def checksum(blob):
    blob = bytes(blob) + b"\0" * (-len(blob) % 4)
    return sum(struct.unpack(">%dI" % (len(blob) // 4), blob)) & 0xFFFFFFFF


struct.pack_into(">I", head, 8, 0)
n = len(order)
power = 1
while power * 2 <= n:
    power *= 2
font = bytearray(data[:4] + struct.pack(">4H", n, power * 16, power.bit_length() - 1, n * 16 - power * 16))
position = 12 + 16 * n
directory, body = bytearray(), bytearray()
head_at = 0
for tag in sorted(order):
    table = tables[tag]
    if tag == b"head":
        head_at = position
    directory += struct.pack(">4sIII", tag, checksum(table), position, len(table))
    padded = bytes(table) + b"\0" * (-len(table) % 4)
    body += padded
    position += len(padded)
font += directory + body
struct.pack_into(">I", font, head_at + 8, (0xB1B0AFBA - checksum(font)) & 0xFFFFFFFF)
open(target, "wb").write(font)
print("yazıldı:", target, len(font), "bayt,", len(glyphs), "glif")
