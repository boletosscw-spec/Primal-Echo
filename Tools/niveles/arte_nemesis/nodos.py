# Nodos de energía de NÉMESIS como RACKS DE SERVIDOR (cuadros de 256x384, pie a 13 px del borde de abajo).
# Nodo_Activo (8), Nodo_Golpe (4), Nodo_Roto (10). Uso: python3 nodos.py carpeta_salida
import sys, os
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'helpers.py'), encoding='utf-8').read())

OUT = sys.argv[1]
FW, FH = 256, 384
X0, X1, Y0, Y1 = 50, 206, 70, 371        # caja del rack (px finales)
NUC = (78, 150, 178, 238)                 # ventana del núcleo de energía


def capa():
    return Image.new('RGBA', (FW * S, FH * S), (0, 0, 0, 0))


def cables_arriba(im, k, vivo=True, cortados=0.0):
    """Cables gruesos que suben del rack hacia el ojo (salen del cuadro por arriba)."""
    d = ImageDraw.Draw(im)
    s = S
    for j, (x, c) in enumerate(((96, (34, 36, 44, 255)), (118, (70, 24, 24, 255)), (140, (28, 44, 64, 255)), (160, (34, 36, 44, 255)))):
        top = 0 if cortados <= 0 else int(40 + 60 * cortados + j * 8)
        xx = x + (j - 1.5) * 3
        d.line([(xx * s, Y0 * s), ((xx + (j - 1.5) * 4) * s, top * s)], fill=c, width=7 * s)
        d.line([((xx - 2) * s, Y0 * s), ((xx - 2 + (j - 1.5) * 4) * s, top * s)], fill=tuple(min(255, v + 40) for v in c[:3]) + (255,), width=s)
        if vivo and j in (1, 2):
            # pulsos de energía que suben por el cable
            for p in range(2):
                yy = Y0 - ((k * 9 + p * 34 + j * 13) % 70)
                if yy < 2: continue
                px = xx + (j - 1.5) * 4 * (1 - yy / Y0)
                d.ellipse([(px - 3) * s, (yy - 4) * s, (px + 3) * s, (yy + 4) * s], fill=CIAN)
                resplandor(im, px * s, yy * s, 10 * s, CIAN, 0.5)
                d = ImageDraw.Draw(im)
        if cortados > 0:
            # punta pelada con chispa
            d.ellipse([(xx - 4) * s, (top - 4) * s, (xx + 4) * s, (top + 4) * s], fill=(200, 140, 60, 255))


