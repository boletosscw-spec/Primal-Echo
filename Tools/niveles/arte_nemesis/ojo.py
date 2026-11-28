# Ojo y marco de NÉMESIS (cuadros de 512x512, ojo centrado). Uso: python3 ojo.py carpeta_salida
# Nemesis_Marco (1) · Ojo_Cerrado (6) · Ojo_Abrir (6) · Ojo_Abierto (8) · Ojo_Dañado (4)
# Ojo_Cargar (8) · Ojo_Sobrecarga (8) · Ojo_Muerte (12)
import sys, os
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'helpers.py'), encoding='utf-8').read())

OUT = sys.argv[1]
F = 512
C = F * S / 2                    # centro (en px dibujados al doble)
AW, AH = 168 * S, 104 * S        # media anchura / media altura del hueco del ojo (almendra)
IR = 66 * S                      # radio del iris
ROJO_OSC = (70, 0, 6, 255)
ROJO_MED = (190, 18, 22, 255)
ROJO_VIVO = (255, 60, 40, 255)
NARANJA = (255, 150, 80, 255)
BLANCO = (255, 250, 235, 255)


def almendra(mask_size, aw, ah, dx=0, dy=0, expo=0.85):
    """Máscara en forma de almendra (ojo) centrada."""
    m = Image.new('L', mask_size, 0)
    if ah <= 0.5: return m
    d = ImageDraw.Draw(m)
    pts_arriba, pts_abajo = [], []
    n = 64
    for i in range(n + 1):
        x = -aw + 2 * aw * i / n
        y = ah * max(0.0, 1 - (abs(x) / aw) ** 2) ** expo
        pts_arriba.append((C + dx + x, C + dy - y))
        pts_abajo.append((C + dx + x, C + dy + y))
    d.polygon(pts_arriba + pts_abajo[::-1], fill=255)
    return m


def disco(im, cx, cy, r, color):
    ImageDraw.Draw(im).ellipse([cx - r, cy - r, cx + r, cy + r], fill=color)


def iris(im, ang, pupila, color_t=0.0, brillo=1.0, apagado=0.0, dx=0, dy=0):
    """Iris rojo con anillos que giran. color_t: 0 rojo -> 1 blanco (carga). apagado: 0 vivo -> 1 muerto."""
    cx, cy = C + dx, C + dy
    vivo = 1 - apagado
    def col(c):
        c = mix(c, BLANCO, color_t)
        return mix(c, (40, 30, 34, 255), apagado)
    resplandor(im, cx, cy, IR * (1.9 + 0.4 * color_t), col(ROJO_VIVO), (0.55 + 0.35 * color_t) * brillo * vivo)
    # anillos de color de afuera hacia adentro
    for r, c in ((1.0, ROJO_OSC), (0.92, ROJO_MED), (0.72, ROJO_VIVO), (0.5, NARANJA)):
        disco(im, cx, cy, IR * r, col(c))
    d = ImageDraw.Draw(im)
    # muescas que giran (anillo exterior)
    for i in range(24):
        a = math.radians(ang + i * 15)
        r0, r1 = IR * 0.78, IR * 0.95
        w = 3 * S if i % 3 else 5 * S
        d.line([(cx + math.cos(a) * r0, cy + math.sin(a) * r0), (cx + math.cos(a) * r1, cy + math.sin(a) * r1)], fill=col((60, 0, 4, 255)), width=w)
    # anillo interior partido que gira al revés
    for i in range(3):
        a0 = -ang * 1.6 + i * 120
        d.arc([cx - IR * 0.6, cy - IR * 0.6, cx + IR * 0.6, cy + IR * 0.6], a0, a0 + 80, fill=col((255, 210, 170, 255)), width=3 * S)
    # pupila: núcleo al rojo blanco
    pr = IR * pupila
    disco(im, cx, cy, pr * 1.35, col((120, 0, 8, 255)))
    disco(im, cx, cy, pr, col((255, 120, 90, 255)))
    disco(im, cx, cy, pr * 0.62, col(BLANCO) if apagado < 0.7 else (30, 24, 26, 255))
    if vivo > 0.2:
        resplandor(im, cx, cy, pr * 2.2, col(BLANCO), 0.5 * brillo * vivo)
        d = ImageDraw.Draw(im)
        d.ellipse([cx - IR * 0.52, cy - IR * 0.5, cx - IR * 0.3, cy - IR * 0.34], fill=(255, 255, 255, int(170 * vivo)))
    # línea de escaneo que baja
    yscan = cy - IR + ((ang * 2.2) % 360) / 360 * IR * 2
    d.line([(cx - IR, yscan), (cx + IR, yscan)], fill=(255, 200, 190, int(60 * vivo)), width=2 * S)


