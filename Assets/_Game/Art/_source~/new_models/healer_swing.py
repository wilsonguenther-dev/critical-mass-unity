"""The Healer's lantern swing, made here in place of the kit's flick: there the lantern hardly moved between the held wind-up and the hit.
She swings the lantern up over her head, where the camera above sees it from every side (there at frame 4.6, held to 7.4), and whips it over and
down in front of her (the hit, frame 11.4: turned the other way, arm and lantern straight out), it carries on past her right side, and she floats back on guard. The frames of the wind-up, the
hit and the end are those of FeelLook.Clips (0.11, 0.19 and 0.345 s); nothing about the game's timing is decided here.
Everything is a turn or a place against her stance, the first frame of her idle, in metres and degrees: x her left, -y ahead, z up."""
import math
import numpy as np
from mathutils import Matrix, Quaternion, Vector
import wings

LENGTH, HIT = 49, 11                                                        # frames; from this one on the swing is what it was
KEYS = {   # frame: hips (yaw, ahead, down; before the hit OLDER's are used), then spine and chest together (yaw, lean ahead, tilt to her left), then the lantern arm from the shoulder
           # (yaw, up, how far of its full length), the lantern's own way from the fist (yaw, up), the other hand against the turned body (left, ahead, up)
    0:    ((0, 0, 0), (0, 0, 0), None, None, (0, 0, 0)),
    2.3:  ((7, -.02, .03), (13, -1, 0), (76, 12, .92), (84, -14), (.04, .06, .02)),
    4.6:  ((15, -.05, .02), (25, -6, -3), (95, 43, .97), (122, 58), (.10, .16, .06)),
    7.4:  ((17, -.06, .01), (28, -8, -4), (98, 46, .99), (128, 64), (.12, .20, .08)),
    9.4:  ((2, .03, .04), (4, 4, -2), (50, 40, .98), (72, 34), (.02, .06, .02)),
    11.4: ((-16, .11, .05), (-32, 12, -4), (-8, -8, .99), (-10, -13), (-.12, -.16, -.02)),
    14.2: ((-20, .11, .045), (-42, 8, -7), (-46, -4, .86), (-66, -8), (-.14, -.18, 0)),
    17:   ((-12, .07, .03), (-24, 4, -4), (-20, -18, .80), (-40, -36), (-.08, -.10, 0)),
    20.7: ((-3, .02, .01), (-5, 1, -1), (28, -36, .84), (18, -74), (-.02, -.03, 0)),
    27:   ((2, 0, 0), (4, 0, 1), (44, -36, .86), (64, -78), (.01, .01, 0)),
    36:   ((0, 0, 0), (-1, 0, 0), None, (20, -86), (0, 0, 0)),
    48:   ((0, 0, 0), (0, 0, 0), None, None, (0, 0, 0))}
# The older, flat wind-up. Her hips, and so her legs and feet, still move as they did in it, and from the hit on the swing is its: that was judged good.
OLDER = {3: ((9, -.02, .02), (20, 0, 4), (76, -30, .90), (70, -46), (.04, .08, .03)), 6.6: ((20, -.05, .05), (40, 4, 9), (124, -10, .97), (146, -12), (.12, .22, .10)),
         7.4: ((20, -.05, .055), (40, 5, 9), (122, -10, .98), (148, -10), (.12, .22, .10)), 9.4: ((2, .05, .05), (4, 9, 3), (58, -12, .98), (86, -14), (.02, .06, .02))}
# sw, ra, to, lo (wings.py), left and right: the left one is raised and swept back out of the arm's way, both trail the turn
WINGS = {0: (wings.REST, wings.REST), 6.6: ((22, -12, 0, -20), (-9, 7, 5, 2)), 11.4: ((16, -8, -4, -14), (10, 0, -4, -4)), 14.2: ((-4, 6, 4, 4), (24, -9, -9, -9)),
         20.7: ((10, -5, -5, -4), (2, 2, 0, 0)), 30: ((-3, 3, 2, 2), (-3, 3, 2, 2)), 48: (wings.REST, wings.REST)}

def eased(frames, values, n):
    """Through every key without running past one (a monotone cubic, one column at a time)."""
    x, Y = np.array(frames, float), np.array(values, float); h = np.diff(x); d = np.diff(Y, axis=0) / h[:, None]; m = np.zeros_like(Y)
    for i in range(1, len(x) - 1):
        a, b = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]; same = d[i - 1] * d[i] > 0
        with np.errstate(divide='ignore', invalid='ignore'): m[i] = np.where(same, (a + b) / (a / d[i - 1] + b / d[i]), 0)
    t = np.arange(n, dtype=float); k = np.clip(np.searchsorted(x, t, 'right') - 1, 0, len(h) - 1); s = ((t - x[k]) / h[k])[:, None]; H = h[k][:, None]
    return (1 + 2 * s) * (1 - s) ** 2 * Y[k] + s * (1 - s) ** 2 * H * m[k] + s * s * (3 - 2 * s) * Y[k + 1] + s * s * (s - 1) * H * m[k + 1]

def way(yaw, up): y, u = math.radians(yaw), math.radians(up); return Vector((math.sin(y) * math.cos(u), -math.cos(y) * math.cos(u), math.sin(u)))
def angles(v): v = Vector(v).normalized(); return math.degrees(math.atan2(v.x, -v.y)), math.degrees(math.asin(max(-1, min(1, v.z))))
Z = Vector((0, 0, 1)); about = lambda axis, deg: Quaternion(axis, math.radians(deg))

