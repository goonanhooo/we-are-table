# 동굴 시작 방: ① 오른쪽 벽에 쥐구멍(아치) 절개 ② 안쪽 굴 메시 ③ 천장 스폰 구멍 덮개 메시
# 실행: 프로젝트 폴더에서 python3 gen_cave_meshes.py  (원본 벽 메시는 git HEAD에서 읽는다 → 여러 번 돌려도 같은 결과)
import sys, math, random, subprocess, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from meshio import read_mesh, write_mesh

CAV = 'Assets/Guide/Cavern/'
rng = random.Random(20261126)

def sub(a, b): return (a[0]-b[0], a[1]-b[1], a[2]-b[2])
def add(a, b): return (a[0]+b[0], a[1]+b[1], a[2]+b[2])
def mul(a, k): return (a[0]*k, a[1]*k, a[2]*k)
def dot(a, b): return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]
def cross(a, b): return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])
def norm(a):
    l = math.sqrt(dot(a, a)); return (a[0]/l, a[1]/l, a[2]/l) if l > 1e-9 else (0, 0, 1)

def rock_color(shade=1.0, jitter=0.06):
    """방의 벽·천장과 같은 팔레트(갈색↔회갈색) + 면마다 조금 다른 밝기."""
    t = rng.random()
    brown, gray = (0.360, 0.285, 0.230), (0.430, 0.410, 0.390)
    k = shade * (1.0 + rng.uniform(-jitter, jitter))
    return tuple((brown[i] + (gray[i]-brown[i]) * t) * k for i in range(3)) + (1.0,)

class Builder:
    def __init__(self): self.V = []; self.idx = []
    def tri(self, a, b, c, color, toward=None, away=None):
        """면 하나(정점 분리·평면 음영). toward = 법선이 향해야 할 점 / away = 법선이 등져야 할 점."""
        n = norm(cross(sub(b, a), sub(c, a)))
        cen = mul(add(add(a, b), c), 1/3.0)
        flip = False
        if toward is not None and dot(n, sub(toward, cen)) < 0: flip = True
        if away is not None and dot(n, sub(away, cen)) > 0: flip = True
        if flip: b, c = c, b; n = (-n[0], -n[1], -n[2])
        base = len(self.V)
        for p in (a, b, c): self.V.append({'p': p, 'n': n, 'c': color})
        self.idx += [base, base+1, base+2]

# ───────────────────────── ① 벽 절개 ─────────────────────────
HOLE_X = -6.75          # 벽 메시 로컬 x(= 월드 z -394.5)
FLOOR_Y = -14.5         # 벽 메시 로컬 y(= 월드 y -140)
# 아치 윤곽(구멍 중심·바닥 기준, 왼쪽 바닥 → 꼭대기 → 오른쪽 바닥). 살짝 비뚤게 = 손으로 판 굴
ARCH = [(-0.75, 0.0), (-0.71, 0.32), (-0.47, 0.57), (-0.11, 0.71), (0.23, 0.70), (0.55, 0.54), (0.73, 0.28), (0.75, 0.0)]

def point_in_tri(p, a, b, c):
    def s(p1, p2, p3): return (p1[0]-p3[0])*(p2[1]-p3[1]) - (p2[0]-p3[0])*(p1[1]-p3[1])
    d1, d2, d3 = s(p, a, b), s(p, b, c), s(p, c, a)
    return not ((d1 < 0 or d2 < 0 or d3 < 0) and (d1 > 0 or d2 > 0 or d3 > 0))
def seg_cross(p1, p2, p3, p4):
    def o(a, b, c): return (b[0]-a[0])*(c[1]-a[1]) - (b[1]-a[1])*(c[0]-a[0])
    return o(p1, p2, p3)*o(p1, p2, p4) < 0 and o(p3, p4, p1)*o(p3, p4, p2) < 0
def area2(poly): return sum(poly[i][0]*poly[(i+1) % len(poly)][1] - poly[(i+1) % len(poly)][0]*poly[i][1] for i in range(len(poly)))

