#!/usr/bin/env python3
"""Cassol Dimensionamento — família de ícones v2 (estilo vetorial moderno).

Grande: desenhado em viewBox 64 (renderiza 32 e 64 px).
Pequeno: desenhado em viewBox 16 (renderiza 16 e 32 px), simplificado.
"""
import os, subprocess

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "out2")
os.makedirs(OUT, exist_ok=True)

INK = "#3A3F45"     # contorno grafite
INK2 = "#2B2F34"

DEFS = f"""<defs>
<linearGradient id="orF" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#F8C766"/><stop offset="1" stop-color="#EA9C1C"/></linearGradient>
<linearGradient id="orT" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#FCE2A8"/><stop offset="1" stop-color="#F8CB72"/></linearGradient>
<linearGradient id="orS" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#D88C12"/><stop offset="1" stop-color="#BC760B"/></linearGradient>
<linearGradient id="coF" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#F1F3F5"/><stop offset="1" stop-color="#CDD2D7"/></linearGradient>
<linearGradient id="coT" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#FFFFFF"/><stop offset="1" stop-color="#EEF0F2"/></linearGradient>
<linearGradient id="coS" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#B9BFC5"/><stop offset="1" stop-color="#A3AAB1"/></linearGradient>
<linearGradient id="hole" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#9AA1A8"/><stop offset="0.55" stop-color="#E4E7EA"/><stop offset="1" stop-color="#FFFFFF"/></linearGradient>
<radialGradient id="strand" cx="0.38" cy="0.35" r="0.7"><stop offset="0" stop-color="#8E959C"/><stop offset="1" stop-color="#2B2F34"/></radialGradient>
<linearGradient id="badge" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#F6B83F"/><stop offset="1" stop-color="#DA8A10"/></linearGradient>
<radialGradient id="glass" cx="0.35" cy="0.3" r="0.8"><stop offset="0" stop-color="#FFF3D6"/><stop offset="0.45" stop-color="#F8C766"/><stop offset="1" stop-color="#E4931A"/></radialGradient>
<linearGradient id="metal" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#7C838A"/><stop offset="1" stop-color="#2E3237"/></linearGradient>
<linearGradient id="handle" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#5D646B"/><stop offset="0.5" stop-color="#3A3F45"/><stop offset="1" stop-color="#23272B"/></linearGradient>
</defs>"""


def svg(size, body):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 {size} {size}">\n'
            f'{DEFS}\n{body}\n</svg>\n')


def P(pts):
    return " ".join(f"{x:g},{y:g}" for x, y in pts)


def face(pts, fill, sw=1.6):
    return (f'<polygon points="{P(pts)}" fill="{fill}" stroke="{INK}" stroke-width="{sw}" '
            f'stroke-linejoin="round"/>')


def strand(cx, cy, r):
    return (f'<circle cx="{cx:g}" cy="{cy:g}" r="{r:g}" fill="url(#strand)"/>'
            f'<circle cx="{cx - r*0.3:g}" cy="{cy - r*0.32:g}" r="{r*0.28:g}" fill="#FFFFFF" opacity="0.55"/>')


# ================= GRANDE (viewBox 64) =================
D = (6, -6)  # profundidade oblíqua


def beam64(mat="or", strands=4):
    F, T, S = f"url(#{mat}F)", f"url(#{mat}T)", f"url(#{mat}S)"
    dx, dy = D
    x0, y0, xw, yl, x1, y1 = 12, 15, 30, 41, 45, 57   # alma x0..xw, aba até x1; topo y0, aba em yl, base y1
    out = [
        face([(xw, y0), (xw + dx, y0 + dy), (xw + dx, yl + dy), (xw, yl)], S),          # lateral da alma
        face([(x1, yl), (x1 + dx, yl + dy), (x1 + dx, y1 + dy), (x1, y1)], S),          # lateral da aba
        face([(x0, y0), (xw, y0), (xw + dx, y0 + dy), (x0 + dx, y0 + dy)], T),          # topo da alma
        face([(xw, yl), (x1, yl), (x1 + dx, yl + dy), (xw + dx, yl + dy)], T),          # topo da aba
        face([(x0, y0), (xw, y0), (xw, yl), (x1, yl), (x1, y1), (x0, y1)], F),          # face frontal
        # brilho sutil na aresta superior da face frontal
        f'<line x1="{x0+1.6}" y1="{y0+1.6}" x2="{xw-1.6}" y2="{y0+1.6}" stroke="#FFFFFF" stroke-width="1.2" opacity="0.55" stroke-linecap="round"/>',
    ]
    n = strands
    for i in range(n):
        cx = x0 + 6.5 + i * ((x1 - x0 - 13) / (n - 1))
        out.append(strand(cx, y1 - 6, 2.9))
    return "\n".join(out)


