"""거리 텍스처를 만든다: Kenney 팔레트의 색 변형, 창문·전조등 불빛 마스크, 한글 간판, 노면.
실행: 저장소 루트에서  python Tools/make_textures.py   (Pillow 필요)
간판 글자는 폰트를 쓰지 않고 획을 직접 그린다 (폰트 라이선스 문제를 피하려고)."""
import math, random
from PIL import Image, ImageDraw, ImageFilter

OUT = "Assets/_Project/Art/Textures/"

# 팔레트는 16열 x 4행. 한 색이 (밝은 열, 어두운 열) 두 칸을 쓰고 세로로 음영이 있다.
def cell(im, col, row):
    w, h = im.size[0] // 16, im.size[1] // 4
    return (col * w, row * h, (col + 1) * w, (row + 1) * h)

def recolor(im, col, row, rgb):
    """음영은 남기고 색만 바꾼다."""
    for c in (col - col % 2, col - col % 2 + 1):
        box = cell(im, c, row)
        gray = im.crop(box).convert("L")
        mean = sum(v * n for v, n in enumerate(gray.histogram())) / (gray.size[0] * gray.size[1])
        bands = [gray.point(lambda v, t=t: min(255, int(t * (0.35 + 0.65 * v / mean)))) for t in rgb]
        im.paste(Image.merge("RGB", bands), box[:2])

# 이름: (지붕, 벽, 받침·창틀, 나무·화단)
SUBURBAN = [
    ((205, 92, 66), (252, 234, 208), (150, 122, 112), (120, 146, 74)),
    ((72, 88, 140), (250, 214, 186), (124, 116, 134), (222, 134, 58)),
    ((58, 128, 126), (244, 238, 226), (142, 128, 120), (228, 172, 70)),
    ((140, 82, 104), (236, 206, 196), (128, 112, 122), (92, 130, 84)),
]
# (벽, 밝은 면, 지붕)
COMMERCIAL = [
    ((196, 112, 84), (248, 230, 204), (92, 74, 84)),
    ((222, 186, 146), (252, 242, 224), (110, 84, 80)),
    ((112, 122, 158), (236, 222, 214), (70, 72, 98)),
    ((186, 142, 136), (250, 226, 208), (96, 72, 88)),
]
GLASS = (72, 74, 112)   # 어두운 유리. 켜진 창문은 발광이 더해져 호박색이 된다
for i, (roof, wall, trim, leaf) in enumerate(SUBURBAN):
    im = Image.open("Tools/colormap-suburban.png").convert("RGB")
    recolor(im, 1, 1, roof); recolor(im, 7, 2, wall); recolor(im, 1, 2, trim); recolor(im, 3, 3, leaf); recolor(im, 11, 1, GLASS)
    im.save(f"{OUT}suburban_{i}.png")
for i, (wall, light, roof) in enumerate(COMMERCIAL):
    im = Image.open("Tools/colormap-commercial.png").convert("RGB")
    recolor(im, 1, 2, wall); recolor(im, 7, 2, light); recolor(im, 3, 2, roof); recolor(im, 1, 1, roof); recolor(im, 11, 1, GLASS)
    im.save(f"{OUT}commercial_{i}.png")

def mask(name, cells):
    im = Image.new("RGB", (512, 512))
    for col, row, rgb in cells:
        for c in (col - col % 2, col - col % 2 + 1):
            im.paste(rgb, cell(im, c, row))
    im.save(OUT + name)
mask("glow_windows.png", [(11, 1, (255, 255, 255))])
mask("glow_cars.png", [(5, 3, (255, 40, 25))])
mask("glow_lamp.png", [(8, 2, (255, 255, 255))])

# ---- 노면: 이어 붙여도 티가 안 나는 잔얼룩 ----
def noise(name, base, amp, size=256, seed=1):
    random.seed(seed)
    acc = [0.0] * (size * size)
    for cells, weight in ((8, .5), (32, .3), (128, .35)):
        g = [[random.random() - .5 for _ in range(cells)] for _ in range(cells)]
        for y in range(size):
            fy = y * cells / size; y0 = int(fy); ty = fy - y0; ty = ty * ty * (3 - 2 * ty)
            for x in range(size):
                fx = x * cells / size; x0 = int(fx); tx = fx - x0; tx = tx * tx * (3 - 2 * tx)
                a = g[y0][x0] * (1 - tx) + g[y0][(x0 + 1) % cells] * tx
                b = g[(y0 + 1) % cells][x0] * (1 - tx) + g[(y0 + 1) % cells][(x0 + 1) % cells] * tx
                acc[y * size + x] += (a * (1 - ty) + b * ty) * weight
    im = Image.new("RGB", (size, size))
    im.putdata([tuple(max(0, min(255, int(c * (1 + amp * v)))) for c in base) for v in acc])
    return im
