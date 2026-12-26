"""Draws installer/banner/*.bmp: the strip on top of the setup window, after the look of the iMesh 12 installer.
Everything here is drawn by code; coordinates are pixels of a 984x113 strip."""
import re
from PIL import Image, ImageChops, ImageDraw, ImageFont
K, W, H = 4, 984, 113
SKY, SQUARE, CLOUD, BODY, WING = (0, 177, 255), (62, 196, 253), (222, 243, 253), (228, 90, 36), (211, 40, 45)

def art():
    im = Image.new('RGB', (W * K, H * K), SKY); d = ImageDraw.Draw(im)
    dot = lambda x, y, rx, c, ry=None: d.ellipse([(x - rx) * K, (y - (ry or rx)) * K, (x + rx) * K, (y + (ry or rx)) * K], fill=c)
    shape = lambda pts, c: d.polygon([(x * K, y * K) for x, y in pts], fill=c)
    for x, y in ((570, 26), (616, 26), (548, 71), (594, 71), (616, 71), (640, 71), (616, 94), (640, 94), (662, 94), (662, 71), (686, 71), (708, 94), (730, 71),
                 (846, 71), (870, 71), (846, 94), (870, 94), (892, 71), (914, 94), (868, 26), (956, 26), (956, 71), (936, 48)):
        d.rectangle([x * K, y * K, (x + 15) * K, (y + 15) * K], fill=SQUARE)
    # the cloud: a pale rim, then white
    for grow, c in ((7, CLOUD), (0, 'white')):
        d.rectangle([0, 0, (440 + grow) * K, H * K], fill=c)
        for x, y, r in ((452, 22, 52), (476, 66, 34), (508, 96, 30), (430, 92, 58)): dot(x, y, r + grow, c)
    for x, y, r in ((30, -6, 34), (120, 4, 30), (0, 60, 26), (300, -14, 40)): dot(x, y, r, (240, 250, 255))
    # the bird
    d.line([(772 * K, 98 * K), (786 * K, 112 * K)], fill=(30, 20, 20), width=3 * K); d.line([(796 * K, 94 * K), (812 * K, 110 * K), (820 * K, 109 * K)], fill=(30, 20, 20), width=3 * K)
    shape([(796, 70), (858, 73), (866, 79), (858, 86), (806, 90)], WING)
    shape([(724, 62), (688, 34), (716, 26)], WING); shape([(790, 68), (812, 28), (842, 54)], WING)
    for x, y, rx, ry in ((690, 20, 20, 9), (686, 34, 15, 8), (694, 47, 15, 8), (704, 26, 14, 12), (706, 58, 12, 7)): dot(x, y, rx, WING, ry)
    for x, y, rx, ry in ((832, 27, 19, 8), (836, 41, 15, 8), (828, 54, 15, 8), (814, 40, 14, 14), (812, 64, 12, 7)): dot(x, y, rx, WING, ry)
    dot(747, 38, 33, BODY, 31); dot(764, 66, 43, BODY, 39)
    for x in (731, 764): dot(x, 29, 8, 'white'); dot(x + 1, 30, 3, (40, 20, 20))
    shape([(731, 41), (745, 46), (734, 53), (739, 47)], (255, 196, 40))
    # the notes
    dot(925, 76, 11, 'white', 8); d.line([(934 * K, 74 * K), (936 * K, 44 * K)], fill='white', width=4 * K); shape([(934, 44), (940, 44), (951, 60), (945, 68), (944, 60), (936, 54)], 'white')
    dot(884, 30, 5, 'white', 4); dot(898, 28, 5, 'white', 4); d.line([(888 * K, 29 * K), (890 * K, 17 * K)], fill='white', width=2 * K); d.line([(902 * K, 27 * K), (904 * K, 15 * K)], fill='white', width=2 * K); shape([(889, 16), (905, 14), (905, 19), (889, 21)], 'white')
    return im

def word():
    text = re.search(r'Word = "([^"]+)"', open('src/Logo.cs', encoding='utf8').read()).group(1); m = Image.new('1', (W * K, H * K))
    for part in re.findall(r'M([^Z]+)Z', text):
        p = [tuple(float(v) * K for v in q.split(',')) for q in part.replace('L', ' ').split()]
        one = Image.new('1', m.size); ImageDraw.Draw(one).polygon(p, fill=1); m = ImageChops.logical_xor(m, one)
    return m.crop(m.getbbox())

for lang in ('en', 'he'):
    im = art(); d = ImageDraw.Draw(im); w = word(); bug = Image.open('docs/icon.png').convert('RGBA').resize((62 * K, 62 * K), Image.LANCZOS)
    if lang == 'he':
        im = im.transpose(Image.FLIP_LEFT_RIGHT); d = ImageDraw.Draw(im); f = ImageFont.truetype('arial.ttf', 40 * K, layout_engine=ImageFont.Layout.BASIC); t = 'התקנה'[::-1]  # drawn left to right
        right = W - 45; im.paste('black', (right * K - w.width, 32 * K), w); left = right * K - w.width - 72 * K; im.paste(bug, (left, 27 * K), bug); d.text((left - 24 * K, 88 * K), t, font=f, fill='black', anchor='rs')
    else:
        im.paste(bug, (45 * K, 27 * K), bug); im.paste('black', (117 * K, 32 * K), w); d.text((280 * K, 84 * K), 'Installation', font=ImageFont.truetype('ARIALN.TTF', 42 * K), fill='black', anchor='ls')
    for scale in (100, 125, 150, 175, 200): im.resize((round(497 * scale / 100), round(57 * scale / 100)), Image.LANCZOS).save(f'installer/banner/{lang}{scale}.bmp')
