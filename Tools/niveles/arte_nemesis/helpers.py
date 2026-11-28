import os, sys, random, math
from PIL import Image, ImageDraw, ImageFilter, ImageChops
S = 2
LINEA = (10, 13, 20, 255)
AC0 = (22, 28, 38, 255)      # acero muy oscuro
AC1 = (38, 48, 62, 255)
AC2 = (58, 72, 90, 255)
AC3 = (86, 104, 126, 255)
AC4 = (128, 150, 172, 255)
BRI = (178, 200, 218, 255)
CIAN = (70, 240, 255, 255)
CIAN_OSC = (20, 110, 130, 255)
ROJO = (255, 70, 55, 255)
AMBAR = (255, 180, 60, 255)
OXIDO = (110, 66, 40, 255)
OXIDO2 = (150, 92, 52, 255)
VERDE0 = (14, 40, 22, 255)
VERDE1 = (40, 104, 52, 255)
VERDE2 = (92, 178, 92, 255)
VERDE3 = (150, 222, 130, 255)
INFO = {}   # nombre -> dict de tamaño para el JSON de arte


# ───────────────────────── utilidades ─────────────────────────
def L(w, h):
    return Image.new('RGBA', (int(w * S), int(h * S)), (0, 0, 0, 0))


def mix(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(4))


def grad(w, h, c0, c1, vertical=True, curva=1.0):
    g = Image.new('RGBA', (w, h))
    px = g.load()
    n = h if vertical else w
    filas = [mix(c0, c1, (i / max(1, n - 1)) ** curva) for i in range(n)]
    d = ImageDraw.Draw(g)
    for i, c in enumerate(filas):
        if vertical: d.line([(0, i), (w, i)], fill=c)
        else: d.line([(i, 0), (i, h)], fill=c)
    return g


def cilindro(w, h, base, vertical=False, brillo=0.55):
    """Gradiente de cilindro: oscuro en los bordes, brillo cerca de un tercio."""
    g = Image.new('RGBA', (w, h))
    d = ImageDraw.Draw(g)
    n = w if vertical else h
    for i in range(n):
        t = i / max(1, n - 1)
        k = math.sin(t * math.pi) ** 0.7
        hl = math.exp(-((t - 0.3) ** 2) / 0.012) * brillo
        c = tuple(min(255, int(base[j] * (0.35 + 0.75 * k) + 255 * hl * 0.35)) for j in range(3)) + (255,)
        if vertical: d.line([(i, 0), (i, h)], fill=c)
        else: d.line([(0, i), (w, i)], fill=c)
    return g


def rellenar(im, mask, fill):
    """Pinta 'fill' (color o imagen) a través de la máscara L."""
    if isinstance(fill, tuple): fill = Image.new('RGBA', im.size, fill)
    elif fill.size != im.size:
        f2 = Image.new('RGBA', im.size, (0, 0, 0, 0)); f2.paste(fill, (0, 0)); fill = f2
    im.alpha_composite(Image.composite(fill, Image.new('RGBA', im.size, (0, 0, 0, 0)), mask))


def mascara(im_size, forma, *args, **kw):
    m = Image.new('L', im_size, 0)
    getattr(ImageDraw.Draw(m), forma)(*args, fill=255, **kw)
    return m


def rect_grad(im, box, c0, c1, vertical=True, radio=0, curva=1.0):
    x0, y0, x1, y1 = [int(v) for v in box]
    if x1 <= x0 or y1 <= y0: return
    m = Image.new('L', im.size, 0)
    ImageDraw.Draw(m).rounded_rectangle([x0, y0, x1, y1], radius=radio, fill=255)
    g = grad(x1 - x0 + 1, y1 - y0 + 1, c0, c1, vertical, curva)
    full = Image.new('RGBA', im.size, (0, 0, 0, 0)); full.paste(g, (x0, y0))
    im.alpha_composite(Image.composite(full, Image.new('RGBA', im.size, (0, 0, 0, 0)), m))


def contorno(im, grosor=3, color=LINEA):
    """Contorno oscuro alrededor de todo lo dibujado (como el arte del Nivel 1)."""
    a = im.split()[3].point(lambda v: 255 if v > 40 else 0)
    k = grosor * 2 + 1
    dil = a.filter(ImageFilter.MaxFilter(k if k % 2 else k + 1))
    base = Image.new('RGBA', im.size, color[:3] + (0,))
    base.putalpha(dil)
    base.alpha_composite(im)
    return base