def parpados(base, apertura, dy_abajo=0.0, grietas=0.0, rot_abajo=0.0, oscuro=0.0, jitter=(0, 0)):
    """Párpados de placas de metal sobre la almendra. Devuelve la capa de párpados y la máscara del hueco."""
    socket = almendra(base.size, AW, AH)
    hueco = almendra(base.size, AW * 0.97, AH * 0.96 * apertura, jitter[0], jitter[1])
    lid_mask = ImageChops.subtract(socket, hueco)
    lid = Image.new('RGBA', base.size, (0, 0, 0, 0))
    # placas: degradado vertical (más claro hacia el borde del ojo)
    g_arr = Image.new('RGBA', base.size, (0, 0, 0, 0))
    top = grad(int(2 * AW), int(AH * 2), AC0, AC3, True)
    g_arr.paste(top, (int(C - AW), int(C - AH * 2 + AH * apertura * 0.2)))
    bot = grad(int(2 * AW), int(AH * 2), AC3, AC0, True)
    g_arr.paste(bot, (int(C - AW), int(C)))
    lid.paste(g_arr, (0, 0), lid_mask)
    d = ImageDraw.Draw(lid)
    # costuras de placas siguiendo la curva del borde
    for k, off in enumerate((0.35, 0.68)):
        for signo in (-1, 1):
            pts = []
            for i in range(41):
                x = -AW * 0.94 + 2 * AW * 0.94 * i / 40
                ya = AH * 0.96 * apertura * max(0.0, 1 - (abs(x) / (AW * 0.97)) ** 2) ** 0.85
                ys = AH * max(0.0, 1 - (abs(x) / AW) ** 2) ** 0.85
                y = ya + (ys - ya) * off
                pts.append((C + x, C + signo * y))
            d.line(pts, fill=AC0, width=3 * S)
            for i in range(4, 40, 9):
                remache(d, pts[i][0], pts[i][1] - signo * 7 * S, 2.6 * S, base=AC2)
    # borde iluminado del párpado (el que toca el ojo)
    for signo in (-1, 1):
        pts = []
        for i in range(61):
            x = -AW * 0.97 + 2 * AW * 0.97 * i / 60
            y = AH * 0.96 * apertura * max(0.0, 1 - (abs(x) / (AW * 0.97)) ** 2) ** 0.85
            pts.append((C + x + jitter[0], C + signo * y + jitter[1]))
        d.line(pts, fill=BRI if signo < 0 else AC4, width=3 * S)
        d.line([(p[0], p[1] - signo * 4 * S) for p in pts], fill=AC0, width=2 * S)
    if grietas > 0:
        r = random.Random(11)
        for _ in range(int(grietas * 10)):
            x = C + r.uniform(-AW * 0.8, AW * 0.8)
            y = C + r.choice((-1, 1)) * r.uniform(AH * 0.5, AH * 0.9)
            pts = [(x, y)]
            for _ in range(4):
                x += r.uniform(-14, 14) * S; y += r.uniform(-10, 10) * S
                pts.append((x, y))
            d.line(pts, fill=(12, 12, 16, 255), width=2 * S)
    lid.putalpha(ImageChops.multiply(lid.split()[3], lid_mask))
    if oscuro > 0:
        sombra = Image.new('RGBA', base.size, (6, 8, 12, 0))
        sombra.putalpha(lid.split()[3].point(lambda v: int(v * oscuro)))
        lid.alpha_composite(sombra)
    if dy_abajo or rot_abajo:
        # el párpado de abajo se cae (muerte)
        m_abajo = Image.new('L', base.size, 0); ImageDraw.Draw(m_abajo).rectangle([0, C, base.size[0], base.size[1]], fill=255)
        abajo = Image.new('RGBA', base.size, (0, 0, 0, 0)); abajo.paste(lid, (0, 0), m_abajo)
        arriba = Image.new('RGBA', base.size, (0, 0, 0, 0)); m_arr = ImageChops.invert(m_abajo); arriba.paste(lid, (0, 0), m_arr)
        abajo = abajo.rotate(rot_abajo, center=(C + AW * 0.6, C), resample=Image.BICUBIC, translate=(0, dy_abajo))
        lid = arriba; lid.alpha_composite(abajo)
    return lid, hueco, socket


