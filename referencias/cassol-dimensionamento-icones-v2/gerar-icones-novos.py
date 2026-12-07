#!/usr/bin/env python3
"""Dois ícones novos da família v2: compatibilizar-assento e gerar-memoriais.
Reaproveita as definições (gradientes, faces, cabos, selo) de gen2.py."""
import os
import gen2 as F
from gen2 import INK, INK2, face, strand, svg, render, P, D

OUT = F.OUT


# ---------------- Compatibilizar assento ----------------
def compat64():
    dx, dy = D
    # laje alveolar laranja apoiada no dente da L (topo do dente da viga em y=41)
    sx0, sx1, sy0, sy1 = 31, 52, 31, 41
    slab = [
        face([(sx1, sy0), (sx1 + dx, sy0 + dy), (sx1 + dx, sy1 + dy), (sx1, sy1)], "url(#orS)"),
        face([(sx0, sy0), (sx1, sy0), (sx1 + dx, sy0 + dy), (sx0 + dx, sy0 + dy)], "url(#orT)"),
        face([(sx0, sy0), (sx1, sy0), (sx1, sy1), (sx0, sy1)], "url(#orF)"),
        f'<line x1="{sx0+1.6}" y1="{sy0+1.6}" x2="{sx1-1.6}" y2="{sy0+1.6}" stroke="#FFFFFF" stroke-width="1.2" opacity="0.55" stroke-linecap="round"/>',
    ]
    w = (sx1 - sx0) / 3
    for i in range(3):
        cx = sx0 + w * (i + 0.5)
        slab.append(f'<ellipse cx="{cx:g}" cy="{sy0+4.3:g}" rx="2.5" ry="2.5" fill="url(#hole)" stroke="{INK}" stroke-width="1.2"/>')
    # cota vertical ↕ (altura do assento = espessura da laje)
    ax = 64.5
    d = (f"M{ax} {sy0+0.8} V{sy1-0.8} "
         f"M{ax-3.4} {sy0+4.6} L{ax} {sy0+0.8} L{ax+3.4} {sy0+4.6} "
         f"M{ax-3.4} {sy1-4.6} L{ax} {sy1-0.8} L{ax+3.4} {sy1-4.6}")
    ticks = f"M{ax-4.5} {sy0} H{ax+4.5} M{ax-4.5} {sy1} H{ax+4.5}"
    dim = [
        f'<path d="{d} {ticks}" fill="none" stroke="#FFFFFF" stroke-width="5" opacity="0.6" stroke-linecap="round" stroke-linejoin="round"/>',
        f'<path d="{ticks}" fill="none" stroke="{INK}" stroke-width="1.6" stroke-linecap="round"/>',
        f'<path d="{d}" fill="none" stroke="{INK}" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/>',
    ]
    return (f'<g transform="translate(-7.6 1.6) scale(0.95)">{F.beam64("co", strands=4)}\n' + "\n".join(slab) + "\n" + "\n".join(dim) + "</g>")


def compat16():
    # L cinza (web x 1..5, dente até x 9, topo do dente y 9), bloco laranja no dente, seta ↕ à direita
    pts = [(1.5, 1.5), (5.5, 1.5), (5.5, 9.5), (9.5, 9.5), (9.5, 14.5), (1.5, 14.5)]
    out = [
        f'<polygon points="{P(pts)}" fill="url(#coF)" stroke="{INK}" stroke-width="1" stroke-linejoin="round"/>',
        f'<rect x="5.5" y="4.5" width="5" height="5" fill="url(#orF)" stroke="{INK}" stroke-width="1" stroke-linejoin="round"/>',
    ]
    px = [(13, y) for y in range(4, 10)] + [(12, 5), (14, 5), (12, 8), (14, 8)]
    halo = {(x + dx, y + dy) for x, y in px for dx in (-1, 0, 1) for dy in (-1, 0, 1)} - set(px)
    out += [f'<rect x="{x}" y="{y}" width="1" height="1" fill="#FFFFFF" opacity="0.45"/>' for x, y in sorted(halo) if 0 <= x < 16]
    out += [f'<rect x="{x}" y="{y}" width="1" height="1" fill="{INK}"/>' for x, y in px]
    return "\n".join(out)


# ---------------- Gerar memoriais ----------------
DEFS_EXTRA = """<linearGradient id="paper" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#FFFFFF"/><stop offset="1" stop-color="#EEF0F2"/></linearGradient>"""


def sheet_path(x0, y0, x1, y1, fold, r=2.2):
    return (f"M{x0+r} {y0} H{x1-fold} L{x1} {y0+fold} V{y1-r} Q{x1} {y1} {x1-r} {y1} "
            f"H{x0+r} Q{x0} {y1} {x0} {y1-r} V{y0+r} Q{x0} {y0} {x0+r} {y0} Z")


def badge_down64(cx=46, cy=46, r=13.5):
    return "\n".join([
        f'<circle cx="{cx}" cy="{cy}" r="{r+2.2}" fill="#FFFFFF"/>',
        f'<circle cx="{cx}" cy="{cy}" r="{r}" fill="url(#badge)" stroke="{INK}" stroke-width="1.6"/>',
        f'<path d="M{cx-r+3.5} {cy-1} A{r-3} {r-3} 0 0 1 {cx+1} {cy-r+3.2}" fill="none" stroke="#FFFFFF" stroke-width="1.4" opacity="0.6" stroke-linecap="round"/>',
        f'<path d="M{cx} {cy-6.5} V{cy+4.5} M{cx-5} {cy-0.2} L{cx} {cy+4.8} L{cx+5} {cy-0.2} M{cx-6} {cy+7.6} H{cx+6}" '
        f'fill="none" stroke="{INK2}" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/>',
    ])