noise("road", (92, 86, 98), .35).save(OUT + "road.png")
noise("grass", (128, 134, 84), .5, seed=3).save(OUT + "grass.png")
pave = noise("pave", (196, 172, 156), .22, seed=2)          # 보도블록
d = ImageDraw.Draw(pave)
for r in range(8):
    y = r * 32
    d.line((0, y, 256, y), fill=(150, 126, 120), width=2)
    for x in range(0 if r % 2 else 32, 257, 64):
        d.line((x, y, x, y + 32), fill=(150, 126, 120), width=2)
pave.save(OUT + "pave.png")
bump = Image.new("RGB", (256, 64), (244, 186, 44))           # 방지턱 사선
d = ImageDraw.Draw(bump)
for x in range(-64, 320, 64):
    d.polygon([(x, 64), (x + 32, 64), (x + 64, 0), (x + 32, 0)], fill=(244, 236, 220))
bump.save(OUT + "bump.png")

# 목적지 고리
S = 512
ring = Image.new("L", (S, S)); d = ImageDraw.Draw(ring)
d.ellipse((10, 10, S - 10, S - 10), fill=70); d.ellipse((10, 10, S - 10, S - 10), outline=255, width=26)
for k in range(24):
    d.arc((62, 62, S - 62, S - 62), k * 15, k * 15 + 8, fill=220, width=10)
ring = ring.filter(ImageFilter.GaussianBlur(3)).resize((256, 256))
Image.merge("RGBA", [Image.new("L", (256, 256), 255)] * 3 + [ring]).save(OUT + "ring.png")

# ---- 화면(UI) 그림: 흰색으로 만들고 색은 Unity에서 입힌다 ----
def ui(name, size, draw):
    im = Image.new("L", (size * 4, size * 4)); draw(ImageDraw.Draw(im), size * 4)
    im = im.resize((size, size), Image.LANCZOS)
    Image.merge("RGBA", [Image.new("L", im.size, 255)] * 3 + [im]).save(OUT + name)
def star_points(s):
    return [(s / 2 + s * r * math.sin(k * math.pi / 5), s * .53 - s * r * math.cos(k * math.pi / 5)) for k in range(10) for r in [.5 if k % 2 == 0 else .24]]
ui("ui_star.png", 128, lambda d, s: d.polygon(star_points(s), fill=255))
ui("ui_rounded.png", 64, lambda d, s: d.rounded_rectangle((0, 0, s - 1, s - 1), s * .36, fill=255))
ui("ui_arrow.png", 128, lambda d, s: d.polygon([(s * .5, s * .04), (s * .9, s * .92), (s * .5, s * .7), (s * .1, s * .92)], fill=255))
beam = Image.new("L", (4, 128)); beam.putdata([int(200 * (y / 127) ** 1.6) for y in range(128) for _ in range(4)])   # 위로 갈수록 옅은 빛기둥
Image.merge("RGBA", [Image.new("L", beam.size, 255)] * 3 + [beam]).save(OUT + "beam.png")