def cuadro(apertura=1.0, ang=0.0, pupila=0.3, color_t=0.0, brillo=1.0, apagado=0.0, linea=0.0, flash=0.0,
           jitter=(0, 0), chispas_n=0, semilla=0, rayos=0.0, humo_t=-1.0, grietas=0.0, dy_abajo=0.0, rot_abajo=0.0, oscuro=0.0):
    im = Image.new('RGBA', (F * S, F * S), (0, 0, 0, 0))
    lid, hueco, socket = parpados(im, apertura, dy_abajo, grietas, rot_abajo, min(0.85, 0.32 + oscuro), jitter)
    # placa de máquina oscura que llena el hueco hexagonal del marco
    Ri, Hi = 200 * S, 144 * S
    hexi = [(C - Ri, C), (C - Ri / 2, C - Hi), (C + Ri / 2, C - Hi), (C + Ri, C), (C + Ri / 2, C + Hi), (C - Ri / 2, C + Hi)]
    m_hex = Image.new('L', im.size, 0); ImageDraw.Draw(m_hex).polygon(hexi, fill=255)
    placa = grad(F * S, F * S, (22, 24, 30, 255), (10, 11, 15, 255), True).convert('RGBA')
    dp = ImageDraw.Draw(placa)
    for yy in range(int(C - Hi), int(C + Hi), 18 * S):
        dp.line([(C - Ri, yy), (C + Ri, yy)], fill=(30, 33, 40, 255), width=S)
    im.paste(placa, (0, 0), m_hex)
    ring = almendra(im.size, AW + 12 * S, AH + 12 * S)
    im.paste(Image.new('RGBA', im.size, (40, 10, 12, 255)), (0, 0), ring)
    im.paste(Image.new('RGBA', im.size, (14, 15, 19, 255)), (0, 0), almendra(im.size, AW + 5 * S, AH + 5 * S))
    # cuenca oscura detrás del ojo
    fondo = Image.new('RGBA', im.size, (8, 4, 6, 255))
    im.paste(fondo, (0, 0), socket)
    # rayos de energía que entran al ojo (carga del apagón)
    if rayos > 0:
        d = ImageDraw.Draw(im)
        r = random.Random(semilla + 5)
        for i in range(14):
            a = math.radians(i * 360 / 14 + r.uniform(-8, 8))
            r0 = IR * (3.6 - 2.3 * rayos); r1 = IR * (3.6 - 2.3 * rayos + 0.8)
            col = mix(ROJO_VIVO, BLANCO, rayos)
            d.line([(C + math.cos(a) * r0, C + math.sin(a) * r0 * 0.75), (C + math.cos(a) * r1, C + math.sin(a) * r1 * 0.75)], fill=col, width=3 * S)
    # iris dentro del hueco
    capa_iris = Image.new('RGBA', im.size, (0, 0, 0, 0))
    iris(capa_iris, ang, pupila, color_t, brillo, apagado, jitter[0], jitter[1])
    capa_iris.putalpha(ImageChops.multiply(capa_iris.split()[3], hueco))
    im.alpha_composite(capa_iris)
    # resplandor que se escapa por la rendija (ojo cerrado)
    if linea > 0:
        m = almendra(im.size, AW * 0.9, 5 * S)
        g = Image.new('RGBA', im.size, ROJO_VIVO[:3] + (0,))
        g.putalpha(m.point(lambda v: int(v * linea)))
        im.alpha_composite(g.filter(ImageFilter.GaussianBlur(3 * S)))
        im.alpha_composite(g)
    im.alpha_composite(lid)
    # brillo rojo alrededor de todo cuando está vivo
    if flash > 0:
        b = Image.new('RGBA', im.size, (255, 255, 255, 0))
        b.putalpha(socket.point(lambda v: int(v * flash)))
        im.alpha_composite(b)
    d = ImageDraw.Draw(im)
    if chispas_n:
        r = random.Random(semilla)
        for _ in range(chispas_n):
            a = r.uniform(0, 6.283); l = r.uniform(AW * 0.5, AW * 1.15)
            x, y = C + math.cos(a) * l, C + math.sin(a) * l * 0.62
            d.line([(x, y), (x + math.cos(a) * 9 * S, y + math.sin(a) * 9 * S)], fill=(255, 230, 140, 255), width=2 * S)
    if humo_t >= 0:
        capa_h = Image.new('RGBA', im.size, (0, 0, 0, 0))
        dh = ImageDraw.Draw(capa_h)
        r = random.Random(semilla + 31)
        for i in range(7):
            sube = (humo_t * 160 + i * 26) % 180
            x = C + r.uniform(-AW * 0.7, AW * 0.7)
            y = C - AH * 0.4 - sube * S
            rad = (10 + sube * 0.2) * S
            dh.ellipse([x - rad, y - rad, x + rad, y + rad], fill=(54, 58, 66, int(150 * (1 - sube / 180))))
        im.alpha_composite(capa_h.filter(ImageFilter.GaussianBlur(5 * S)))
    im = contorno(im, 2 * S)
    return im.resize((F, F), Image.LANCZOS)


