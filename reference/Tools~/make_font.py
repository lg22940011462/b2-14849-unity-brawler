"""Bake one weight of the Noto Sans SC variable font into a static TrueType font.

Unity's legacy text renders a variable font at its default instance, which for
Noto Sans SC is weight 100 (Thin). This script applies the 'gvar' deltas for a
heavier weight and drops the variation tables. Standard library only.

    python make_font.py NotoSansSC-VF.ttf NotoSansSC-Medium.ttf [weight]
"""
import struct
import sys

DROP = {"fvar", "gvar", "HVAR", "VVAR", "MVAR", "STAT", "avar", "cvar", "DSIG"}


def u16(d, o):
    return struct.unpack_from(">H", d, o)[0]


def s16(d, o):
    return struct.unpack_from(">h", d, o)[0]


def u32(d, o):
    return struct.unpack_from(">I", d, o)[0]


def f2dot14(d, o):
    return s16(d, o) / 16384.0


def read_tables(data):
    tables = {}
    for i in range(u16(data, 4)):
        tag, _, offset, length = struct.unpack_from(">4sIII", data, 12 + 16 * i)
        tables[tag.decode("latin-1")] = data[offset:offset + length]
    return tables


def normalized_weight(tables, weight):
    fvar = tables["fvar"]
    axes_offset, axis_count, axis_size = u16(fvar, 4), u16(fvar, 8), u16(fvar, 10)
    assert axis_count == 1, "expected a single weight axis"
    tag, low, default, high = struct.unpack_from(">4siii", fvar, axes_offset)
    assert tag == b"wght"
    low, default, high = low / 65536, default / 65536, high / 65536
    weight = max(low, min(high, weight))
    value = (weight - default) / (high - default) if weight >= default else (weight - default) / (default - low)
    avar = tables.get("avar")
    if avar:
        count = u16(avar, 8)
        pairs = [(f2dot14(avar, 10 + 4 * i), f2dot14(avar, 12 + 4 * i)) for i in range(count)]
        for (a0, b0), (a1, b1) in zip(pairs, pairs[1:]):
            if a0 <= value <= a1:
                return b0 if a1 == a0 else b0 + (b1 - b0) * (value - a0) / (a1 - a0)
    return value


def parse_glyph(raw):
    """Return (kind, data): simple -> (ends, flags, points), composite -> components."""
    if not raw:
        return "empty", None
    contours = s16(raw, 0)
    pos = 10
    if contours >= 0:
        ends = [u16(raw, pos + 2 * i) for i in range(contours)]
        pos += 2 * contours
        pos += 2 + u16(raw, pos)
        total = ends[-1] + 1 if ends else 0
        flags = []
        while len(flags) < total:
            flag = raw[pos]
            pos += 1
            flags.append(flag)
            if flag & 0x08:
                flags.extend([flag] * raw[pos])
                pos += 1
        coords = []
        for short_bit, same_bit in ((0x02, 0x10), (0x04, 0x20)):
            value, axis = 0, []
            for flag in flags:
                if flag & short_bit:
                    value += raw[pos] if flag & same_bit else -raw[pos]
                    pos += 1
                elif not flag & same_bit:
                    value += s16(raw, pos)
                    pos += 2
                axis.append(value)
            coords.append(axis)
        return "simple", (ends, flags, list(zip(*coords)))
    components = []
    while True:
        flags, glyph = u16(raw, pos), u16(raw, pos + 2)
        pos += 4
        if flags & 0x0001:
            a, b = struct.unpack_from(">hh", raw, pos)
            pos += 4
        else:
            a, b = struct.unpack_from(">bb", raw, pos)
            pos += 2
        size = 2 if flags & 0x0008 else 4 if flags & 0x0040 else 8 if flags & 0x0080 else 0
        transform = raw[pos:pos + size]
        pos += size
        components.append([flags, glyph, a, b, transform])
        if not flags & 0x0020:
            return "composite", components


def packed_points(d, pos):
    count = d[pos]
    pos += 1
    if count == 0:
        return None, pos
    if count & 0x80:
        count = ((count & 0x7F) << 8) | d[pos]
        pos += 1
    points, last = [], 0
    while len(points) < count:
        control = d[pos]
        pos += 1
        for _ in range((control & 0x7F) + 1):
            if control & 0x80:
                last += u16(d, pos)
                pos += 2
            else:
                last += d[pos]
                pos += 1
            points.append(last)
    return points, pos