def ear_clip(pts):
    """단순 다각형(반시계) → 삼각형 인덱스 목록. 매번 가장 통통한(최소각이 큰) 귀를 고른다 = 가느다란 조각 방지."""
    def min_angle(a, b, c):
        def ang(p, q, r):
            v1 = (q[0]-p[0], q[1]-p[1]); v2 = (r[0]-p[0], r[1]-p[1])
            l = math.hypot(*v1) * math.hypot(*v2)
            return math.acos(max(-1.0, min(1.0, (v1[0]*v2[0] + v1[1]*v2[1]) / l))) if l > 1e-12 else 0.0
        return min(ang(a, b, c), ang(b, c, a), ang(c, a, b))
    idx = list(range(len(pts))); out = []
    while len(idx) > 3:
        best = None
        for k in range(len(idx)):
            i0, i1, i2 = idx[k-1], idx[k], idx[(k+1) % len(idx)]
            a, b, c = pts[i0], pts[i1], pts[i2]
            if (b[0]-a[0])*(c[1]-a[1]) - (b[1]-a[1])*(c[0]-a[0]) <= 1e-9: continue      # 오목/일직선
            if any(point_in_tri(pts[j], a, b, c) for j in idx if j not in (i0, i1, i2)): continue
            q = min_angle(a, b, c)
            if best is None or q > best[0]: best = (q, k, (i0, i1, i2))
        if best is None: raise RuntimeError('ear clipping failed')
        out.append(best[2]); idx.pop(best[1])
    out.append(tuple(idx)); return out