def marco():
    """Marco hexagonal de acero (hueco transparente para el ojo), cables, luces rojas y musgo."""
    im = Image.new('RGBA', (F * S, F * S), (0, 0, 0, 0))
    def hexagono(R, Hh):
        return [(C - R, C), (C - R / 2, C - Hh), (C + R / 2, C - Hh), (C + R, C), (C + R / 2, C + Hh), (C - R / 2, C + Hh)]
    R, Hh = 236 * S, 190 * S
    Ri, Hi = 192 * S, 136 * S
    d = ImageDraw.Draw(im)
    # cables que salen del marco hacia la sala
    for (x0, y0, x1, y1, c) in ((C - 110 * S, C - Hh + 10 * S, C - 190 * S, 0, (34, 36, 44, 255)),
                                (C + 90 * S, C - Hh + 10 * S, C + 160 * S, 0, (70, 24, 24, 255)),
                                (C - R + 20 * S, C + 20 * S, 0, C + 120 * S, (28, 44, 64, 255)),
                                (C + R - 20 * S, C - 10 * S, F * S, C - 90 * S, (34, 36, 44, 255)),
                                (C + 60 * S, C + Hh - 10 * S, C + 120 * S, F * S, (34, 36, 44, 255))):
        d.line([(x0, y0), ((x0 + x1) / 2, (y0 + y1) / 2 + 20 * S), (x1, y1)], fill=c, width=12 * S, joint='curve')
        d.line([(x0 - 3 * S, y0), ((x0 + x1) / 2 - 3 * S, (y0 + y1) / 2 + 20 * S), (x1 - 3 * S, y1)], fill=tuple(min(255, v + 45) for v in c[:3]) + (255,), width=2 * S)
    m_ext = Image.new('L', im.size, 0); ImageDraw.Draw(m_ext).polygon(hexagono(R, Hh), fill=255)
    m_int = Image.new('L', im.size, 0); ImageDraw.Draw(m_int).polygon(hexagono(Ri, Hi), fill=255)
    anillo = ImageChops.subtract(m_ext, m_int)
    g = grad(F * S, F * S, AC4, AC1, True)
    im.paste(g, (0, 0), anillo)
    d = ImageDraw.Draw(im)
    # bisel: borde exterior claro, interior oscuro
    d.line(hexagono(R, Hh) + [hexagono(R, Hh)[0]], fill=LINEA, width=5 * S)
    d.line(hexagono(R - 7 * S, Hh - 6 * S) + [hexagono(R - 7 * S, Hh - 6 * S)[0]], fill=BRI, width=2 * S)
    d.line(hexagono(Ri, Hi) + [hexagono(Ri, Hi)[0]], fill=LINEA, width=6 * S)
    d.line(hexagono(Ri + 8 * S, Hi + 7 * S) + [hexagono(Ri + 8 * S, Hi + 7 * S)[0]], fill=AC1, width=4 * S)
    # placas: juntas radiales en cada vértice y a mitad de lado
    ext, inn = hexagono(R, Hh), hexagono(Ri, Hi)
    for i in range(6):
        d.line([ext[i], inn[i]], fill=AC0, width=4 * S)
        mx, my = (ext[i][0] + ext[(i + 1) % 6][0]) / 2, (ext[i][1] + ext[(i + 1) % 6][1]) / 2
        ix, iy = (inn[i][0] + inn[(i + 1) % 6][0]) / 2, (inn[i][1] + inn[(i + 1) % 6][1]) / 2
        d.line([(mx, my), (ix, iy)], fill=AC0, width=3 * S)
        for t in (0.25, 0.75):
            ax = ext[i][0] + (ext[(i + 1) % 6][0] - ext[i][0]) * t
            ay = ext[i][1] + (ext[(i + 1) % 6][1] - ext[i][1]) * t
            bx = inn[i][0] + (inn[(i + 1) % 6][0] - inn[i][0]) * t
            by = inn[i][1] + (inn[(i + 1) % 6][1] - inn[i][1]) * t
            remache(d, ax + (bx - ax) * 0.5, ay + (by - ay) * 0.5, 4 * S)
    # luces rojas en los vértices
    for i in range(6):
        x = (ext[i][0] + inn[i][0]) / 2; y = (ext[i][1] + inn[i][1]) / 2
        resplandor(im, x, y, 26 * S, ROJO_VIVO, 0.6)
        d = ImageDraw.Draw(im)
        d.ellipse([x - 8 * S, y - 8 * S, x + 8 * S, y + 8 * S], fill=LINEA)
        d.ellipse([x - 6 * S, y - 6 * S, x + 6 * S, y + 6 * S], fill=ROJO_VIVO)
        d.ellipse([x - 3 * S, y - 4 * S, x, y - 1 * S], fill=(255, 210, 200, 255))
    # óxido y musgo en la parte de abajo
    r = random.Random(5)
    d = ImageDraw.Draw(im)
    for _ in range(14):
        x = C + r.uniform(-R * 0.55, R * 0.4); y = C + Hh - r.uniform(2, 14) * S
        rr = r.uniform(6, 12) * S
        d.ellipse([x - rr, y - rr, x + rr, y + rr], fill=VERDE1)
        d.ellipse([x - rr * 0.6, y - rr, x + rr * 0.2, y - rr * 0.3], fill=VERDE2)
    im = textura(im, 6, 21)
    im = contorno(im, 2 * S)
    return im.resize((F, F), Image.LANCZOS)


