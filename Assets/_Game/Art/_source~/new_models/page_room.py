"""Where a fighter stands on the results page so that he and all he swings or throws stay on it and off its boxes, in every frame of the
four clips and all the way round. Page pixels on 1920 x 1080. ResultStage.cs moves his finished picture by the same rules (Stand, At).
  metre: his size. axis: where the middle of his turn is. aside, away: how far he stands from that middle, in metres, to the page's right and
  into it, while he faces us. The entrance starts at the size `small` with his own axis at `start`, holds until `hold` seconds and has
  moved in by `until`; seldom needed for a whole swing, always for its widest frames."""
import math, numpy as np
GROUND, ROWS, BASE = 1012, 400, .2                                          # a row is a centimetre up, from 20 cm under the ground
LEFT, TOP, OFF = 8, 8, 10                                                   # clear of the page's edge, and of the boxes
def boxes(y):                                                               # the left edge of the boxes: title, three panels, Play again
    return np.select([y <= 16, y <= 186, y <= 196, y <= 862, y <= 880, y <= 1046], [1920, 648 - .133 * (y - 22), 627, 762 - .137 * (y - 200), 672, 655 - .15 * (y - 882)], 1920)
def turn(s):                                                                # ResultStage.TurnAt, toward his own left: that is minus in Unity and plus here
    s = s % 9.6 - .6; T, R = 8.2, 1.3; top = 360 / (T - R)
    if s <= 0 or s >= T: return 0.
    l = T - s
    return (top * s * s / (2 * R) if s < R else 360 - top * l * l / (2 * R) if l < R else top * (s - R * .5))
def rows(points):                                                           # [(side, up)] for a metre of 1, a frame each: least and most side in every row
    lo = np.full((len(points), ROWS), 9.); hi = -lo
    for j, (a, b) in enumerate(points):
        i = np.clip(((b + BASE) * 100).astype(int), 0, ROWS - 1); np.minimum.at(lo[j], i, a); np.maximum.at(hi[j], i, a)
    return lo, hi
UP = np.arange(ROWS) / 100 - BASE
def between(lo, hi, metre):                                                 # frame by frame: his axis must stand between these
    metre = np.broadcast_to(np.asarray(metre, float), (len(lo),))[:, None]; y = GROUND - metre * UP; ok = lo < 9; e = np.minimum(boxes(y), boxes(y - metre * .01))
    a, b = np.where(ok, LEFT - metre * lo, -1e9).max(1), np.where(ok, e - OFF - metre * hi, 1e9).min(1)
    return np.where((np.where(ok, y - metre * .01, 1e9).min(1) < TOP), 1e9, a), b
def aside_at(ox, oy, yaw):                                                  # what the turn adds to his axis, for a metre of 1
    y = np.radians(yaw); return ox * np.cos(y) - oy * np.sin(y)
def standing(lo, hi, yaw, most, want):
    for metre in range(most, 199, -4):
        a, b = between(lo, hi, metre); best = None
        for ox in np.arange(-.4, .41, .05) if np.ptp(yaw) else [0.]:
            for oy in np.arange(-.4, .41, .05) if np.ptp(yaw) else [0.]:
                s = metre * aside_at(ox, oy, yaw); l, h = (a - s).max(), (b - s).min()
                if l > h: continue
                axis = float(np.clip(want - s[0], l, h)); d = abs(axis + s[0] - want) + 20 * math.hypot(ox, oy)
                if best is None or d < best[0]: best = (d, dict(metre=metre, axis=round(axis), aside=round(float(ox), 2), away=round(float(oy), 2)))
        if best: return best[1]
def ease(t, hold, until): x = np.clip((t - hold) / (until - hold), 0, 1); return x * x * (3 - 2 * x)
def entrance(lo, hi, s):
    t = np.arange(len(lo)) / 60; rest = s['axis'] + s['metre'] * s['aside']; best = None
    a, b = between(lo, hi, s['metre'])
    if (a <= rest).all() and (b >= rest).all(): return dict(small=1., start=round(rest), hold=0., until=.1)
    for small in np.arange(1., .49, -.02):
        for hold in np.arange(0, t[-1] - .3, .1):
            for until in np.arange(hold + .4, t[-1] + .01, .1):
                e = ease(t, hold, until); a, b = between(lo, hi, s['metre'] * (small + (1 - small) * e)); left = 1 - e; k = left > 1e-6
                if (a[~k] > rest).any() or (b[~k] < rest).any(): continue
                l, h = (rest + (a[k] - rest) / left[k]).max(), (rest + (b[k] - rest) / left[k]).min()
                if l > h: continue
                start = float(np.clip(rest, l, h)); d = until - hold < .6, abs(start - rest) + 60 * until
                if best is None or d < best[0]: best = (d, dict(small=round(float(small), 2), start=round(start), hold=round(float(hold), 1), until=round(float(until), 1)))
        if best: return best[1]
def stand(seen, want, most):
    """seen: clip -> frames of (side, up) for a metre of 1 (VictoryLoop: through a whole turn, and `yaw` for each). -> the numbers for ResultStage"""
    R = {c: rows(p) for c, p in seen.items() if c != 'yaw'}; out = {}
    for name, first, loop, m, yaw in (('win', 'Victory', 'VictoryLoop', most, np.array(seen['yaw'])), ('loss', 'Defeat', 'DefeatLoop', min(most, 350), np.zeros(len(R['DefeatLoop'][0])))):
        s = standing(*R[loop], yaw, m, want if name == 'win' else max(want, 375)); s.update(entrance(*R[first], s)); out[name] = s
    return out
