"""The wind-up of the Demolitionist's jab, made clear here: the kit cocks the bar past her ear, and from above it was hidden by the barrel on
her back and by her own head. Now the arm goes up and OUT to her right, the bar on past it, stands there from frame 4.6 to the strike (frame
8.4) and comes down over the same side into the kit's own hit. Only her right arm moves, and only before the hit: body, legs, hair and barrel
are the kit's, and so is every frame from the hit (14.4) on. The times are those of FeelLook.Clips; nothing about the game is decided here.
A way is (yaw, up) in degrees: yaw 0 straight ahead of her, -90 to her right, whatever her body does."""
import math
import numpy as np
from mathutils import Matrix, Quaternion, Vector
from healer_swing import eased, way

TAKEN = 14                                                                  # the last frame that is changed, and hardly
SHARE = {0: 0, 1.5: .30, 3.2: .84, 4.6: 1, 8.4: 1, 10: .90, 11.6: .60, 13: .16, 14: 0, 15: 0}      # how much of the new arm, over the kit's
ARM = {0: (-95, 10), 4.6: (-102, 28), 8.4: (-107, 33), 11: (-74, 34), 15: (-30, 0)}        # from the shoulder to the fist
BAR = {0: (-90, 40), 4.6: (-132, 34), 8.4: (-142, 36), 11: (-88, 44), 15: (-20, 0)}        # from the fist to the end of the bar
LONG, CLAVICLE = .95, 13.                                                   # the arm's length at the highest point, and how far the shoulder goes up with it

rot = lambda M: Matrix(M[:3, :3].tolist()).to_quaternion()

def polar(a, b, t):
    """From one way to the other round the outside, never through the body."""
    f = lambda v: (math.atan2(v.x, -v.y), math.asin(max(-1, min(1, v.normalized().z))))          # her right is the minus side; straight behind her may read as plus
    (ya, ua), (yb, ub) = f(a), f(b); ya, yb = [y - 2 * math.pi if y > math.radians(100) else y for y in (ya, yb)]
    y, u = ya + (yb - ya) * t, ua + (ub - ua) * t; return Vector((math.sin(y) * math.cos(u), -math.cos(y) * math.cos(u), math.sin(u)))

def clear(P, R, PAR, ORDER, tip):
    """Changes the clip P (armature-space poses by bone). tip: the far end of the bar at rest, in armature space."""
    n = len(P['hips']); col = lambda K: eased(sorted(K), [np.atleast_1d(K[f]) for f in sorted(K)], n); W, A, B = col(SHARE)[:, 0], col(ARM), col(BAR)
    under = [b for b in ORDER if b == 'Shoulder.R' or PAR[b] and (b.endswith('.r') or b.endswith('.R'))]; arm = set(); [arm.add(b) for b in ORDER if b == 'Shoulder.R' or PAR[b] in arm]
    if not arm: arm.update(b for b in under if b.startswith(('upperarm', 'ArmHalf')));  [arm.add(b) for b in ORDER if PAR[b] in arm]
    grip = np.linalg.inv(R['handslot.r']) @ np.r_[tip, 1]; most = 0
    for k in range(1, TAKEN + 1):
        w = float(W[k])
        if w < 1e-4: continue
        was = {b: P[b][k].copy() for b in ORDER}; at = lambda b, X: Vector(X[b][:3, 3].tolist()); now = {}
        s0 = at('upperarm.r', was); e0, h0 = at('lowerarm.r', was), at('hand.r', was); l1, l2 = (e0 - s0).length, (h0 - e0).length; bar0 = Vector((was['handslot.r'] @ grip)[:3].tolist()) - h0
        lift = Quaternion((0, 1, 0), math.radians(CLAVICLE * w))                                 # her right shoulder up: about the line ahead of her
        for b in ORDER:
            if b not in arm: continue
            p = PAR[b]; M = (now[p] if p in now else was[p]) @ np.linalg.inv(was[p]) @ was[b]; m = M.copy()
            def turned(q): m[:3, :3] = np.array((q @ rot(M)).to_matrix())
            if b == 'Shoulder.R': turned(lift)
            elif b in ('upperarm.r', 'ArmHalf.R'):
                s = Vector((now[p] @ np.linalg.inv(was[p]) @ was['upperarm.r'])[:3, 3].tolist()) if p in now else s0
                d = polar(h0 - s0, way(*A[k]), w); far = (h0 - s0).length * (1 - w) + LONG * (l1 + l2) * w; c = s + d * far
                x = (l1 * l1 - l2 * l2 + far * far) / (2 * far); pole = (e0 - s0) - (h0 - s0).normalized() * (e0 - s0).dot((h0 - s0).normalized()); pole = pole.normalized() * (1 - w) + Vector((-.25, .55, -.8)).normalized() * w
                pole = (pole - d * pole.dot(d)).normalized(); e = s + d * x + pole * math.sqrt(max(0, l1 * l1 - x * x)); q = (rot(M) @ rot(was['upperarm.r']).inverted() @ (e0 - s0)).rotation_difference(e - s) if b == 'upperarm.r' else None
                if b == 'upperarm.r': elbow, fist = e, c; turned(q)
                else: full = (e0 - s0).rotation_difference(e - s); turned(Quaternion().slerp(full, .5))
            elif b == 'lowerarm.r': v = Vector((M @ np.linalg.inv(was[b]) @ was['hand.r'])[:3, 3].tolist()) - Vector(M[:3, 3].tolist()); turned(v.rotation_difference(fist - Vector(M[:3, 3].tolist())))
            elif b == 'hand.r':
                v = Vector((M @ np.linalg.inv(was[b]) @ was['handslot.r'] @ grip)[:3].tolist()) - Vector(M[:3, 3].tolist()); want = polar(bar0, way(*B[k]), w); turned(v.rotation_difference(want))
                most = max(most, math.degrees(want.angle(Vector((fist - elbow).tolist() if hasattr(fist - elbow, 'tolist') else fist - elbow))))
            now[b] = m
        for b, m in now.items(): P[b][k] = m
    return dict(bones=sorted(arm), widest_wrist_deg=round(most, 1))