def hoja(nombre, cuadros):
    h = Image.new('RGBA', (F * len(cuadros), F), (0, 0, 0, 0))
    for i, c in enumerate(cuadros): h.paste(c, (i * F, 0))
    h.save(os.path.join(OUT, nombre + '.png'))
    print('ok', nombre, len(cuadros))


def suave(t): return t * t * (3 - 2 * t)


marco().save(os.path.join(OUT, 'Nemesis_Marco.png')); print('ok marco')
hoja('Ojo_Cerrado', [cuadro(apertura=0.035, linea=0.45 + 0.4 * math.sin(k / 6 * 6.283) ** 2, brillo=0.3) for k in range(6)])
hoja('Ojo_Abrir', [cuadro(apertura=max(0.035, suave(k / 5)), ang=k * 6, pupila=0.22 + 0.06 * k / 5, brillo=0.4 + 0.6 * k / 5) for k in range(6)])
hoja('Ojo_Abierto', [cuadro(apertura=1.0, ang=k * 7.5, pupila=0.27 + 0.04 * math.sin(k / 8 * 6.283)) for k in range(8)])
hoja('Ojo_Dañado', [cuadro(apertura=a, ang=k * 4, pupila=p, flash=f, jitter=j, chispas_n=8 - k * 2, semilla=k)
                    for k, (a, p, f, j) in enumerate(((0.8, 0.14, 0.75, (8, -5)), (0.9, 0.16, 0.45, (-7, 4)), (1.0, 0.2, 0.2, (4, 0)), (1.0, 0.24, 0.0, (0, 0))))])
hoja('Ojo_Cargar', [cuadro(apertura=1.0, ang=k * 15, pupila=0.3 + 0.08 * k / 7, color_t=k / 7 * 0.9, brillo=1 + 0.6 * k / 7, rayos=k / 7, semilla=k) for k in range(8)])
hoja('Ojo_Sobrecarga', [cuadro(apertura=0.92 + 0.08 * (k % 2), ang=k * 23, pupila=0.34 if k % 2 else 0.24,
                               color_t=0.85 if k % 2 else 0.55, brillo=1.4, chispas_n=10, semilla=k + 40,
                               jitter=((k % 3 - 1) * 4, (k % 2) * 3), humo_t=k / 8) for k in range(8)])
muerte = []
for k in range(12):
    t = k / 11
    muerte.append(cuadro(apertura=1.0 - 0.45 * suave(min(1, t * 1.4)), ang=k * 10 * (1 - t), pupila=max(0.02, 0.28 * (1 - t)),
                         apagado=suave(t), brillo=1 - t, chispas_n=int(10 * (1 - t)) if t < 0.7 else 0, semilla=k + 70,
                         grietas=max(0.0, (t - 0.25) / 0.75), dy_abajo=max(0.0, (t - 0.6) / 0.4) * 34 * S,
                         rot_abajo=max(0.0, (t - 0.6) / 0.4) * -9, oscuro=0.55 * t, humo_t=t if t > 0.3 else -1,
                         flash=0.5 if k == 0 else 0.0))
hoja('Ojo_Muerte', muerte)
