import io, struct, sys
from PIL import Image
sys.path.insert(0, '.')
from render import render

SIZES = [16, 20, 24, 32, 40, 48, 64, 256]


def bmp_entry(image):
    # Classic 32-bit DIB with an AND mask; best compatibility for small frames.
    width, height = image.size
    header = struct.pack("<IiiHHIIiiII", 40, width, height * 2, 1, 32, 0, 0, 0, 0, 0, 0)
    pixels = bytearray()
    rgba = image.load()
    for y in range(height - 1, -1, -1):
        for x in range(width):
            r, g, b, a = rgba[x, y]
            pixels += bytes((b, g, r, a))
    row_bytes = ((width + 31) // 32) * 4
    mask = bytearray()
    for y in range(height - 1, -1, -1):
        row = bytearray(row_bytes)
        for x in range(width):
            if rgba[x, y][3] == 0:
                row[x // 8] |= 0x80 >> (x % 8)
        mask += row
    return header + bytes(pixels) + bytes(mask)


def png_entry(image):
    buffer = io.BytesIO()
    image.save(buffer, format="PNG", optimize=True)
    return buffer.getvalue()


def write_ico(path):
    frames = []
    for size in SIZES:
        image = render(size).convert("RGBA")
        data = png_entry(image) if size >= 256 else bmp_entry(image)
        frames.append((size, data))
    offset = 6 + 16 * len(frames)
    directory = b""
    blobs = b""
    for size, data in frames:
        dim = 0 if size >= 256 else size
        directory += struct.pack("<BBBBHHII", dim, dim, 0, 0, 1, 32, len(data), offset + len(blobs))
        blobs += data
    with open(path, "wb") as file:
        file.write(struct.pack("<HHH", 0, 1, len(frames)) + directory + blobs)


if __name__ == "__main__":
    write_ico(sys.argv[1])
    render(256).save(sys.argv[2], optimize=True)