def cut_wall():
    # 원본은 항상 커밋된 메시에서(이미 뚫은 메시를 또 뚫지 않게)
    orig = subprocess.run(['git', 'show', 'HEAD:' + CAV + 'Room_WallR.asset'], capture_output=True, text=True, check=True).stdout
    tmp = '/tmp/_room_wallr_orig.asset'; open(tmp, 'w').write(orig)
    text, V, idx, stride = read_mesh(tmp); os.remove(tmp)
    arch2 = [(HOLE_X + x, FLOOR_Y + y) for x, y in ARCH]
    tris = [[V[idx[3*t+k]] for k in range(3)] for t in range(len(idx)//3)]
    def hits(tri):
        t2 = [(v['p'][0], v['p'][1]) for v in tri]
        if any(point_in_tri(p, *t2) for p in arch2): return True
        # 아치 안쪽 점 하나라도 삼각형 꼭짓점을 품는지 / 변이 엇갈리는지
        for i in range(len(arch2)-1):
            for j in range(3):
                if seg_cross(arch2[i], arch2[i+1], t2[j], t2[(j+1) % 3]): return True
        return False
    removed = [t for t in range(len(tris)) if hits(tris[t])]
    print('wall: removed triangles', removed)
    # 지운 영역의 바깥 테두리(한 번만 쓰인 변)를 이어 다각형으로
    key = lambda p: (round(p[0], 4), round(p[1], 4))
    pos3 = {}; edges = {}
    for t in removed:
        ps = [tris[t][k]['p'] for k in range(3)]
        for k in range(3):
            a, b = ps[k], ps[(k+1) % 3]; pos3[key(a)] = a
            e = (key(a), key(b))
            if (e[1], e[0]) in edges: del edges[(e[1], e[0])]
            else: edges[e] = True
    nxt = {a: b for a, b in edges}
    start = min(nxt, key=lambda k: (k[1], k[0]))          # 바닥 줄의 가장 왼쪽 점
    loop = [start]
    while nxt[loop[-1]] != start: loop.append(nxt[loop[-1]])
    assert len(loop) == len(nxt), 'removed region is not one simple loop'
    if area2(loop) < 0: loop.reverse(); loop = [loop[-1]] + loop[:-1]
    print('wall: outer loop', loop)
    # 바닥 변 위에서 아치 구간을 끼워 넣는다(아치 사이에 낀 바닥 점은 버림)
    left, right = arch2[0][0], arch2[-1][0]
    poly = []; inserted = False
    for p in loop:
        on_floor = abs(p[1] - FLOOR_Y) < 1e-4
        if on_floor and left - 1e-4 <= p[0] <= right + 1e-4: continue
        if on_floor and p[0] > right and not inserted:
            poly += [(a[0], a[1], 0.0) for a in arch2]; inserted = True
        poly.append(pos3[p])
    if not inserted: raise RuntimeError('arch not inserted')
    assert area2(poly) > 0
    cut = ear_clip(poly)
    print('wall: new triangles', len(cut))
    keep_cols = [tris[t][0]['c'] for t in removed]
    b = Builder()
    for t in range(len(tris)):
        if t in removed: continue
        base = len(b.V); b.V += tris[t]; b.idx += [base, base+1, base+2]
    room = (HOLE_X, FLOOR_Y + 1.0, 50.0)   # 방 안쪽(+z)
    for (i0, i1, i2) in cut:
        a, bb, c = poly[i0], poly[i1], poly[i2]
        near = any(abs(p[2]) < 1e-9 and (left - 1e-3 <= p[0] <= right + 1e-3) and p[1] <= FLOOR_Y + 0.75 for p in (a, bb, c))
        col = keep_cols[rng.randrange(len(keep_cols))]
        k = (0.86 if near else 1.0) * (1.0 + rng.uniform(-0.04, 0.04))     # 굴 둘레는 흙이 드러나 살짝 어둡게
        b.tri(a, bb, c, (col[0]*k, col[1]*k, col[2]*k, 1.0), toward=room)
    write_mesh(text, 'Room_WallR', b.V, b.idx, CAV + 'Room_WallR.asset')
    return text

# ───────────────────────── ② 안쪽 굴 ─────────────────────────
# 굴 로컬 좌표: 원점 = 구멍 바닥 가운데, x = 벽을 따라(월드 +z), y = 위, -z = 벽 속(월드 +x)
RIM = 2   # 앞의 두 줄은 입구 둘레의 흙 둔덕(벽 면 → 9cm 솟은 마루 → 구멍 가장자리)
RINGS = [  # 깊이(음수 = 방 쪽으로 튀어나옴), 가로 배율, 세로 배율, 옆으로 휨, 바닥 높이
    (0.02, 1.19, 1.17, 0.00, 0.000),
    (-0.09, 1.09, 1.09, 0.00, 0.000),
    (0.00, 1.00, 1.00, 0.00, 0.000),
    (0.45, 1.04, 1.05, 0.00, 0.025),
    (1.00, 0.99, 1.01, 0.02, 0.045),
    (1.70, 0.93, 0.96, 0.00, 0.055),
    (2.40, 0.87, 0.91, 0.05, 0.065),
    (3.00, 0.75, 0.81, 0.22, 0.075),
    (3.55, 0.56, 0.63, 0.55, 0.085),
]
SHADE = [(0.0, 0.95), (0.45, 0.86), (1.0, 0.72), (1.7, 0.55), (2.4, 0.38), (3.0, 0.23), (3.55, 0.12)]
def shade_at(d):
    for i in range(len(SHADE)-1):
        d0, s0 = SHADE[i]; d1, s1 = SHADE[i+1]
        if d <= d1: return s0 + (s1-s0) * max(0.0, min(1.0, (d-d0)/(d1-d0)))
    return SHADE[-1][1]

def build_burrow(template):
    rings = []; mids = []
    for k, (d, sx, sy, shift, fy) in enumerate(RINGS):
        ring = []
        for i, (x, y) in enumerate(ARCH):
            jx = jy = jd = 0.0
            if k > RIM:   # 둔덕과 벽 면의 아치는 벽 절개선과 정확히 맞춘다
                jx, jy, jd = rng.uniform(-0.05, 0.05), rng.uniform(-0.04, 0.05), rng.uniform(-0.07, 0.07)
            elif k < RIM and 0 < i < len(ARCH)-1:
                jx, jy = rng.uniform(-0.02, 0.02), rng.uniform(-0.02, 0.02)
            base = i in (0, len(ARCH)-1)
            py = fy if base else y*sy + jy + fy*0.5
            ring.append((shift + x*sx + jx, py, -(d + jd)))
        rings.append(ring)
        # 바닥 가운데 점은 줄마다 하나(앞뒤 조각이 같은 점을 써야 틈이 없다)
        mids.append(((ring[0][0]+ring[-1][0])*0.5 + (0.0 if k <= RIM else rng.uniform(-0.1, 0.1)), fy + (0.0 if k <= RIM else rng.uniform(0.0, 0.03)), (ring[0][2]+ring[-1][2])*0.5))
    b = Builder(); room = (0.0, 0.35, 50.0)
    for k in range(len(rings)-1):
        r0, r1 = rings[k], rings[k+1]
        axis = (RINGS[k][3]*0.5 + RINGS[k+1][3]*0.5, 0.32, -(RINGS[k][0] + RINGS[k+1][0]) * 0.5)   # 굴 가운데 축 위의 점
        dmid = max(0.0, (RINGS[k][0] + RINGS[k+1][0]) * 0.5)
        rim = k < RIM
        face = (lambda: rock_color(0.97 if k == 0 else 0.84)) if rim else (lambda: rock_color(shade_at(dmid)))
        aim = room if rim else axis
        for i in range(len(ARCH)-1):
            a, bb, c, d = r0[i], r0[i+1], r1[i+1], r1[i]
            if (i + k) % 2 == 0:
                b.tri(a, bb, c, face(), toward=aim); b.tri(a, c, d, face(), toward=aim)
            else:
                b.tri(a, bb, d, face(), toward=aim); b.tri(bb, c, d, face(), toward=aim)
        if rim: continue   # 둔덕 구간에는 바닥을 깔지 않는다(방 바닥과 겹침)
        # 바닥(흙) — 벽보다 조금 밝게
        L0, R0, L1, R1, M0, M1 = r0[0], r0[-1], r1[0], r1[-1], mids[k], mids[k+1]
        fl = lambda: rock_color(min(0.95, shade_at(dmid) * 1.18))
        b.tri(L0, M0, M1, fl(), toward=axis); b.tri(L0, M1, L1, fl(), toward=axis)
        b.tri(M0, R0, R1, fl(), toward=axis); b.tri(M0, R1, M1, fl(), toward=axis)
    # 입구 바닥 밑 받침(방 바닥보다 3cm 아래 — 이음매 틈으로 빈 곳이 비치지 않게)
    ap = [(-0.95, -0.03, 0.4), (0.95, -0.03, 0.4), (0.95, -0.03, -0.3), (-0.95, -0.03, -0.3)]
    b.tri(ap[0], ap[1], ap[2], rock_color(0.9), toward=(0, 5, 0)); b.tri(ap[0], ap[2], ap[3], rock_color(0.9), toward=(0, 5, 0))
    # 막다른 끝(어둠)
    last = rings[-1]; cen = (sum(p[0] for p in last)/len(last), sum(p[1] for p in last)/len(last), last[0][2] - 0.25)
    inside = (RINGS[-2][3], 0.3, -RINGS[-2][0])
    for i in range(len(last)-1): b.tri(last[i], last[i+1], cen, rock_color(0.08, 0.02), toward=inside)
    b.tri(last[-1], last[0], cen, rock_color(0.08, 0.02), toward=inside)
    guid = write_mesh(template, 'BurrowTunnel', b.V, b.idx, CAV + 'BurrowTunnel.asset')
    print('burrow: tris', len(b.idx)//3, 'guid', guid)
    return guid

# ───────────────────────── ③ 천장 스폰 구멍 덮개 ─────────────────────────
# 덮개 로컬: 원점 = 구멍 가운데·천장 면 높이, 아래(-y)를 보는 판 + 가장자리 둘레 턱. 아래에서만 보인다(한쪽 면 재질).
def build_cover(template):
    # 구멍(5.4m 네모, 모서리까지 3.82m)을 넉넉히 덮는 울퉁불퉁한 둥근 바위. 가운데가 살짝 아래로 불룩하다.
    SEG = 11
    def ring(radius, y, jr, jy):
        pts = []
        for i in range(SEG):
            ang = (i + rng.uniform(-0.22, 0.22)) * 2*math.pi / SEG
            r = radius * (1.0 + rng.uniform(-jr, jr))
            pts.append((math.cos(ang)*r, y + rng.uniform(-jy, jy), math.sin(ang)*r))
        return pts
    center = (rng.uniform(-0.3, 0.3), -0.34, rng.uniform(-0.3, 0.3))
    inner = ring(1.9, -0.26, 0.12, 0.05)
    mid = ring(3.3, -0.12, 0.08, 0.05)
    outer = ring(4.45, 0.0, 0.05, 0.0)
    top = [(p[0]*1.02, 1.0, p[2]*1.02) for p in outer]     # 둘레 턱: 이웃 천장 면 위(월드 -110.35)까지 올라가 틈을 막는다
    b = Builder(); below = (0.0, -60.0, 0.0)
    for i in range(SEG):
        j = (i+1) % SEG
        b.tri(center, inner[i], inner[j], rock_color(), toward=below)
        for r0, r1 in ((inner, mid), (mid, outer)):
            if i % 2 == 0:
                b.tri(r0[i], r1[i], r1[j], rock_color(), toward=below); b.tri(r0[i], r1[j], r0[j], rock_color(), toward=below)
            else:
                b.tri(r0[i], r1[i], r0[j], rock_color(), toward=below); b.tri(r1[i], r1[j], r0[j], rock_color(), toward=below)
        col = rock_color(0.88)
        b.tri(outer[i], top[i], top[j], col, away=(0.0, 0.3, 0.0)); b.tri(outer[i], top[j], outer[j], col, away=(0.0, 0.3, 0.0))
    guid = write_mesh(template, 'SpawnHoleCover', b.V, b.idx, CAV + 'SpawnHoleCover.asset')
    print('cover: tris', len(b.idx)//3, 'guid', guid)
    return guid

# ───────────────────────── ④ 통로 문턱 윗면(면 처리) ─────────────────────────
# 로컬: 원점 = 문턱 윗면 가운데(월드 0,-128,-376.9), 8m × 2.2m. 상자 문턱의 평평한 윗면을 정거장 바닥처럼 보이게 덮는다.
def build_sill(template):
    NX, NZ, HX, HZ = 6, 2, 4.0, 1.1
    grid = [[None]*(NX+1) for _ in range(NZ+1)]
    for iz in range(NZ+1):
        for ix in range(NX+1):
            jx = 0.0 if ix in (0, NX) else rng.uniform(-0.3, 0.3)
            jz = 0.0 if iz in (0, NZ) else rng.uniform(-0.25, 0.25)
            edge = ix in (0, NX) or iz in (0, NZ)
            grid[iz][ix] = (-HX + ix*2*HX/NX + jx, 0.012 + (0.0 if edge else rng.uniform(0.0, 0.03)), -HZ + iz*2*HZ/NZ + jz)
    b = Builder(); up = (0.0, 50.0, 0.0)
    for iz in range(NZ):
        for ix in range(NX):
            a, bb, c, d = grid[iz][ix], grid[iz][ix+1], grid[iz+1][ix+1], grid[iz+1][ix]
            if (ix + iz) % 2 == 0:
                b.tri(a, bb, c, rock_color(), toward=up); b.tri(a, c, d, rock_color(), toward=up)
            else:
                b.tri(a, bb, d, rock_color(), toward=up); b.tri(bb, c, d, rock_color(), toward=up)
    guid = write_mesh(template, 'DoorSillTop', b.V, b.idx, CAV + 'DoorSillTop.asset')
    print('sill: tris', len(b.idx)//3, 'guid', guid)
    return guid

if __name__ == '__main__':
    template = cut_wall()
    build_burrow(template)
    build_cover(template)
    build_sill(template)