def slab64(mat="or", x0=5, x1=51, y0=27, y1=47, nv=4, arrow=True):
    F, T, S = f"url(#{mat}F)", f"url(#{mat}T)", f"url(#{mat}S)"
    dx, dy = D
    out = [
        face([(x1, y0), (x1 + dx, y0 + dy), (x1 + dx, y1 + dy), (x1, y1)], S),
        face([(x0, y0), (x1, y0), (x1 + dx, y0 + dy), (x0 + dx, y0 + dy)], T),
        face([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], F),
        f'<line x1="{x0+1.6}" y1="{y0+1.6}" x2="{x1-1.6}" y2="{y0+1.6}" stroke="#FFFFFF" stroke-width="1.2" opacity="0.55" stroke-linecap="round"/>',
    ]
    w = (x1 - x0) / nv
    cy = y0 + (y1 - y0) * 0.43
    ry = (y1 - y0) * 0.27
    rx = w * 0.33
    cs = [x0 + w * (i + 0.5) for i in range(nv)]
    for cx in cs:
        out.append(f'<ellipse cx="{cx:g}" cy="{cy:g}" rx="{rx:g}" ry="{ry:g}" fill="url(#hole)" stroke="{INK}" stroke-width="1.4"/>')
    for a, b in zip(cs, cs[1:]):
        out.append(strand((a + b) / 2, y1 - 4.6, 2.3))
    if arrow:
        y = 11
        ax0, ax1 = x0 + 1, x1 + dx - 1
        out.append(f'<line x1="{ax0+3}" y1="{y}" x2="{ax1-3}" y2="{y}" stroke="#FFFFFF" stroke-width="5" opacity="0.45" stroke-linecap="round"/>')
        out.append(f'<line x1="{ax0+4}" y1="{y}" x2="{ax1-4}" y2="{y}" stroke="{INK}" stroke-width="2" stroke-linecap="round"/>')
        out.append(f'<polygon points="{P([(ax0, y), (ax0+7, y-4.2), (ax0+7, y+4.2)])}" fill="{INK}" stroke="{INK}" stroke-width="1" stroke-linejoin="round"/>')
        out.append(f'<polygon points="{P([(ax1, y), (ax1-7, y-4.2), (ax1-7, y+4.2)])}" fill="{INK}" stroke="{INK}" stroke-width="1" stroke-linejoin="round"/>')
        out.append(f'<line x1="{ax0}" y1="{y-6}" x2="{ax0}" y2="{y+6}" stroke="{INK}" stroke-width="1.6" stroke-linecap="round"/>')
        out.append(f'<line x1="{ax1}" y1="{y-6}" x2="{ax1}" y2="{y+6}" stroke="{INK}" stroke-width="1.6" stroke-linecap="round"/>')
    return "\n".join(out)


def check64(cx=45, cy=45, r=13.5):
    return "\n".join([
        f'<circle cx="{cx}" cy="{cy}" r="{r+2.2}" fill="#FFFFFF"/>',
        f'<circle cx="{cx}" cy="{cy}" r="{r}" fill="url(#badge)" stroke="{INK}" stroke-width="1.6"/>',
        f'<path d="M{cx-r+3.5} {cy-1} A{r-3} {r-3} 0 0 1 {cx+1} {cy-r+3.2}" fill="none" stroke="#FFFFFF" stroke-width="1.4" opacity="0.6" stroke-linecap="round"/>',
        f'<polyline points="{cx-6.2},{cy+0.4} {cx-1.6},{cy+5} {cx+6.6},{cy-4.6}" fill="none" stroke="{INK2}" stroke-width="3.6" stroke-linecap="round" stroke-linejoin="round"/>',
    ])