def packed_deltas(d, pos, count):
    deltas = []
    while len(deltas) < count:
        control = d[pos]
        pos += 1
        run = (control & 0x3F) + 1
        kind = control & 0xC0
        if kind == 0x80:
            deltas.extend([0] * run)
        elif kind == 0x40:
            deltas.extend(struct.unpack_from(">%dh" % run, d, pos))
            pos += 2 * run
        elif kind == 0xC0:
            deltas.extend(struct.unpack_from(">%di" % run, d, pos))
            pos += 4 * run
        else:
            deltas.extend(struct.unpack_from(">%db" % run, d, pos))
            pos += run
    return deltas, pos


def interpolate(deltas, touched, points, ends):
    """Infer deltas of untouched outline points (the 'IUP' step of the spec)."""
    start = 0
    for end in ends:
        anchors = [i for i in range(start, end + 1) if touched[i]]
        if anchors:
            for k, a in enumerate(anchors):
                b = anchors[(k + 1) % len(anchors)]
                i = start if a == end else a + 1
                while i != b and not touched[i]:
                    for axis in (0, 1):
                        ca, cb, p = points[a][axis], points[b][axis], points[i][axis]
                        da, db = deltas[a][axis], deltas[b][axis]
                        if ca == cb:
                            value = da if da == db else 0
                        else:
                            if ca > cb:
                                ca, cb, da, db = cb, ca, db, da
                            value = da if p <= ca else db if p >= cb else da + (db - da) * (p - ca) / (cb - ca)
                        deltas[i][axis] = value
                    i = start if i == end else i + 1
        start = end + 1


def glyph_deltas(gvar, index, coordinate, points, ends, shared_tuples):
    """points includes the four phantom points; returns summed deltas per point."""
    flags = u16(gvar, 14)
    array = u32(gvar, 16)
    if flags & 1:
        first, last = u32(gvar, 20 + 4 * index), u32(gvar, 24 + 4 * index)
    else:
        first, last = 2 * u16(gvar, 20 + 2 * index), 2 * u16(gvar, 22 + 2 * index)
    total = [[0.0, 0.0] for _ in points]
    if first == last:
        return total
    base = array + first
    count = u16(gvar, base)
    data = base + u16(gvar, base + 2)
    header = base + 4
    shared = None
    if count & 0x8000:
        shared, data = packed_points(gvar, data)
    for _ in range(count & 0x0FFF):
        size, index_flags = u16(gvar, header), u16(gvar, header + 2)
        header += 4
        if index_flags & 0x8000:
            peak = f2dot14(gvar, header)
            header += 2
        else:
            peak = shared_tuples[index_flags & 0x0FFF]
        low, high = min(0.0, peak), max(0.0, peak)
        intermediate = bool(index_flags & 0x4000)
        if intermediate:
            low, high = f2dot14(gvar, header), f2dot14(gvar, header + 2)
            header += 4
        next_data = data + size
        if peak == 0 or coordinate == peak:
            scalar = 1.0
        elif coordinate <= low or coordinate >= high:
            scalar = 0.0
        elif not intermediate:
            scalar = coordinate / peak
        elif coordinate < peak:
            scalar = (coordinate - low) / (peak - low)
        else:
            scalar = (high - coordinate) / (high - peak)
        if scalar:
            pos = data
            numbers = shared
            if index_flags & 0x2000:
                numbers, pos = packed_points(gvar, pos)
            if numbers is None:
                numbers = range(len(points))
            xs, pos = packed_deltas(gvar, pos, len(numbers))
            ys, pos = packed_deltas(gvar, pos, len(numbers))
            deltas = [[0.0, 0.0] for _ in points]
            touched = [False] * len(points)
            for n, x, y in zip(numbers, xs, ys):
                if n < len(points):
                    deltas[n] = [x, y]
                    touched[n] = True
            if ends is not None and not all(touched):
                interpolate(deltas, touched, points, ends)
            for total_point, delta in zip(total, deltas):
                total_point[0] += delta[0] * scalar
                total_point[1] += delta[1] * scalar
        data = next_data
    return total