def rack(im, k, brillo=1.0, luces=True, roto=0.0):
    s = S
    d = ImageDraw.Draw(im)
    # cuerpo
    rect_grad(im, (X0 * s, Y0 * s, X1 * s, Y1 * s), AC3, AC0, False, radio=6 * s)
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([X0 * s, Y0 * s, X1 * s, Y1 * s], radius=6 * s, outline=LINEA, width=3 * s)
    d.line([((X0 + 6) * s, (Y0 + 4) * s), ((X1 - 6) * s, (Y0 + 4) * s)], fill=AC4, width=2 * s)
    # tapa superior con remaches
    rect_grad(im, ((X0 - 6) * s, (Y0 - 4) * s, (X1 + 6) * s, (Y0 + 14) * s), AC4, AC1, True, radio=3 * s)
    d = ImageDraw.Draw(im)
    for x in (X0 + 6, X1 - 6, (X0 + X1) // 2):
        remache(d, x * s, (Y0 + 5) * s, 3 * s)
    # cuchillas de servidor arriba y abajo del núcleo
    filas = [(Y0 + 22 + i * 26) for i in range(3)] + [(NUC[3] + 10 + i * 26) for i in range(4)]
    for i, y0 in enumerate(filas):
        if y0 + 22 > Y1 - 22: break
        rect_grad(im, ((X0 + 10) * s, y0 * s, (X1 - 10) * s, (y0 + 20) * s), AC3, AC1, True, radio=3 * s)
        d = ImageDraw.Draw(im)
        d.rounded_rectangle([(X0 + 10) * s, y0 * s, (X1 - 10) * s, (y0 + 20) * s], radius=3 * s, outline=AC0, width=s)
        for j in range(9):
            d.line([((X0 + 18 + j * 6) * s, (y0 + 4) * s), ((X0 + 18 + j * 6) * s, (y0 + 16) * s)], fill=AC0, width=2 * s)
        for j in range(3):
            on = luces and ((i * 7 + j * 3 + k * (j + 1)) % 5) < 3
            c = (CIAN, (90, 255, 140, 255), ROJO)[j] if on else (30, 36, 44, 255)
            cx, cy = (X1 - 44 + j * 11) * s, (y0 + 10) * s
            d.ellipse([cx - 3 * s, cy - 3 * s, cx + 3 * s, cy + 3 * s], fill=c)
            if on: resplandor(im, cx, cy, 8 * s, c, 0.3 * brillo); d = ImageDraw.Draw(im)
    # base con franja de peligro
    rect_grad(im, ((X0 - 8) * s, (Y1 - 16) * s, (X1 + 8) * s, Y1 * s), AC2, AC0, True, radio=2 * s)
    d = ImageDraw.Draw(im)
    for x in range(X0 - 8, X1 + 8, 14):
        d.polygon([(x * s, (Y1 - 4) * s), ((x + 7) * s, (Y1 - 14) * s), ((x + 12) * s, (Y1 - 14) * s), ((x + 5) * s, (Y1 - 4) * s)], fill=(200, 160, 40, 255))
    # musgo en una esquina
    for (x, y, r) in ((X0 + 4, Y1 - 18, 7), (X0 + 14, Y1 - 15, 5), (X1 - 6, Y0 + 2, 5)):
        d.ellipse([(x - r) * s, (y - r) * s, (x + r) * s, (y + r) * s], fill=VERDE1)
        d.ellipse([(x - r * 0.6) * s, (y - r) * s, (x + r * 0.3) * s, (y - r * 0.2) * s], fill=VERDE2)
    return im


def nucleo(im, pulso, color=CIAN, grietas=0.0, vacio=False):
    """Ventana de vidrio con el cristal de energía; 'pulso' 0..1 controla el brillo."""
    s = S
    x0, y0, x1, y1 = NUC
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([(x0 - 6) * s, (y0 - 6) * s, (x1 + 6) * s, (y1 + 6) * s], radius=8 * s, fill=AC1, outline=LINEA, width=3 * s)
    for (x, y) in ((x0 - 1, y0 - 1), (x1 + 1, y0 - 1), (x0 - 1, y1 + 1), (x1 + 1, y1 + 1)):
        remache(d, x * s, y * s, 2.6 * s)
    d.rounded_rectangle([x0 * s, y0 * s, x1 * s, y1 * s], radius=6 * s, fill=(6, 18, 24, 255))
    if not vacio:
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        resplandor(im, cx * s, cy * s, (40 + 14 * pulso) * s, color, 0.45 + 0.4 * pulso)
        d = ImageDraw.Draw(im)
        # cristal facetado
        h, w = 26 + 3 * pulso, 13
        pts = [(cx, cy - h), (cx + w, cy - h * 0.35), (cx + w * 0.8, cy + h * 0.7), (cx, cy + h), (cx - w * 0.8, cy + h * 0.7), (cx - w, cy - h * 0.35)]
        d.polygon([(px * s, py * s) for px, py in pts], fill=mix(color, (255, 255, 255, 255), 0.15 * pulso))
        d.polygon([(px * s, py * s) for px, py in (pts[0], pts[1], (cx, cy))], fill=mix(color, (255, 255, 255, 255), 0.6))
        d.polygon([(px * s, py * s) for px, py in (pts[0], (cx, cy), pts[5])], fill=mix(color, (255, 255, 255, 255), 0.35))
        d.line([(px * s, py * s) for px, py in pts + [pts[0]]], fill=mix(color, (0, 0, 0, 255), 0.4), width=2 * s)
        if grietas > 0:
            r = random.Random(3)
            for _ in range(int(2 + grietas * 6)):
                ax, ay = cx + r.uniform(-8, 8), cy + r.uniform(-14, 14)
                d.line([(ax * s, ay * s), ((ax + r.uniform(-12, 12)) * s, (ay + r.uniform(-12, 12)) * s)], fill=(240, 255, 255, 255), width=s)
    # reflejo del vidrio
    d.line([((x0 + 6) * s, (y0 + 8) * s), ((x0 + 16) * s, (y0 + 4) * s)], fill=(200, 240, 255, 120), width=2 * s)
    return im


def chispas(im, semilla, n, cx, cy, radio, color=(255, 220, 120, 255)):
    r = random.Random(semilla)
    d = ImageDraw.Draw(im)
    s = S
    for _ in range(n):
        a = r.uniform(0, 6.283); l = r.uniform(radio * 0.3, radio)
        x, y = cx + math.cos(a) * l, cy + math.sin(a) * l
        d.line([(x * s, y * s), ((x + math.cos(a) * 6) * s, (y + math.sin(a) * 6) * s)], fill=color, width=2 * s)


def humo(im, semilla, t, cx, cy):
    r = random.Random(semilla)
    capa_h = Image.new('RGBA', im.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(capa_h)
    s = S
    for i in range(6):
        sube = (t * 120 + i * 22) % 150
        x = cx + r.uniform(-14, 14) + math.sin(sube * 0.05 + i) * 8
        y = cy - sube
        rad = 8 + sube * 0.18
        a = int(140 * (1 - sube / 150))
        d.ellipse([(x - rad) * s, (y - rad) * s, (x + rad) * s, (y + rad) * s], fill=(60, 64, 72, a))
    im.alpha_composite(capa_h.filter(ImageFilter.GaussianBlur(4 * s)))


def final(im, dx=0, dy=0):
    im = contorno(im, 2 * S)
    out = im.resize((FW, FH), Image.LANCZOS)
    if dx or dy:
        o2 = Image.new('RGBA', out.size, (0, 0, 0, 0)); o2.paste(out, (dx, dy), out); out = o2
    return out


def hoja(nombre, cuadros):
    h = Image.new('RGBA', (FW * len(cuadros), FH), (0, 0, 0, 0))
    for i, c in enumerate(cuadros): h.paste(c, (i * FW, 0))
    h.save(os.path.join(OUT, nombre + '.png'))


activos = []
for k in range(8):
    im = capa()
    cables_arriba(im, k)
    rack(im, k)
    nucleo(im, 0.5 + 0.5 * math.sin(k / 8 * 6.283))
    activos.append(final(im))
hoja('Nodo_Activo', activos)

golpes = []
for k, (dx, fl) in enumerate(((5, 0.85), (-4, 0.55), (3, 0.3), (0, 0.1))):
    im = capa()
    cables_arriba(im, k)
    rack(im, k)
    nucleo(im, 1.0, color=mix(CIAN, ROJO, 0.6 if k < 2 else 0.2))
    blanco = Image.new('RGBA', im.size, (255, 255, 255, 0))
    blanco.putalpha(im.split()[3].point(lambda v: int(v * fl * 0.6)))
    im.alpha_composite(blanco)
    chispas(im, k + 10, 10 - k * 2, 128, 194, 60)
    golpes.append(final(im, dx=dx))
hoja('Nodo_Golpe', golpes)

rotos = []
for k in range(10):
    t = k / 9
    im = capa()
    cables_arriba(im, k, vivo=k < 2, cortados=0.0 if k < 3 else min(1.0, (k - 2) / 4))
    rack(im, k, brillo=max(0.0, 1 - t * 2), luces=k < 3)
    oscuro = Image.new('RGBA', im.size, (8, 10, 14, 0))
    oscuro.putalpha(im.split()[3].point(lambda v: int(v * min(0.55, t * 0.8))))
    im.alpha_composite(oscuro)
    if k < 3: nucleo(im, 1.0, grietas=k / 2)
    else: nucleo(im, 0.0, vacio=True)
    cx, cy = (NUC[0] + NUC[2]) / 2, (NUC[1] + NUC[3]) / 2
    if 2 <= k <= 6:
        # el cristal estalla: fragmentos cian que salen volando
        r = random.Random(77)
        d = ImageDraw.Draw(im)
        dist = (k - 2) * 28
        for i in range(12):
            a = r.uniform(0, 6.283); v = r.uniform(0.6, 1.2)
            x, y = cx + math.cos(a) * dist * v, cy + math.sin(a) * dist * v + (k - 2) ** 2 * 2
            sz = r.uniform(3, 6) * (1 - (k - 2) / 6)
            d.polygon([((x - sz) * S, y * S), (x * S, (y - sz * 1.6) * S), ((x + sz) * S, y * S), (x * S, (y + sz) * S)], fill=mix(CIAN, (255, 255, 255, 255), 0.4))
        if k <= 3: resplandor(im, cx * S, cy * S, 70 * S, CIAN, 0.8 - (k - 2) * 0.3)
    if 2 <= k <= 7: chispas(im, k * 5, 8, cx, cy, 50)
    if k >= 4: humo(im, 9, (k - 4) / 5, cx, cy - 10)
    rotos.append(final(im))
hoja('Nodo_Roto', rotos)
print('nodos ok')
