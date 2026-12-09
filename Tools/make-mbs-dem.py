# 마리나베이샌즈 현장 지형 만들기 (2026-12-09)
# 입력: Data/source/mbs/ssangyong_marina_bay_sands_raw.asc (Copernicus GLO-30 → EPSG:3414 SVY21, 30 m, gdal_translate로 만든 것)
# 출력: Data/sites/ssangyong_marina_bay_sands.asc
#
# 하는 일: 호텔 3개 동과 아트리움 바닥 윤곽(OpenStreetMap, Data/source/osm/mbs.json → gdaltransform EPSG:4326 → 3414)에서
# 20 m 안에 중심이 있는 칸을 지반고 4.0 m로 평평하게 한다 ("공사 전 매립지").
#   - 위성 지형(DSM)에는 호텔 동이 거의 안 잡히고(8 ~ 14 m) 저층부·나무 높이가 섞여 있다. 3D 호텔 모형을 그 위에 세우려고 평평하게 한다.
#   - 4.0 m의 근거: Arup Journal 2012-1 "public observation deck at RL 295, 191m above ground level" → 지반 RL 104.
#     싱가포르 RL은 SHD(싱가포르 높이 기준) + 100 m로 쓰는 관례로 보고 4 m로 둔다 (관례 적용은 가정, 검증되지 않음).
# 실행: python -I Tools/make-mbs-dem.py

import math, os, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, 'Data', 'source', 'mbs', 'ssangyong_marina_bay_sands_raw.asc')
DST = os.path.join(ROOT, 'Data', 'sites', 'ssangyong_marina_bay_sands.asc')
GROUND = 4.0
BUFFER = 20.0

# OSM 윤곽 (EPSG:3414, m): way 116801004 Tower 1, 172307472 Tower 2, 172307471 Tower 3, 827847308·827847309 아트리움 바닥
POLYGONS = [
    [(31027.996, 29465.945), (30985.159, 29495.501), (30951.717, 29447.688), (30994.553, 29418.132)],
    [(31036.397, 29596.257), (31010.489, 29541.445), (31056.397, 29520.315), (31082.305, 29575.138)],
    [(31100.211, 29680.107), (31084.519, 29684.519), (31082.237, 29676.502), (31068.003, 29680.494), (31055.349, 29636.065), (31085.265, 29627.650)],
    [(31010.489, 29541.445), (31000.584, 29516.223), (30985.159, 29495.501), (31022.865, 29469.483), (31056.397, 29520.315)],
    [(31055.349, 29636.065), (31036.397, 29596.257), (31068.694, 29581.485), (31085.265, 29627.650)],
]


def inside(px, py, poly):
    c = False
    n = len(poly)
    for i in range(n):
        x1, y1 = poly[i]; x2, y2 = poly[(i + 1) % n]
        if (y1 > py) != (y2 > py) and px < x1 + (py - y1) * (x2 - x1) / (y2 - y1):
            c = not c
    return c


def seg_dist(px, py, a, b):
    ax, ay = a; bx, by = b
    dx, dy = bx - ax, by - ay
    t = max(0.0, min(1.0, ((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy)))
    return math.hypot(px - ax - t * dx, py - ay - t * dy)


def near(px, py):
    for poly in POLYGONS:
        if inside(px, py, poly): return True
        for i in range(len(poly)):
            if seg_dist(px, py, poly[i], poly[(i + 1) % len(poly)]) <= BUFFER: return True
    return False


with open(SRC, encoding='ascii') as f:
    lines = f.read().split('\n')
head = {}
k = 0
while lines[k].split()[0].lower() in ('ncols', 'nrows', 'xllcorner', 'yllcorner', 'cellsize', 'nodata_value', 'dx', 'dy'):
    key, val = lines[k].split()[:2]; head[key.lower()] = val; k += 1
ncols, nrows = int(head['ncols']), int(head['nrows'])
xll, yll, cs = float(head['xllcorner']), float(head['yllcorner']), float(head['cellsize'])
rows = [l.split() for l in lines[k:k + nrows]]
changed = 0
for r in range(nrows):
    cy = yll + (nrows - r - 0.5) * cs
    for c in range(ncols):
        cx = xll + (c + 0.5) * cs
        if near(cx, cy):
            rows[r][c] = '%.2f' % GROUND
            changed += 1
with open(DST, 'w', encoding='ascii', newline='\n') as f:
    for line in lines[:k]: f.write(line.rstrip() + '\n')
    for r in rows: f.write(' '.join(r) + '\n')
print('changed cells:', changed)