def outline_points(glyphs, index, depth=0):
    kind, data = glyphs[index]
    if kind == "simple":
        return data[2]
    if kind == "empty" or depth > 8:
        return []
    result = []
    for flags, child, a, b, transform in data:
        xx, xy, yx, yy = 1.0, 0.0, 0.0, 1.0
        if len(transform) == 2:
            xx = yy = f2dot14(transform, 0)
        elif len(transform) == 4:
            xx, yy = f2dot14(transform, 0), f2dot14(transform, 2)
        elif len(transform) == 8:
            xx, xy, yx, yy = (f2dot14(transform, 2 * i) for i in range(4))
        dx, dy = (a, b) if flags & 0x0002 else (0, 0)
        result.extend((x * xx + y * yx + dx, x * xy + y * yy + dy)
                      for x, y in outline_points(glyphs, child, depth + 1))
    return result


def bounds(points):
    if not points:
        return 0, 0, 0, 0
    xs, ys = [p[0] for p in points], [p[1] for p in points]
    return round(min(xs)), round(min(ys)), round(max(xs)), round(max(ys))


def encode_glyph(kind, data, box):
    if kind == "empty":
        return b""
    out = bytearray()
    if kind == "simple":
        ends, flags, points = data
        out += struct.pack(">hhhhh", len(ends), *box)
        out += struct.pack(">%dH" % len(ends), *ends)
        out += struct.pack(">H", 0)
        new_flags, xs, ys = bytearray(), bytearray(), bytearray()
        px = py = 0
        for flag, (x, y) in zip(flags, points):
            code = flag & 0x41  # on-curve and overlap bits
            for delta, short_bit, same_bit, buffer in ((x - px, 0x02, 0x10, xs), (y - py, 0x04, 0x20, ys)):
                if delta == 0:
                    code |= same_bit
                elif -255 <= delta <= 255:
                    code |= short_bit | (same_bit if delta > 0 else 0)
                    buffer.append(abs(delta))
                else:
                    buffer += struct.pack(">h", delta)
            new_flags.append(code)
            px, py = x, y
        out += new_flags + xs + ys
    else:
        out += struct.pack(">hhhhh", -1, *box)
        for flags, glyph, a, b, transform in data:
            flags = (flags | 0x0001) & ~0x0100
            out += struct.pack(">HH", flags, glyph)
            out += struct.pack(">hh", a, b) if flags & 0x0002 else struct.pack(">HH", a, b)
            out += transform
    while len(out) % 4:
        out.append(0)
    return bytes(out)


def rename(name_table):
    count, storage = u16(name_table, 2), u16(name_table, 4)
    records, strings = [], bytearray()
    for i in range(count):
        platform, encoding, language, name_id, length, offset = struct.unpack_from(">6H", name_table, 6 + 12 * i)
        value = name_table[storage + offset:storage + offset + length]
        codec = "utf-16-be" if platform in (0, 3) else "latin-1"
        value = value.decode(codec).replace("Thin", "Medium").encode(codec)
        records.append((platform, encoding, language, name_id, len(value), len(strings)))
        strings += value
    out = struct.pack(">3H", 0, len(records), 6 + 12 * len(records))
    return out + b"".join(struct.pack(">6H", *r) for r in records) + bytes(strings)