def make(idle, R, PAR, ORDER):
    """The poses of the whole swing. Cloth, hair and bags are left on their parents: the springs of faces.swing move them afterwards."""
    I = {b: idle[b][0] for b in ORDER}; at = lambda b: Vector(I[b][:3, 3].tolist()); rot = {b: Matrix(I[b][:3, :3].tolist()).to_quaternion() for b in ORDER}
    n = LENGTH; P = {b: np.zeros((n, 4, 4)) for b in ORDER}; dist = lambda a, b: (at(b) - at(a)).length
    arm, fore = dist('upperarm.l', 'lowerarm.l'), dist('lowerarm.l', 'hand.l'); full = arm + fore; d0 = at('hand.l') - at('upperarm.l')
    guard = (*angles(d0), d0.length / full); hang = (guard[0], -89.)
    table = lambda K: eased(sorted(K), [np.r_[K[f][0], K[f][1], K[f][2] or guard, K[f][3] or hang, K[f][4]] for f in sorted(K)], n)
    C, older = table(KEYS), table({**{f: k for f, k in KEYS.items() if f == 0 or f > HIT}, **OLDER}); C[:, :3] = older[:, :3]; C[HIT:] = older[HIT:]
    def bend(a, c, l1, l2, pole):
        """Where the elbow or knee is, for a limb from a to c."""
        v = c - a; d = min(v.length, (l1 + l2) * .999); u = v.normalized(); x = (l1 * l1 - l2 * l2 + d * d) / (2 * d); p = (pole - u * pole.dot(u)).normalized()
        return a + u * x + p * math.sqrt(max(0, l1 * l1 - x * x)), a + u * d
    for k in range(n):
        hy, ahead, down, ty, lean, tilt, ay, au, ar, ly, lu, ox, oy, oz = C[k]; D = {}
        side = about(Z, hy + ty) @ Vector((1, 0, 0)); front = about(Z, hy + ty) @ Vector((0, -1, 0))
        full_ = about(front, tilt) @ about(side, lean) @ about(Z, hy + ty); hip = about(Z, hy)
        D['root'] = Quaternion(); D['hips'] = hip; D['spine'] = hip.slerp(full_, .45); D['chest'] = full_
        D['head'] = about(Z, (hy + ty) * .22) @ about(side, lean * .3); D['neck'] = D['chest'].slerp(D['head'], .5)
        where = {}
        def place(b):
            p = PAR[b]; q = D.setdefault(b, D[p] if p else Quaternion()); M = np.eye(4); M[:3, :3] = np.array((q @ rot[b]).to_matrix())
            if b == 'hips': v = at(b) + Vector((0, -ahead, -down))
            else: v = where[p] + D[p] @ (at(b) - at(p)) if p else at(b)
            where[b] = v; M[:3, 3] = v; P[b][k] = M
        def spot(b): p = PAR[b]; return where[p] + D[p] @ (at(b) - at(p))
        def limb(up, low, end, target, pole):
            """Turns of a two-bone limb whose end is to be at `target`."""
            a = spot(up); e, c = bend(a, target, dist(up, low), dist(low, end), pole); base = D[PAR[up]]
            v = base @ (at(low) - at(up)); D[up] = v.rotation_difference(e - a) @ base; v = D[up] @ (at(end) - at(low)); D[low] = v.rotation_difference(c - e) @ D[up]
        for b in ORDER:
            s = b[-2:].lower()
            if b.startswith('upperleg') and b not in D:
                hipw = spot(b); knee = at('lowerleg' + s) - (at(b) + at('foot' + s)) / 2; limb(b, 'lowerleg' + s, 'foot' + s, at('foot' + s), about(Z, hy * .5) @ knee)
                D['foot' + s] = D['toes' + s] = Quaternion()
            if (b.startswith(('upperarm', 'ArmHalf'))) and 'upperarm' + s not in D:
                a = spot('upperarm' + s)
                if s == '.l': limb('upperarm.l', 'lowerarm.l', 'hand.l', a + way(ay, au) * (ar * full), about(Z, hy + ty) @ Vector((.55, .35, -.75)))
                else:
                    u = 'upperarm.r'; t = a + D['chest'] @ (at('hand.r') - at(u)) + about(Z, hy + ty) @ Vector((ox, -oy, oz)); limb(u, 'lowerarm.r', 'hand.r', t, D['chest'] @ (at('lowerarm.r') - (at(u) + at('hand.r')) / 2))
            if b.startswith('ArmHalf'): D[b] = D['chest'].slerp(D['upperarm' + s], .5)
            if b.startswith('LegHalf'):
                D[b] = D['hips'].slerp(D['upperleg' + s], .5) if 'upperleg' + s in D else D['hips']
            place(b)
    P['_lantern'] = C[:, 9:11]; P['_late'] = np.array([(older if k >= HIT else C)[max(0, k - 1), 9:11] for k in range(n)]); P['_turn'] = C[:, 0] + C[:, 3]; return P

def finish(P, I, R, PAR):
    """After the springs: the lantern where the keys want it (a loose one would arrive late), and the wings."""
    L, late, turned = P.pop('_lantern'), P.pop('_late'), P.pop('_turn'); n = len(L); down = Vector((0, 0, -1))
    for b, W in (('ToolRing', L), ('ToolLantern', .5 * L + .5 * late)):
        r = Matrix(I[b][:3, :3].tolist()).to_quaternion()
        for k in range(n):
            w = min(1, k / 3, (n - 1 - k) / 6); q = down.rotation_difference(way(*W[k])) @ about(Z, turned[k] * .6); q = Quaternion().slerp(q, max(0, w)); p = PAR[b]
            M = np.eye(4); M[:3, :3] = np.array((q @ r).to_matrix()); M[:3, 3] = (P[p][k] @ np.linalg.inv(I[p]) @ I[b])[:3, 3]; P[b][k] = M
    f = sorted(WINGS); wings.pose(P, R, PAR, None, [eased(f, [WINGS[x][i] for x in f], n) for i in (0, 1)])
    return P