def memo64():
    out = []
    # folhas de trás (cinza claro), deslocadas para cima/direita
    for ox, oy in [(12, -10), (6, -5)]:
        out.append(f'<path d="{sheet_path(4+ox, 16+oy, 38+ox, 58+oy, 0)}" fill="url(#coF)" stroke="{INK}" stroke-width="1.6" stroke-linejoin="round"/>')
    # folha da frente com canto dobrado
    x0, y0, x1, y1, fd = 4, 16, 38, 58, 9
    out.append(f'<path d="{sheet_path(x0, y0, x1, y1, fd)}" fill="url(#paper)" stroke="{INK}" stroke-width="1.6" stroke-linejoin="round"/>')
    out.append(f'<path d="M{x1-fd} {y0} V{y0+fd-2} Q{x1-fd} {y0+fd} {x1-fd+2} {y0+fd} H{x1} Z" fill="url(#coS)" stroke="{INK}" stroke-width="1.6" stroke-linejoin="round"/>')
    # pequena seção de viga L laranja no topo
    L = [(9, 21), (14, 21), (14, 27), (19, 27), (19, 31), (9, 31)]
    out.append(f'<polygon points="{P(L)}" fill="url(#orF)" stroke="{INK}" stroke-width="1.4" stroke-linejoin="round"/>')
    out.append(f'<line x1="22" y1="24" x2="28" y2="24" stroke="#9AA1A8" stroke-width="1.6" stroke-linecap="round"/>')
    out.append(f'<line x1="22" y1="28.5" x2="26" y2="28.5" stroke="#9AA1A8" stroke-width="1.6" stroke-linecap="round"/>')
    # tabela de planilha: 4 linhas x 2 colunas
    tx0, tx1, ty0, ty1 = 9, 33, 35, 54
    rows = [ty0 + i * (ty1 - ty0) / 4 for i in range(5)]
    g = "#9AA1A8"
    out.append(f'<rect x="{tx0}" y="{ty0}" width="{tx1-tx0}" height="{(ty1-ty0)/4:g}" fill="#E3E6E9"/>')
    for y in rows:
        out.append(f'<line x1="{tx0}" y1="{y:g}" x2="{tx1}" y2="{y:g}" stroke="{g}" stroke-width="1.2"/>')
    for x in (tx0, 19, tx1):
        out.append(f'<line x1="{x}" y1="{ty0}" x2="{x}" y2="{ty1}" stroke="{g}" stroke-width="1.2"/>')
    out.append(badge_down64())
    return "\n".join(out)


def memo16():
    out = [
        f'<path d="M3 1.5 H8.5 L11.5 4.5 V13 Q11.5 13.5 11 13.5 H3 Q2.5 13.5 2.5 13 V2 Q2.5 1.5 3 1.5 Z" fill="url(#paper)" stroke="{INK}" stroke-width="1" stroke-linejoin="round"/>',
        f'<path d="M8.5 1.5 V4.5 H11.5 Z" fill="url(#coS)" stroke="{INK}" stroke-width="1" stroke-linejoin="round"/>',
    ]
    for y in (6, 8, 10):
        out.append(f'<rect x="4" y="{y}" width="5" height="1" fill="#9AA1A8"/>')
    cx, cy, r = 11.5, 11.5, 4
    out += [
        f'<circle cx="{cx}" cy="{cy}" r="{r+1}" fill="#FFFFFF"/>',
        f'<circle cx="{cx}" cy="{cy}" r="{r}" fill="url(#badge)" stroke="{INK}" stroke-width="0.9"/>',
    ]
    out += [f'<rect x="{x}" y="{y}" width="1" height="1" fill="{INK2}"/>'
            for x, y in [(11, 9), (11, 10), (11, 11), (11, 12), (11, 13), (10, 12), (12, 12), (9, 11), (13, 11)]]
    return "\n".join(out)


def svg2(size, body):
    s = svg(size, body)
    return s.replace("</defs>", DEFS_EXTRA + "\n</defs>", 1)


NEW = {
    "compatibilizar-assento": (compat64(), compat16()),
    "gerar-memoriais": (memo64(), memo16()),
}
for name, (big, small) in NEW.items():
    sb, ss = os.path.join(OUT, f"{name}.svg"), os.path.join(OUT, f"{name}_16.svg")
    open(sb, "w").write(svg2(64, big))
    open(ss, "w").write(svg2(16, small))
    render(sb, os.path.join(OUT, f"{name}_32.png"), 32)
    render(sb, os.path.join(OUT, f"{name}_32@2x.png"), 64)
    render(sb, os.path.join(OUT, f"{name}_64.png"), 64)
    render(ss, os.path.join(OUT, f"{name}_16.png"), 16)
    render(ss, os.path.join(OUT, f"{name}_16@2x.png"), 32)
print("ok novos")