def checksum(data):
    data = data + b"\0" * (-len(data) % 4)
    return sum(struct.unpack(">%dI" % (len(data) // 4), data)) & 0xFFFFFFFF


def write_font(path, version, tables):
    tags = sorted(tables)
    power = 1
    while power * 2 <= len(tags):
        power *= 2
    header = struct.pack(">4sHHHH", version, len(tags), power * 16, power.bit_length() - 1, len(tags) * 16 - power * 16)
    offset = 12 + 16 * len(tags)
    directory, body = bytearray(), bytearray()
    head_at = 0
    for tag in tags:
        table = tables[tag]
        directory += struct.pack(">4sIII", tag.encode("latin-1"), checksum(table), offset + len(body), len(table))
        if tag == "head":
            head_at = offset + len(body)
        body += table + b"\0" * (-len(table) % 4)
    font = bytearray(header + directory + body)
    struct.pack_into(">I", font, head_at + 8, (0xB1B0AFBA - checksum(bytes(font))) & 0xFFFFFFFF)
    with open(path, "wb") as f:
        f.write(font)


def main(source, target, weight=500):
    with open(source, "rb") as f:
        data = f.read()
    tables = read_tables(data)
    coordinate = normalized_weight(tables, weight)
    gvar = tables["gvar"]
    shared_offset = u32(gvar, 8)
    shared_tuples = [f2dot14(gvar, shared_offset + 2 * i) for i in range(u16(gvar, 6))]

    count = u16(tables["maxp"], 4)
    long_loca = s16(tables["head"], 50) == 1
    loca = tables["loca"]
    offsets = [u32(loca, 4 * i) if long_loca else 2 * u16(loca, 2 * i) for i in range(count + 1)]
    glyphs = [parse_glyph(tables["glyf"][offsets[i]:offsets[i + 1]]) for i in range(count)]

    metrics_count = u16(tables["hhea"], 34)
    hmtx = tables["hmtx"]
    metrics = []
    for i in range(count):
        if i < metrics_count:
            metrics.append((u16(hmtx, 4 * i), s16(hmtx, 4 * i + 2)))
        else:
            metrics.append((metrics[metrics_count - 1][0], s16(hmtx, 4 * metrics_count + 2 * (i - metrics_count))))

    origins, advances = [], []
    for i, (kind, content) in enumerate(glyphs):
        if kind == "simple":
            ends, _, outline = content
        elif kind == "composite":
            ends, outline = None, [(c[2], c[3]) for c in content]
        else:
            ends, outline = None, []
        x_min = bounds(outline_points(glyphs, i))[0] if kind == "simple" else 0
        advance, lsb = metrics[i]
        left = x_min - lsb if kind == "simple" else 0
        phantom = [(left, 0), (left + advance, 0), (0, 0), (0, 0)]
        points = list(outline) + phantom
        deltas = glyph_deltas(gvar, i, coordinate, points, ends, shared_tuples)
        moved = [(round(p[0] + d[0]), round(p[1] + d[1])) for p, d in zip(points, deltas)]
        origins.append(moved[-4][0] if kind == "simple" else 0)
        advances.append(max(0, moved[-3][0] - moved[-4][0]))
        if kind == "simple":
            glyphs[i] = (kind, (ends, content[1], [(x - origins[i], y) for x, y in moved[:-4]]))
        elif kind == "composite":
            for component, (x, y) in zip(content, moved[:-4]):
                if component[0] & 0x0002:
                    component[2], component[3] = x, y

    glyf, new_loca, new_hmtx = bytearray(), [0], bytearray()
    font_box = [32767, 32767, -32768, -32768]
    for i, (kind, content) in enumerate(glyphs):
        box = bounds(outline_points(glyphs, i))
        glyf += encode_glyph(kind, content, box)
        new_loca.append(len(glyf))
        new_hmtx += struct.pack(">Hh", advances[i], box[0])
        if kind != "empty":
            font_box = [min(font_box[0], box[0]), min(font_box[1], box[1]),
                        max(font_box[2], box[2]), max(font_box[3], box[3])]

    head = bytearray(tables["head"])
    struct.pack_into(">I", head, 8, 0)
    struct.pack_into(">hhhh", head, 36, *font_box)
    struct.pack_into(">h", head, 50, 1)
    hhea = bytearray(tables["hhea"])
    struct.pack_into(">H", hhea, 10, max(advances))
    struct.pack_into(">H", hhea, 34, count)
    os2 = bytearray(tables["OS/2"])
    struct.pack_into(">H", os2, 4, int(weight))

    result = {tag: table for tag, table in tables.items() if tag not in DROP}
    result.update({
        "glyf": bytes(glyf),
        "loca": struct.pack(">%dI" % len(new_loca), *new_loca),
        "hmtx": bytes(new_hmtx),
        "head": bytes(head),
        "hhea": bytes(hhea),
        "OS/2": bytes(os2),
        "name": rename(tables["name"]),
    })
    write_font(target, data[:4], result)
    print("wrote %s: %d glyphs, weight %s (normalized %.3f)" % (target, count, weight, coordinate))


if __name__ == "__main__":
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2], float(sys.argv[3]) if len(sys.argv) > 3 else 500)