# ---- 한글 간판: 자모를 획(0~1 좌표)으로 정의해 조합한다 ----
C = {
    "ㄱ": [[(0, 0), (1, 0), (.95, 1)]], "ㄴ": [[(0, 0), (0, 1), (1, 1)]],
    "ㄷ": [[(1, 0), (0, 0), (0, 1), (1, 1)]], "ㅁ": [[(0, 0), (1, 0), (1, 1), (0, 1), (0, 0)]],
    "ㅂ": [[(0, 0), (0, 1), (1, 1), (1, 0)], [(0, .5), (1, .5)]],
    "ㅅ": [[(.5, 0), (.45, .4), (0, 1)], [(.48, .4), (1, 1)]], "ㅇ": "O",
    "ㅊ": [[(.35, -.12), (.65, -.12)], [(0, .22), (1, .22)], [(.5, .22), (.42, .6), (0, 1)], [(.48, .55), (1, 1)]],
    "ㅋ": [[(0, 0), (1, 0), (.95, 1)], [(0, .48), (.95, .48)]],
    "ㅌ": [[(1, 0), (0, 0), (0, 1), (1, 1)], [(0, .5), (1, .5)]],
    "ㅍ": [[(0, 0), (1, 0)], [(0, 1), (1, 1)], [(.28, 0), (.28, 1)], [(.72, 0), (.72, 1)]],
}
V = {  # (세로 모음인가, 획)
    "ㅏ": (1, [[(.25, 0), (.25, 1)], [(.25, .5), (1, .5)]]), "ㅑ": (1, [[(.25, 0), (.25, 1)], [(.25, .33), (1, .33)], [(.25, .66), (1, .66)]]),
    "ㅓ": (1, [[(.9, 0), (.9, 1)], [(.9, .5), (.1, .5)]]), "ㅣ": (1, [[(.6, 0), (.6, 1)]]),
    "ㅔ": (1, [[(.55, 0), (.55, 1)], [(1, -.05), (1, 1.05)], [(.55, .5), (.05, .5)]]),
    "ㅜ": (0, [[(0, 0), (1, 0)], [(.5, 0), (.5, 1)]]), "ㅠ": (0, [[(0, 0), (1, 0)], [(.32, 0), (.32, 1)], [(.68, 0), (.68, 1)]]),
}
def syllable(d, parts, x, y, s, w, ink):
    def put(strokes, bx):
        x0, y0, x1, y1 = x + bx[0] * s, y + bx[1] * s, x + bx[2] * s, y + bx[3] * s
        if strokes == "O":
            d.ellipse((x0, y0, x1, y1), outline=ink, width=w); return
        for st in strokes:
            pts = [(x0 + a * (x1 - x0), y0 + b * (y1 - y0)) for a, b in st]
            d.line(pts, fill=ink, width=w)
            for px, py in pts: d.ellipse((px - w / 2, py - w / 2, px + w / 2, py + w / 2), fill=ink)
    head, vowel, tail = parts[0], V[parts[1]], parts[2:]
    b = .52 if tail else 1
    if vowel[0]:
        put(C[head], (.02, .06, .5, b * .92)); put(vowel[1], (.64, 0, 1, b))
    else:
        put(C[head], (.14, 0, .86, .33 if tail else .46)); put(vowel[1], (0, .44 if tail else .66, 1, .62 if tail else 1))
    if tail: put(C[tail], (.16, .74, .88, 1))
SIGNS = {  # 파일: (글자, 바탕, 글자색)
    "gukbap": (["ㄱㅜㄱ", "ㅂㅏㅂ"], (214, 62, 40), (255, 240, 205)), "bunsik": (["ㅂㅜㄴ", "ㅅㅣㄱ"], (250, 172, 44), (120, 40, 24)),
    "chicken": (["ㅊㅣ", "ㅋㅣㄴ"], (255, 232, 186), (206, 60, 36)), "super": (["ㅅㅠ", "ㅍㅓ"], (44, 124, 116), (255, 246, 220)),
    "yakguk": (["ㅇㅑㄱ", "ㄱㅜㄱ"], (244, 248, 236), (36, 140, 90)), "setak": (["ㅅㅔ", "ㅌㅏㄱ"], (70, 104, 176), (255, 246, 226)),
    "coffee": (["ㅋㅓ", "ㅍㅣ"], (98, 60, 52), (255, 220, 160)), "mandu": (["ㅁㅏㄴ", "ㄷㅜ"], (240, 118, 96), (255, 248, 226)),
}
for name, (word, bg, ink) in SIGNS.items():
    im = Image.new("RGB", (1024, 512), bg); d = ImageDraw.Draw(im)
    d.rounded_rectangle((26, 26, 998, 486), 40, outline=ink, width=12)
    for i, syl in enumerate(word): syllable(d, syl, 150 + i * 400, 110, 300, 38, ink)
    im.resize((256, 128), Image.LANCZOS).save(f"{OUT}sign_{name}.png")

# ---- 젖은 길: 색은 반사 세기, 알파는 매끄러움. 물웅덩이는 거울처럼, 나머지는 축축하게 ----
random.seed(11)
size = 256; puddle = [0.0] * (size * size)
for cells, weight in ((4, .6), (9, .4)):   # 이어 붙여도 티가 안 나게 격자를 되감는다
    g = [[random.random() for _ in range(cells)] for _ in range(cells)]
    for y in range(size):
        for x in range(size):
            u, v = x * cells / size, y * cells / size
            i, j, a, b = int(u), int(v), u % 1, v % 1
            a, b = a * a * (3 - 2 * a), b * b * (3 - 2 * b)
            i2, j2 = (i + 1) % cells, (j + 1) % cells
            puddle[y * size + x] += weight * ((g[j][i] * (1 - a) + g[j][i2] * a) * (1 - b) + (g[j2][i] * (1 - a) + g[j2][i2] * a) * b)
im = Image.new("RGBA", (size, size))
wet = [min(1, max(0, (p - .47) / .12)) for p in puddle]
im.putdata([(int(80 + 95 * w),) * 3 + (int(150 + 95 * w),) for w in wet])
im.save(OUT + "wet.png")