def textura(im, fuerza=10, semilla=1, escala=4):
    """Grano de pintura sutil donde hay color."""
    r = random.Random(semilla)
    w, h = im.size
    n = Image.new('L', (w // escala + 1, h // escala + 1))
    n.putdata([128 + r.randint(-fuerza, fuerza) for _ in range(n.size[0] * n.size[1])])
    n = n.resize((w, h), Image.BICUBIC)
    rgb = im.convert('RGB')
    add = Image.merge('RGB', (n, n, n))
    out = ImageChops.add(ImageChops.subtract(rgb, Image.new('RGB', im.size, (128, 128, 128))), add, 1, -0) if False else None
    # suma con signo: (c + n - 128)
    r_, g_, b_ = rgb.split()
    def sumar(c):
        return ImageChops.subtract(ImageChops.add(c, n), Image.new('L', im.size, 128))
    res = Image.merge('RGBA', (sumar(r_), sumar(g_), sumar(b_), im.split()[3]))
    return res


def remache(d, x, y, r, base=AC2):
    d.ellipse([x - r, y - r, x + r, y + r], fill=AC0)
    d.ellipse([x - r * 0.8, y - r * 0.8, x + r * 0.8, y + r * 0.8], fill=base)
    d.ellipse([x - r * 0.55, y - r * 0.6, x + r * 0.1, y - r * 0.05], fill=AC4)


def resplandor(im, cx, cy, radio, color, fuerza=0.8):
    g = Image.new('RGBA', im.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(g)
    pasos = 14
    for i in range(pasos, 0, -1):
        t = i / pasos
        a = int(255 * fuerza * (1 - t) ** 1.6)
        rr = radio * t
        d.ellipse([cx - rr, cy - rr, cx + rr, cy + rr], fill=color[:3] + (a,))
    g = g.filter(ImageFilter.GaussianBlur(radio * 0.08 + 1))
    im.alpha_composite(g)


def oxido(im, x, y, largo, ancho, semilla):
    """Chorreado de óxido hacia abajo."""
    r = random.Random(semilla)
    capa = Image.new('RGBA', im.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(capa)
    for k in range(r.randint(2, 4)):
        xx = x + r.uniform(-ancho, ancho)
        l = largo * r.uniform(0.4, 1.0)
        w = ancho * r.uniform(0.25, 0.6)
        for i in range(int(l)):
            t = i / max(1, l)
            a = int(150 * (1 - t) ** 1.3)
            d.line([(xx - w * (1 - t * 0.7), y + i), (xx + w * (1 - t * 0.7), y + i)], fill=OXIDO[:3] + (a,))
    im.alpha_composite(capa.filter(ImageFilter.GaussianBlur(1.2)))


def mugre(im, semilla, cantidad=0.25):
    """Manchas oscuras suaves (suciedad / humedad)."""
    r = random.Random(semilla)
    w, h = im.size
    capa = Image.new('RGBA', im.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(capa)
    for _ in range(int(12 * cantidad * (w * h) / 200000) + 2):
        x, y = r.uniform(0, w), r.uniform(0, h)
        rr = r.uniform(w * 0.05, w * 0.18)
        d.ellipse([x - rr, y - rr * 0.6, x + rr, y + rr * 0.6], fill=(5, 8, 12, r.randint(25, 60)))
    capa = capa.filter(ImageFilter.GaussianBlur(w * 0.03 + 2))
    a = ImageChops.multiply(capa.split()[3], im.split()[3])
    capa.putalpha(a)
    im.alpha_composite(capa)


_HOJAS = {}
def hoja(largo, ancho, oscuro, claro):
    k = (int(largo), int(ancho), oscuro, claro)
    if k in _HOJAS: return _HOJAS[k]
    w, h = int(ancho) + 6, int(largo) + 6
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    m = Image.new('L', (w, h), 0)
    ImageDraw.Draw(m).rounded_rectangle([3, 3, w - 3, h - 3], radius=int(ancho / 2), fill=255)
    g = grad(w, h, claro, oscuro, True, 1.3)
    im.paste(g, (0, 0), m)
    # brillo lateral
    d = ImageDraw.Draw(im)
    d.line([(w * 0.35, h * 0.15), (w * 0.35, h * 0.55)], fill=VERDE3[:3] + (90,), width=max(1, int(ancho * 0.18)))
    im = contorno(im, 2)
    _HOJAS[k] = im
    return im


def mechon(im, x, y, tam, angulo=-90, n=None, semilla=0, abre=55, oscuro=VERDE0, claro=VERDE2):
    """Mechón de musgo con hojas redondas (como el musgo del Nivel 1). angulo: hacia dónde crece."""
    r = random.Random(semilla)
    tam = tam * 1.5
    n = int((n or max(4, int(tam / 6))) * 1.6)
    for i in range(n):
        a = angulo + r.uniform(-abre, abre)
        largo = tam * r.uniform(0.55, 1.0)
        ancho = max(5, tam * r.uniform(0.2, 0.3))
        h = hoja(largo, ancho, oscuro, claro if r.random() < 0.7 else VERDE3)
        h = h.rotate(-(a + 90), expand=True, resample=Image.BICUBIC)
        dx = math.cos(math.radians(a)) * largo * 0.42
        dy = math.sin(math.radians(a)) * largo * 0.42
        im.alpha_composite(h, (int(x + dx - h.width / 2 + r.uniform(-tam * 0.25, tam * 0.25)), int(y + dy - h.height / 2)))