def lens64(cx=41, cy=41, r=12):
    import math
    a = math.radians(45)
    hx0, hy0 = cx + (r + 1.5) * math.cos(a), cy + (r + 1.5) * math.sin(a)
    return "\n".join([
        f'<circle cx="{cx}" cy="{cy}" r="{r+3}" fill="#FFFFFF" opacity="0.75"/>',
        f'<line x1="{hx0:.2f}" y1="{hy0:.2f}" x2="59" y2="59" stroke="#FFFFFF" stroke-width="9.5" stroke-linecap="round" opacity="0.75"/>',
        f'<line x1="{hx0:.2f}" y1="{hy0:.2f}" x2="59" y2="59" stroke="{INK2}" stroke-width="7" stroke-linecap="round"/>',
        f'<line x1="{hx0+1.5:.2f}" y1="{hy0+0.2:.2f}" x2="59.2" y2="57.6" stroke="#8A9198" stroke-width="1.4" stroke-linecap="round" opacity="0.8"/>',
        f'<circle cx="{cx}" cy="{cy}" r="{r}" fill="url(#glass)" stroke="url(#metal)" stroke-width="3.6"/>',
        f'<path d="M{cx-r+4} {cy-1.5} A{r-4} {r-4} 0 0 1 {cx-1.5} {cy-r+4}" fill="none" stroke="#FFFFFF" stroke-width="2" opacity="0.85" stroke-linecap="round"/>',
    ])


def tag64():
    def tag(ox, oy, fill, hole=True):
        pts = [(ox + 2, oy + 12), (ox + 13, oy + 1), (ox + 40, oy + 1), (ox + 40, oy + 23), (ox + 13, oy + 23)]
        d = (f"M{ox+13} {oy+1} H{ox+37} Q{ox+40} {oy+1} {ox+40} {oy+4} V{oy+20} Q{ox+40} {oy+23} {ox+37} {oy+23} "
             f"H{ox+13} L{ox+3} {oy+14} Q{ox+1.5} {oy+12} {ox+3} {oy+10} Z")
        out = [f'<path d="{d}" fill="{fill}" stroke="{INK}" stroke-width="1.6" stroke-linejoin="round"/>']
        if hole:
            out.append(f'<circle cx="{ox+11}" cy="{oy+12}" r="2.6" fill="#FFFFFF" stroke="{INK}" stroke-width="1.4"/>')
        return "\n".join(out)
    hx, hy = 32, 42
    sharp = "\n".join(
        f'<line x1="{a}" y1="{b}" x2="{c}" y2="{d}" stroke="{INK2}" stroke-width="2.8" stroke-linecap="round"/>'
        for a, b, c, d in [(hx-2.2, hy-7, hx-4.2, hy+7), (hx+4.2, hy-7, hx+2.2, hy+7),
                           (hx-7.5, hy-2.6, hx+7.5, hy-2.6), (hx-8.5, hy+2.8, hx+6.5, hy+2.8)])
    return "\n".join([
        tag(18, 8, "url(#coF)"),
        tag(10, 17, "url(#coF)"),
        tag(2, 28, "url(#orF)"),
        sharp.replace(f"{hx}", f"{hx}"),
    ]).replace("", "")


def tag64_fixed():
    # o "#" fica centrado na etiqueta da frente (x 2..42, y 29..51)
    body = tag64()
    return body


# ================= PEQUENO (viewBox 16) =================
def beam16(mat="or", ox=0, oy=0, s=1.0, strands=3):
    F = f"url(#{mat}F)"
    pts = [(2.5, 1.5), (8.5, 1.5), (8.5, 8.5), (13.5, 8.5), (13.5, 14.5), (2.5, 14.5)]
    pts = [(ox + x * s, oy + y * s) for x, y in pts]
    out = [f'<polygon points="{P(pts)}" fill="{F}" stroke="{INK}" stroke-width="1" stroke-linejoin="round"/>']
    xs = [5, 8, 11][:strands] if s == 1 else [ox + 5.2 * s, ox + 8.8 * s]
    for x in xs:
        out.append(f'<circle cx="{x:g}" cy="{oy + 12 * s:g}" r="{1.15 * s:g}" fill="{INK2}"/>')
    return "\n".join(out)


def slab16(mat="or", y0=4.5, x0=1.5, x1=14.5, h=7, strands=True):
    F = f"url(#{mat}F)"
    out = [f'<rect x="{x0}" y="{y0}" width="{x1-x0}" height="{h}" rx="0.8" fill="{F}" stroke="{INK}" stroke-width="1"/>']
    w = (x1 - x0) / 4
    for i in range(4):
        cx = x0 + w * (i + 0.5)
        out.append(f'<ellipse cx="{cx:g}" cy="{y0 + h*0.4:g}" rx="1.2" ry="1.7" fill="#FFFFFF" stroke="{INK}" stroke-width="0.8"/>')
    if strands:
        for i in range(3):
            cx = x0 + w * (i + 1)
            out.append(f'<circle cx="{cx:g}" cy="{y0 + h - 1.6:g}" r="0.85" fill="{INK2}"/>')
    return "\n".join(out)


