import sys, re, xml.etree.ElementTree as ET
from collections import Counter
root = ET.parse(sys.argv[1]).getroot()
nom = {p.get('code'): (float(p.get('l')), float(p.get('w')), p.get('sq')) for p in root.find('parts')}
stat = Counter(); qatorlar = []
for panel in root:
    if not panel.tag.startswith('panel'): continue
    PL, PW = float(panel.get('l')), float(panel.get('w'))
    for n in panel:
        if not n.tag.startswith('no.'): continue
        layer = int(n.get('layer')); nw = float(n.get('w'))
        for p in n.findall('part'):
            if p.get('type') != '1': continue
            cut = float(p.get('cut'))
            # 1-qavat o'qi = panel l; qavatlar navbatlashadi
            along_l = (cut, nw) if layer % 2 == 1 else (nw, cut)   # (panel l o'qi bo'yicha, panel w o'qi bo'yicha)
            L, W, sq = nom.get(p.get('code'), (None, None, None))
            grain_axis_l = PL >= PW          # list teksturasi uzun tomoni bo'ylab
            if L is None: yon = '?'
            elif abs(L - W) < 0.01: yon = 'kvadrat'
            else:
                boy_along_l = abs(along_l[0] - L) + abs(along_l[1] - W) < abs(along_l[0] - W) + abs(along_l[1] - L)
                yon = "bo'yi list teksturasi BO'YLAB" if boy_along_l == grain_axis_l else "bo'yi list teksturasiga KO'NDALANG"
            tx = p.get('texture') == '1'
            stat[(tx, yon)] += 1
            qatorlar.append((panel.tag, p.get('id'), p.get('code'), p.get('print_code'), L, W, along_l, tx, yon, PL, PW))
print('panellar:', [(pn.tag, pn.get('l'), pn.get('w')) for pn in root if pn.tag.startswith('panel')])
for k, v in sorted(stat.items(), key=str): print(('TEKSTURA ' if k[0] else 'teksturasiz ') + k[1] + ':', v)
print('--- teksturali, lekin ko\'ndalang yoki kvadrat:')
for q in qatorlar:
    if q[7] and q[8] != "bo'yi list teksturasi BO'YLAB": print(q)
print('--- teksturasiz detallar (namuna):')
for q in [q for q in qatorlar if not q[7]][:30]: print(q[0], 'id', q[1], 'code', q[2], 'nominal', q[4], 'x', q[5], 'joy(l,w)', q[6], q[8])