def check16(cx=11.5, cy=11.5, r=4):
    return "\n".join([
        f'<circle cx="{cx}" cy="{cy}" r="{r+1}" fill="#FFFFFF"/>',
        f'<circle cx="{cx}" cy="{cy}" r="{r}" fill="url(#badge)" stroke="{INK}" stroke-width="0.9"/>',
        f'<polyline points="{cx-2},{cy+0.1} {cx-0.6},{cy+1.5} {cx+2.1},{cy-1.5}" fill="none" stroke="{INK2}" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round"/>',
    ])


def lens16(cx=10.3, cy=10.3, r=3.3):
    return "\n".join([
        f'<circle cx="{cx}" cy="{cy}" r="{r+1.2}" fill="#FFFFFF" opacity="0.9"/>',
        f'<line x1="{cx+2.6}" y1="{cy+2.6}" x2="14.6" y2="14.6" stroke="#FFFFFF" stroke-width="3.6" stroke-linecap="round" opacity="0.9"/>',
        f'<line x1="{cx+2.6}" y1="{cy+2.6}" x2="14.6" y2="14.6" stroke="{INK2}" stroke-width="2.2" stroke-linecap="round"/>',
        f'<circle cx="{cx}" cy="{cy}" r="{r}" fill="url(#glass)" stroke="{INK2}" stroke-width="1.1"/>',
    ])


def tag16():
    d = "M5 3.5 H13.5 Q14.5 3.5 14.5 4.5 V11.5 Q14.5 12.5 13.5 12.5 H5 L1.6 8.6 Q1.1 8 1.6 7.4 Z"
    sharp = "\n".join([
        f'<rect x="8" y="5" width="1" height="6" fill="{INK2}"/>',
        f'<rect x="11" y="5" width="1" height="6" fill="{INK2}"/>',
        f'<rect x="6" y="6" width="8" height="1" fill="{INK2}"/>',
        f'<rect x="6" y="9" width="8" height="1" fill="{INK2}"/>',
    ])
    return "\n".join([
        f'<path d="{d}" fill="url(#orF)" stroke="{INK}" stroke-width="1" stroke-linejoin="round"/>',
        f'<circle cx="4.4" cy="8" r="0.95" fill="#FFFFFF" stroke="{INK}" stroke-width="0.7"/>',
        sharp,
    ])


def small_beam64(mat="co"):
    return f'<g transform="translate(-4 -6) scale(0.78)">{beam64(mat, strands=3)}</g>'


ICONS = {
    "dimensionar-vigas": (
        f'<g transform="translate(1 0)">{beam64("or")}</g>',
        beam16("or"),
    ),
    "conferir-parametros": (
        small_beam64() + "\n" + check64(),
        beam16("co", ox=-2.2, oy=-1.6, s=0.8) + "\n" + check16(),
    ),
    "diagnostico-leitura": (
        small_beam64() + "\n" + lens64(),
        beam16("co", ox=-2.2, oy=-1.6, s=0.8) + "\n" + lens16(),
    ),
    "renumerar-elementos": (
        tag64(),
        tag16(),
    ),
    "dimensionar-lajes": (
        f'<g transform="translate(0 -2)">{slab64("or", arrow=False)}</g>',
        slab16("or"),
    ),
    "diagnostico-lajes": (
        f'<g transform="translate(-2 -12)">{slab64("co", arrow=False)}</g>' + "\n" + lens64(cx=42, cy=42),
        slab16("co", y0=1.5, x0=0.8, x1=13.2) + "\n" + lens16(),
    ),
}


def render(src, png, px):
    subprocess.run(["rsvg-convert", "-w", str(px), "-h", str(px), "-o", png, src], check=True)


for name, (big, small) in ICONS.items():
    sb, ss = os.path.join(OUT, f"{name}.svg"), os.path.join(OUT, f"{name}_16.svg")
    open(sb, "w").write(svg(64, big))
    open(ss, "w").write(svg(16, small))
    render(sb, os.path.join(OUT, f"{name}_32.png"), 32)
    render(sb, os.path.join(OUT, f"{name}_32@2x.png"), 64)
    render(sb, os.path.join(OUT, f"{name}_64.png"), 64)
    render(ss, os.path.join(OUT, f"{name}_16.png"), 16)
    render(ss, os.path.join(OUT, f"{name}_16@2x.png"), 32)
print("ok")
