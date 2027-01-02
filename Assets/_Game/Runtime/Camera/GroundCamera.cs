using System;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Runtime.Camera
{
    /// <summary>
    /// Ground view (feat/ground-camera, 2026-11-13, owner: "I want the camera to be able to look, characters to be able to
    /// play from this point of view"): the numbers and the pure maths of the low third-person camera. View only: nothing
    /// here reaches the sim. Unity yaw convention throughout (degrees, Quaternion.Euler(0, yaw, 0)); sim space is SimSpace's
    /// (sim z = -Unity z), so a Unity yaw psi looks along sim (sin psi, -cos psi) and its screen right is sim (cos psi, sin psi).
    /// At psi = 315 that is exactly HumanInputState's fixed 45-degree basis (GroundCameraTests pins it).
    /// </summary>
    public static class GroundCamera
    {
        /// <summary>Distance from the pivot to the camera along the view ray (u): about 3 m behind.</summary>
        /// <summary>fix/px-rough-spots item 5: the watch / knock-out camera (the play views have their own rigs): 4.4 u and 12
        /// degrees down (was 3.0 u and 7: pressed against the followed fighter, mostly sky at an island edge).</summary>
        public const double Distance = 4.4;
        /// <summary>Pivot height above the followed fighter's ground (u): his upper chest (CharacterHeight is 2.0).</summary>
        public const double PivotHeight = 1.3;
        /// <summary>Over-the-shoulder offset to the camera's right (u), so the fighter does not cover the reticle.</summary>
        public const double Shoulder = 0.45;
        /// <summary>Default pitch (degrees down): camera 1.3 + 3 x sin 7 = about 1.65 u up, horizon on screen.</summary>
        public const double PitchDeg = 12;
        public const double MinPitchDeg = -8, MaxPitchDeg = 38;
        /// <summary>Lens: wider than the high view's 35 (a 35-degree lens at 3 m is a telephoto close-up).</summary>
        public const float FovDeg = 55f;
        public const float NearClip = 0.1f;
        /// <summary>Far clip: the backdrop dome (GroundBackdrop.DomeRadius 420) fits inside it; the arena is 112 x 72.</summary>
        public const float FarClip = 600f;
        /// <summary>Auto yaw easing (s): the camera swings behind the fighter's facing (or toward the hill).</summary>
        public const double YawTau = 0.55;
        /// <summary>Seconds after the last manual orbit before auto yaw takes the camera back (watching only).</summary>
        public const double OrbitHoldSeconds = 2.5;
        /// <summary>Pivot spring stiffness (CameraSpring's critically damped spring; snaps on a cut).</summary>
        public const double PivotOmega = 14;
        /// <summary>Camera distance easing back out after a collision pull-in (s); pull-in itself is immediate.</summary>
        public const double OutTau = 0.35;
        /// <summary>Playing: the aim point sits this far ahead of the fighter along the camera's facing when the reticle
        /// ray finds no ground nearer (u), and never nearer than MinAim.</summary>
        public const double AimDistance = 9, MinAim = 2.5, MaxAim = 22;

        /// <summary>Sim-space basis of a Unity yaw: forward (screen up) and right on the ground, unit length.</summary>
        public static void Basis(double unityYawDeg, out double upX, out double upZ, out double rightX, out double rightZ)
        {
            double r = unityYawDeg * Math.PI / 180;
            double s = Math.Sin(r), c = Math.Cos(r);
            upX = s;
            upZ = -c;
            rightX = c;
            rightZ = s;
        }

        /// <summary>
        /// Camera-relative move: (right, up) is the stick or keys (each -1..1) relative to the camera's facing; the result is
        /// the world-space move the sim already takes (InputFrame.MoveX / MoveZ), length clamped to 1, direction exact.
        /// </summary>
        public static void CameraRelativeMove(double right, double up, double unityYawDeg, out double x, out double z)
        {
            Basis(unityYawDeg, out double ux, out double uz, out double rx, out double rz);
            x = right * rx + up * ux;
            z = right * rz + up * uz;
            double l2 = x * x + z * z;
            if (l2 > 1)
            {
                double inv = 1 / Math.Sqrt(l2);
                x *= inv;
                z *= inv;
            }
        }

        /// <summary>The aim point the sim gets while playing in ground view: d u ahead of the fighter along the camera facing.</summary>
        public static void AimPoint(double px, double pz, double unityYawDeg, double d, out double ax, out double az)
        {
            Basis(unityYawDeg, out double ux, out double uz, out _, out _);
            if (!(d >= MinAim)) d = MinAim;
            if (d > MaxAim) d = MaxAim;
            ax = px + ux * d;
            az = pz + uz * d;
        }

        /// <summary>The Unity yaw that looks from sim (fx, fz) toward sim (tx, tz); fallback when the points coincide.</summary>
        public static double YawToward(double fx, double fz, double tx, double tz, double fallback)
        {
            double dx = tx - fx, dz = tz - fz;
            if (dx * dx + dz * dz < 1e-8) return fallback;
            // forward sim = (sin psi, -cos psi): psi = atan2(dx, -dz).
            return Normalize(Math.Atan2(dx, -dz) * 180 / Math.PI);
        }

        /// <summary>The Unity yaw that looks along a sim facing (radians, sim (cos f, sin f)); SimSpace.YawDeg's maths.</summary>
        public static double YawOfFacing(double facing) => Normalize(90.0 + facing * 180.0 / Math.PI);

        public static double Normalize(double deg) => ((deg % 360) + 360) % 360;

        /// <summary>The next (dir +1) or previous (dir -1) living actor after start, wrapping; -1 when nobody stands.</summary>
        public static int NextAlive(World w, int start, int dir)
        {
            if (w == null || w.ActorCount <= 0) return -1;
            int n = w.ActorCount;
            if (start < 0 || start >= n) start = dir < 0 ? 0 : n - 1;
            for (int k = 1; k <= n; k++)
            {
                int c = ((start + (dir < 0 ? -k : k)) % n + n) % n;
                if (w.Actors[c].Alive) return c;
            }
            return -1;
        }

        /// <summary>Shortest signed angle from a to b, degrees (-180, 180].</summary>
        public static double DeltaAngle(double a, double b)
        {
            double d = Normalize(b - a);
            return d > 180 ? d - 360 : d;
        }
    }

    /// <summary>
    /// Keeps the ground camera out of geometry (pure): walls, intact breakables and higher terraces from the grid
    /// (SeeThroughProbe.Top, the grid view's boxes), plus vertical cylinders for trees, landmarks (towers) and the Kaiju.
    /// The camera is a sphere of <see cref="Radius"/>; the segment from the pivot to the wanted camera position is marched
    /// and the camera stops <see cref="Clearance"/> before the first contact (never closer than <see cref="MinDistance"/>,
    /// where the view stands inside the fighter's own shoulders rather than inside a wall).
    /// </summary>
    public static class GroundCollision
    {
        /// <summary>He stands in this tree and its trunk is right before him as the lens sees it: a window opens only what is further from him than
        /// half a step, so the trunk would stay on him. Then the whole tree goes. gone: it has; it comes back a little later than it went.</summary>
        public static bool AtHim(double lx, double lz, double px, double pz, double x, double z, bool gone)
        {
            double sx = lx - px, sz = lz - pz, far = Math.Max(Math.Sqrt(sx * sx + sz * sz), 1e-3), more = gone ? 0.15 : 0.0;
            x -= px;
            z -= pz;
            double before = (x * sx + z * sz) / far, side = Math.Abs(x * sz - z * sx) / far;
            return before > -0.1 - more && before < 0.8 + more && side < 0.7 + more;
        }

        public const double Radius = 0.3, Clearance = 0.15, MinDistance = 0.55, Step = 0.1;
        /// <summary>The drawn wall art stands a little above the grid's 1.5 u block: keep this much extra headroom.</summary>
        public const double WallMargin = 0.35;

        /// <summary>Solid top of the world at sim (x, z): -infinity off the map and over the void (cliffs fall away).</summary>
        public static double SolidTop(MapDef map, double x, double z)
        {
            if (map == null || map.Cells == null) return double.NegativeInfinity;
            int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z);
            if (cx < 0 || cz < 0 || cx >= map.Width || cz >= map.Height) return double.NegativeInfinity;
            int i = cz * map.Width + cx;
            byte c = map.Cells[i];
            if (c == Cell.Void) return double.NegativeInfinity;
            double h = map.Height01 != null ? map.Height01[i] : 0;
            if (c == Cell.Wall || c == Cell.BreakableIntact) return h + SeeThroughProbe.WallHeight + WallMargin;
            if (c == Cell.BreakableCracked) return h + 0.75 + WallMargin;
            if (c == Cell.Water) return -0.2;
            return h;
        }

        /// <summary>True when a sphere of radius r at sim (x, y, z) overlaps the grid or a cylinder.</summary>
        public static bool Inside(MapDef map, double x, double y, double z, double r, SeeThroughCylinder[] cyl, int n)
        {
            // Grid: the centre and four points on the sphere's equator (cells are 1 u, r is 0.3: enough samples).
            if (y - r < SolidTop(map, x, z)) return true;
            if (y < SolidTop(map, x + r, z) || y < SolidTop(map, x - r, z) || y < SolidTop(map, x, z + r) || y < SolidTop(map, x, z - r))
                return true;
            if (cyl != null)
            {
                int m = Math.Min(n, cyl.Length);
                for (int k = 0; k < m; k++)
                {
                    SeeThroughCylinder c = cyl[k];
                    double dx = x - c.X, dz = z - c.Z, rr = c.R + r;
                    if (dx * dx + dz * dz < rr * rr && y + r > c.Y0 && y - r < c.Y1) return true;
                }
            }
            return false;
        }

        /// <summary>fix/px-combat-camera-3: the share of the screen (0..1, a box estimate) a vertical cylinder covers seen from
        /// the lens at (lx, ly, lz) with vertical FOV vfov and aspect (1 when the lens is inside it).</summary>
        public static double OccluderShare(double lx, double ly, double lz, in SeeThroughCylinder c, double vfovDeg, double aspect)
        {
            double dx = c.X - lx, dz = c.Z - lz, dc = Math.Sqrt(dx * dx + dz * dz);
            if (dc <= c.R) return ly >= c.Y0 && ly <= c.Y1 ? 1 : 0.5;
            double tv = Math.Tan(Math.Max(10, vfovDeg) * Math.PI / 360), th = tv * Math.Max(0.5, aspect);
            double half = Math.Asin(Math.Min(1, c.R / dc));
            double w = Math.Min(1, Math.Tan(Math.Min(half, 1.5)) / th);
            double near = Math.Max(0.05, dc - c.R);
            double top = Math.Atan((c.Y1 - ly) / near), bot = Math.Atan((c.Y0 - ly) / near);
            double h = Math.Min(1, Math.Max(0, Math.Tan(Math.Min(top, 1.5)) - Math.Tan(Math.Max(bot, -1.5))) / (2 * tv));
            return w * h;
        }

        /// <summary>The share of the picture (0..1) a cylinder fills for a lens that looks at a point, what lies outside the picture left out; 0 for
        /// one further off than that point: it hides nothing of the fight.</summary>
        public static double ViewShare(double lx, double ly, double lz, double atX, double atY, double atZ, in SeeThroughCylinder c, double vfovDeg, double aspect)
        {
            double ax = atX - lx, az = atZ - lz, far = Math.Sqrt(ax * ax + az * az), dx = c.X - lx, dz = c.Z - lz, dc = Math.Sqrt(dx * dx + dz * dz);
            if (far < 1e-3) return 0;
            if (dc <= c.R) return ly >= c.Y0 && ly <= c.Y1 ? 1 : 0;
            if (dc - c.R >= far) return 0;
            double tv = Math.Tan(Math.Max(10, vfovDeg) * Math.PI / 360), th = tv * Math.Max(0.5, aspect);
            double off = Math.Atan2(ax * dz - az * dx, ax * dx + az * dz), half = Math.Asin(c.R / dc), up = Math.Atan2(atY - ly, far), near = Math.Max(0.05, dc - c.R);
            return Within(off - half, off + half, th) * Within(Math.Atan((c.Y0 - ly) / near) - up, Math.Atan((c.Y1 - ly) / near) - up, tv);
        }

        /// <summary>How much of a picture that reaches from -edge to edge lies between two angles (0..1).</summary>
        static double Within(double a, double b, double edge)
        {
            double ta = a <= -1.5 ? -edge : a >= 1.5 ? edge : Math.Max(-edge, Math.Min(edge, Math.Tan(a)));
            double tb = b <= -1.5 ? -edge : b >= 1.5 ? edge : Math.Max(-edge, Math.Min(edge, Math.Tan(b)));
            return Math.Max(0, tb - ta) / (2 * edge);
        }

        /// <summary>fix/px-combat-camera-3: true when the segment a-b passes through the cylinder (in plan and in height),
        /// ignoring its last stopShort u.</summary>
        public static bool Crosses(double ax, double ay, double az, double bx, double by, double bz, double stopShort, in SeeThroughCylinder c)
        {
            double dx = bx - ax, dy = by - ay, dz = bz - az;
            double len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            double end = len - stopShort;
            if (!(end > 0)) return false;
            for (double t = 0; t <= end; t += Step * 0.5)
            {
                double k = t / len, x = ax + dx * k, y = ay + dy * k, z = az + dz * k;
                double ex = x - c.X, ez = z - c.Z;
                if (ex * ex + ez * ez < c.R * c.R && y > c.Y0 && y < c.Y1) return true;
            }
            return false;
        }

        /// <summary>fix/px-combat-camera-3: how far back (at most want) the lens may sit along (dx, dy, dz) from (px, py, pz)
        /// so that no cylinder crossing the sight line to the chest (sx, sy, sz) covers more than MaxOccluderShare of the
        /// screen: pulled in past it. When even MinDistance does not clear it, want comes back with blocked set (the caller
        /// fades it instead) and r its radius.</summary>
        public static double SightLimit(double px, double py, double pz, double dx, double dy, double dz, double want,
            double sx, double sy, double sz, double vfovDeg, double aspect, SeeThroughCylinder[] cyl, int n, out bool blocked, out double r)
        {
            blocked = false;
            r = 0;
            if (cyl == null || n <= 0 || !(want > MinDistance)) return want;
            int m = Math.Min(n, cyl.Length);
            for (double t = want; t >= MinDistance - 1e-9; t -= Step)
            {
                double lx = px + dx * t, ly = py + dy * t, lz = pz + dz * t;
                bool big = false;
                for (int k = 0; k < m && !big; k++)
                {
                    if (!Crosses(lx, ly, lz, sx, sy, sz, CombatFrame.SightStopU, cyl[k])) continue;
                    if (OccluderShare(lx, ly, lz, cyl[k], vfovDeg, aspect) <= GroundFollow.MaxOccluderShare) continue;
                    big = true;
                    r = Math.Max(r, cyl[k].R);
                }
                if (!big) { r = 0; return t; }
            }
            blocked = true;
            return want;
        }

        /// <summary>fix/px-combat-camera-2: true when the sight line from a (the lens) to b (a fighter's chest) meets the grid
        /// or a cylinder (trees with their crowns, rocks, crystals, props, buildings) before stopShort u from b. The lens
        /// itself inside something counts as blocked.</summary>
        public static bool Occluded(MapDef map, double ax, double ay, double az, double bx, double by, double bz, double stopShort,
            SeeThroughCylinder[] cyl, int n)
        {
            double dx = bx - ax, dy = by - ay, dz = bz - az;
            double len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            double end = len - stopShort;
            if (!(end > 0)) return false;
            dx /= len; dy /= len; dz /= len;
            for (double t = 0; t <= end; t += Step)
                if (Inside(map, ax + dx * t, ay + dy * t, az + dz * t, CombatFrame.SightRadius, cyl, n)) return true;
            return Inside(map, ax + dx * end, ay + dy * end, az + dz * end, CombatFrame.SightRadius, cyl, n);
        }

        /// <summary>
        /// How far (u) the camera may sit from the pivot (px, py, pz) along the unit direction (dx, dy, dz), at most want.
        /// The pivot itself is never tested (it is inside the fighter). Below MinDistance the caller lifts the camera over
        /// the fighter's head instead (GroundFollow).
        /// </summary>
        public static double Resolve(MapDef map, double px, double py, double pz, double dx, double dy, double dz, double want,
            SeeThroughCylinder[] cyl, int n)
        {
            if (!(want > 0)) return 0;
            int steps = (int)Math.Ceiling(want / Step);
            double safe = 0;
            for (int i = 1; i <= steps; i++)
            {
                double t = Math.Min(want, i * Step);
                if (Inside(map, px + dx * t, py + dy * t, pz + dz * t, Radius, cyl, n))
                    return Math.Max(0, Math.Min(safe, t - Clearance));
                safe = t;
            }
            return want;
        }
    }

    /// <summary>
    /// feat/follow-camera-1: the follow's shape. Unset (default) = the ground view's own numbers (GroundCamera.Distance,
    /// PivotHeight, Shoulder, pitch limits); the third-person and first-person views pass theirs (FollowCamera).
    /// </summary>
    public struct GroundRig
    {
        public bool Set;
        /// <summary>First person: the camera sits at the pivot (the eyes), a little ahead along the view; no pull-in.</summary>
        public bool FirstPerson;
        public double Distance, PivotHeight, Shoulder, MinPitch, MaxPitch;
    }

    /// <summary>One frame's inputs to <see cref="GroundFollow.Step"/>.</summary>
    public struct GroundFollowInput
    {
        /// <summary>The follow's shape (unset: the ground view's).</summary>
        public GroundRig Rig;
        public double Dt;
        /// <summary>The followed body in sim space and the ground under it.</summary>
        public double TargetX, TargetZ, GroundY;
        /// <summary>Extra pivot height (the Kaiju is 5 u tall: the camera frames its chest, not its feet).</summary>
        public double PivotLift;
        /// <summary>Extra distance (the Kaiju needs room).</summary>
        public double ExtraDistance;
        /// <summary>The yaw auto mode swings toward (Unity degrees): behind the fighter's facing, toward his aim or the hill.</summary>
        public double WantYaw;
        /// <summary>Auto yaw on (watching); off while playing (the player's mouse or stick owns the yaw).</summary>
        public bool AutoYaw;
        /// <summary>Manual orbit this frame (degrees): yaw right, pitch down.</summary>
        public double OrbitYaw, OrbitPitch;
        /// <summary>Cut: frame the target at once (new target, entering the view).</summary>
        public bool Snap;
        public MapDef Map;
        public SeeThroughCylinder[] Cylinders;
        public int CylinderCount;
        /// <summary>fix/px-combat-camera-3 (pass 3: the plain follow pumped 1.6 to 4.7 u in half a second in a forest): the
        /// distance pulls in at once but lets out only after the path has been clear for ClearHoldSeconds, then over about
        /// a second (SlowOutTau). Off: the old OutTau ease (the director's watch view).</summary>
        public bool SlowOut;
        /// <summary>fix/px-combat-camera-3: the followed fighter's chest (sim). With SightOn, a scenery cylinder between the
        /// lens and it that would cover more than MaxOccluderShare of the screen pulls the lens in past it.</summary>
        public bool SightOn;
        public double SightX, SightY, SightZ;
        /// <summary>Vertical field of view (deg) and aspect for the occluder's screen share.</summary>
        public double VFovDeg, Aspect;
        /// <summary>The third-person play camera (GroundFollow.StepRobust): at a wall it comes forward, level. With Stone, Cylinders
        /// holds only what moves (the kaiju, the egg); what trees and props hide is faded by GroundView, never dodged.</summary>
        public bool Robust;
        /// <summary>Where stone is; null until it is worked out (then Cylinders has the rough columns).</summary>
        public StoneShape Stone;
        /// <summary>fix/px-camera-in-editor: 1 = the robust look keeps the whole fighter in frame, 0 = only his chest (the
        /// combat framing aims between the fighters).</summary>
        public double BodyRule;
        /// <summary>Which way he faces (sim; 0, 0: the way the view looks): his weapon is ahead of him, on his right.</summary>
        public double FaceX, FaceZ;
        /// <summary>Watching others, nobody steers: the lens never goes through anything, also not for a moment (KeepOut).</summary>
        public bool Strict;
        /// <summary>With Strict: what it keeps out of besides the grid, the stone and Cylinders (the watched scene's trunks and towers).</summary>
        public SeeThroughCylinder[] Keep;
        public int KeepCount;
        /// <summary>The player's own tilt (deg), without what a framed fight adds to it: his hand turns the view at once (StepRobust).</summary>
        public double HandPitch;
    }

    /// <summary>
    /// The low follow (pure, testable): a pivot on the followed body's chest on a stiff spring, a yaw that eases behind
    /// the body (or is turned by the player), a pitch the player may orbit, an over-the-shoulder offset, and a distance
    /// that collision pulls in at once and lets out slowly. Output: camera position (sim x, height, sim z) and the yaw /
    /// pitch it looks along.
    /// </summary>
    public sealed class GroundFollow
    {
        public double Yaw { get; private set; } = 315;
        public double Pitch { get; private set; } = GroundCamera.PitchDeg;
        /// <summary>Current camera distance after collision and easing.</summary>
        public double Dist { get; private set; } = GroundCamera.Distance;
        /// <summary>The distance collision allowed this frame (tests).</summary>
        public double Allowed { get; private set; } = GroundCamera.Distance;
        public double PivotX => _px.X;
        public double PivotY => _py.X;
        public double PivotZ => _pz.X;
        /// <summary>Camera position, sim x / height / sim z.</summary>
        public double CamX { get; private set; }
        public double CamY { get; private set; }
        public double CamZ { get; private set; }
        /// <summary>fix/px-combat-camera-3: a scenery cylinder still stands between the lens and the chest this frame (the
        /// pull-in could not clear it), and its radius: GroundView widens the occluder dither for it.</summary>
        public bool SightBlocked { get; private set; }
        public double SightR { get; private set; }

        public const double ClearHoldSeconds = 0.4, SlowOutTau = 0.33, MaxOccluderShare = 0.35;
        double _clearFor;

        readonly Spring1 _px = CameraSpring.CreateSpring(0), _py = CameraSpring.CreateSpring(0), _pz = CameraSpring.CreateSpring(0);
        double _sinceOrbit = 999;
        bool _placed;

        public void SetYaw(double yaw) => Yaw = GroundCamera.Normalize(yaw);
        public void SetPitch(double p) => Pitch = Clamp(p, GroundCamera.MinPitchDeg, GroundCamera.MaxPitchDeg);
        /// <summary>Pitch within explicit limits (the follow views' wider ranges).</summary>
        public void SetPitch(double p, double lo, double hi) => Pitch = Clamp(p, lo, hi);
        /// <summary>Counts as a manual orbit now: auto yaw waits OrbitHoldSeconds before it swings back.</summary>
        public void HoldAuto() => _sinceOrbit = 0;

        public void Step(in GroundFollowInput f)
        {
            double dt = f.Dt > 0 ? f.Dt : 0;
            bool rig = f.Rig.Set;
            double pivotH = rig ? f.Rig.PivotHeight : GroundCamera.PivotHeight;
            double minP = rig ? f.Rig.MinPitch : GroundCamera.MinPitchDeg, maxP = rig ? f.Rig.MaxPitch : GroundCamera.MaxPitchDeg;
            double shoulder = rig ? f.Rig.Shoulder : GroundCamera.Shoulder;
            double baseDist = rig ? f.Rig.Distance : GroundCamera.Distance;
            double gx = f.TargetX, gy = f.GroundY + pivotH + f.PivotLift, gz = f.TargetZ;
            bool snap = f.Snap || !_placed;
            if (snap)
            {
                _px.X = gx; _py.X = gy; _pz.X = gz;
                _px.V = _py.V = _pz.V = 0;
                _placed = true;
            }
            else
            {
                CameraSpring.SpringStep(_px, gx, GroundCamera.PivotOmega, dt);
                CameraSpring.SpringStep(_py, gy, GroundCamera.PivotOmega, dt);
                CameraSpring.SpringStep(_pz, gz, GroundCamera.PivotOmega, dt);
            }

            // Yaw: manual orbit first; auto swings behind the body once the orbit has rested.
            bool orbiting = Math.Abs(f.OrbitYaw) > 1e-6 || Math.Abs(f.OrbitPitch) > 1e-6;
            if (orbiting) _sinceOrbit = 0;
            else _sinceOrbit += dt;
            Yaw = GroundCamera.Normalize(Yaw + f.OrbitYaw);
            Pitch = Clamp(Pitch + f.OrbitPitch, minP, maxP);
            if (f.AutoYaw)
            {
                if (snap) Yaw = GroundCamera.Normalize(f.WantYaw);
                else if (_sinceOrbit >= GroundCamera.OrbitHoldSeconds && dt > 0)
                {
                    double k = 1 - Math.Exp(-dt / GroundCamera.YawTau);
                    Yaw = GroundCamera.Normalize(Yaw + GroundCamera.DeltaAngle(Yaw, f.WantYaw) * k);
                    // The pitch drifts home too, so an orbit never leaves the director's shots looking at the sky.
                    Pitch += (GroundCamera.PitchDeg - Pitch) * k * 0.5;
                }
            }

            // The view ray (sim space): forward (yaw, pitch), the camera behind the pivot along it, shifted right.
            GroundCamera.Basis(Yaw, out double ux, out double uz, out double rx, out double rz);
            double pr = Pitch * Math.PI / 180;
            double cp = Math.Cos(pr), sp = Math.Sin(pr);
            double fx = ux * cp, fy = -sp, fz = uz * cp;
            if (rig && f.Rig.FirstPerson)
            {
                // The eyes: the pivot a little ahead along the ground facing (the hidden body never fills the lens).
                // follow-camera-3: the eyes never poke into a wall the fighter is pressed against.
                double ef = FollowCamera.EyeOffset(f.Map, _px.X, _py.X, _pz.X, ux, uz, f.Cylinders, f.CylinderCount);
                CamX = _px.X + ux * ef;
                CamY = _py.X;
                CamZ = _pz.X + uz * ef;
                Dist = Allowed = 0;
                OverHead = false;
                return;
            }
            double ox = _px.X + rx * shoulder, oy = _py.X, oz = _pz.X + rz * shoulder;
            // The shoulder offset itself must not sit inside a wall: shrink it first (pivot to shoulder segment).
            // fix/px-combat-camera: either side (the combat framing shifts the lens left as well as right; a left shift was
            // never tested against walls before). A positive shoulder takes exactly the old path.
            double sAbs = Math.Abs(shoulder), sDir = shoulder >= 0 ? 1 : -1;
            double sh = sAbs > 0 ? GroundCollision.Resolve(f.Map, _px.X, _py.X, _pz.X, rx * sDir, 0, rz * sDir, sAbs, f.Cylinders, f.CylinderCount) : 0;
            if (f.Stone != null) while (sh > 0 && f.Stone.Touches(_px.X + rx * sDir * sh, _py.X, _pz.X + rz * sDir * sh, GroundCollision.Radius)) sh = Math.Max(0, sh - 0.1);
            if (sh < sAbs)
            {
                ox = _px.X + rx * sDir * sh;
                oz = _pz.X + rz * sDir * sh;
            }
            double want = baseDist + f.ExtraDistance;
            if (f.Robust) { StepRobust(f, dt, snap, ox, oy, oz, ux, uz, want); return; }
            double allowed = GroundCollision.Resolve(f.Map, ox, oy, oz, -fx, -fy, -fz, want, f.Cylinders, f.CylinderCount);
            SightBlocked = false;
            SightR = 0;
            if (f.SightOn)
            {
                allowed = GroundCollision.SightLimit(ox, oy, oz, -fx, -fy, -fz, allowed, f.SightX, f.SightY, f.SightZ, f.VFovDeg, f.Aspect,
                                                     f.Cylinders, f.CylinderCount, out bool blocked, out double r);
                SightBlocked = blocked;
                SightR = r;
            }
            Allowed = allowed;
            if (snap || allowed < Dist) { Dist = allowed; _clearFor = 0; }
            else if (dt > 0)
            {
                if (f.SlowOut)
                {
                    // pull in at once; out only once the path has stayed clear ClearHoldSeconds, then slowly (no pumping)
                    _clearFor = allowed > Dist + 0.05 ? _clearFor + dt : 0;
                    if (_clearFor >= ClearHoldSeconds) Dist += (allowed - Dist) * (1 - Math.Exp(-dt / SlowOutTau));
                }
                else Dist += (allowed - Dist) * (1 - Math.Exp(-dt / GroundCamera.OutTau));
            }
            if (Dist > allowed) Dist = allowed;
            CamX = ox - fx * Dist;
            CamY = oy - fy * Dist;
            CamZ = oz - fz * Dist;
            // Never under the ground below the camera (a downhill orbit or a low pitch over a terrace edge).
            double floor = GroundCollision.SolidTop(f.Map, CamX, CamZ);
            if (CamY - GroundCollision.Radius < floor) CamY = floor + GroundCollision.Radius;
            // Backed against a wall (no room even for MinDistance) or still touching after the lift: look over the
            // fighter's head from just above him; last resort the pivot itself (inside the fighter, never inside a wall).
            if (Dist < GroundCollision.MinDistance || GroundCollision.Inside(f.Map, CamX, CamY, CamZ, GroundCollision.Radius, f.Cylinders, f.CylinderCount))
            {
                double hx = gx - fx * 0.25, hy = gy + HeadLift, hz = gz - fz * 0.25;
                if (!GroundCollision.Inside(f.Map, hx, hy, hz, GroundCollision.Radius, f.Cylinders, f.CylinderCount))
                {
                    CamX = hx; CamY = hy; CamZ = hz;
                }
                else
                {
                    CamX = gx; CamY = gy; CamZ = gz;
                }
                OverHead = true;
            }
            else OverHead = false;
        }

        // ------------------------------------------------------------------ the third-person boom

        /// <summary>
        /// The lens keeps its distance and its height behind him, whatever stone stands between: that stone is drawn see-through (StoneGhost),
        /// so nothing makes the lens come forward, climb over his head or tip down. Only where it would itself stand in stone, or where the
        /// kaiju, the egg or the ground's own steps hide him, does it move: to the nearest free place, a little nearer, higher or beside (StandFree).
        /// RobustNear: the least it stands behind him. LensClear: never nearer to stone than this while there is a free place.
        /// RobustFloor: the lens over the ground. RobustFrameMargin (deg): he stays this far inside the picture.
        /// </summary>
        public const double RobustNear = 1.6, LensClear = 0.3, LensLikes = 0.55, RobustFloor = 0.7, RobustFrameMargin = 5;
        /// <summary>The fighter for the frame rule: the sight point (chest) is RobustChestUp over his feet, he is RobustBodyTall.</summary>
        public const double RobustChestUp = 1.2, RobustBodyTall = 2.1;
        /// <summary>How fast the boom takes a new length asked for by the framing (s).</summary>
        public const double RobustWantTau = 0.35;
        /// <summary>The rule that turns the view to keep the whole fighter in the picture fades out between these lengths (u): from
        /// close behind him it would look at the ground.</summary>
        public const double BodyRuleNone = 1.8, BodyRuleFull = 3.6;

        /// <summary>The view tips only calmly: at most TiltSpeed deg a second (the player's own hand turns it at once). While a stone holds the lens off
        /// its own place the view stays between StonePitchLow and StonePitch, tips further down when he needs it, and goes back only after TiltHold s
        /// with room: the horizon used to nod up and down at every wall.</summary>
        public const double TiltSpeed = 60, StonePitchLow = 14, StonePitch = 25, TiltHold = 1, FightHold = 2;
        /// <summary>What the view always shows of him: head, shoulders and the weapon in his hand, BodyMargin deg inside the picture.</summary>
        public const double BodyMargin = 2.5, ShouldersUp = 1.45, ShouldersWide = 0.32, WeaponUp = 1.05, WeaponAhead = 0.35, WeaponRight = 0.4, NearTau = 0.12;

        /// <summary>Where the lens may step to from its own place (u): forward, beside, up, further back, in steps of StandStep. A move up costs least, one
        /// back most; the place it has is kept until another costs StandKept less, or any costs less for StandHold s.</summary>
        public const double StandForward = 3.3, StandBeside = 2.4, StandUp = 1.8, StandBack = 0.9, StandStep = 0.3, StandMost = 3.4, StandKept = 0.6, StandHold = 0.5, StandTau = 0.18, MostBeside = 0.4;

        /// <summary>However its place changes, the lens gets there over a few frames: never more than GlideShare of the way, or GlideSpeed u a second, in one.
        /// Steps under GlideFree u are taken whole.</summary>
        public const double GlideShare = 0.3, GlideSpeed = 12, GlideFree = 0.1;

        static readonly double[] StandR, StandU, StandB, StandCost;
        double _offR, _offU, _offB, _goalR, _goalU, _goalB, _betterFor, _tilt, _gr, _gu, _gb;
        bool _atWant;
        /// <summary>The lens touches stone: it is passing through a wall on its way, or nowhere near is free.</summary>
        public bool Blocked { get; private set; }
        /// <summary>How far the lens is held off its own place (u).</summary>
        public double Off => Math.Sqrt(_offR * _offR + _offU * _offU + _offB * _offB);

        static GroundFollow()
        {
            var all = new System.Collections.Generic.List<(double c, double r, double u, double b)>();
            int across = (int)Math.Round(StandBeside / StandStep);
            for (int i = -(int)Math.Round(StandForward / StandStep); i <= (int)Math.Round(StandBack / StandStep); i++)
                for (int j = -across; j <= across; j++)
                    for (int k = 0; k <= (int)Math.Round(StandUp / StandStep); k++)
                    {
                        double b = i * StandStep, r = j * StandStep, u = k * StandStep;
                        double c = StandCosts(r, u, b);
                        if (c <= StandMost) all.Add((c, r, u, b));
                    }
            all.Sort();
            StandR = new double[all.Count]; StandU = new double[all.Count]; StandB = new double[all.Count]; StandCost = new double[all.Count];
            for (int i = 0; i < all.Count; i++) { StandCost[i] = all[i].c; StandR[i] = all[i].r; StandU[i] = all[i].u; StandB[i] = all[i].b; }
        }

        static double StandCosts(double r, double u, double b) => Math.Sqrt(r * r + 0.7 * u * u + (b > 0 ? 1.7 : 1) * b * b);

        bool Hit(in GroundFollowInput f, double x, double y, double z, double r) =>
            GroundCollision.Inside(f.Map, x, y, z, r, f.Cylinders, f.CylinderCount) || (f.Stone != null && f.Stone.Touches(x, y, z, r));

        /// <summary>The lens may stand here: clear of stone, not inside a hollow tower, and neither the kaiju, the egg nor a step of the ground hides him.</summary>
        bool Free(in GroundFollowInput f, double x, double y, double z, double clear)
        {
            if (y - RobustFloor < GroundCollision.SolidTop(f.Map, x, z) || Hit(f, x, y, z, clear) || (f.Stone != null && f.Stone.Encloses(x, y, z))) return false;
            double hy = f.SightY + EyesUp;
            int n = f.Cylinders != null ? Math.Min(f.CylinderCount, f.Cylinders.Length) : 0;
            for (int k = 0; k < n; k++)
            {
                SeeThroughCylinder c = f.Cylinders[k];
                double dx = f.SightX - c.X, dz = f.SightZ - c.Z, rr = c.R + LensLikes;
                if (c.Keep == KeepWhole.EggStand || _through) continue;   // the egg itself is drawn see-through while it hides him
                if (dx * dx + dz * dz < rr * rr) continue;   // he stands against it
                if (GroundCollision.Crosses(x, y, z, f.SightX, hy, f.SightZ, 0, c) || GroundCollision.Crosses(x, y, z, f.SightX, f.SightY, f.SightZ, 0, c)) return false;
            }
            if (f.Map != null)
                for (double t = 0.1; t < 0.95; t += 0.1)
                    if (y + (hy - y) * t < Ground(f.Map, x + (f.SightX - x) * t, z + (f.SightZ - z) * t)) return false;
            return true;
        }

        /// <summary>Some stone is within r u of the lens, or of where it will be in a moment (ax, az further, sim).</summary>
        public bool StoneAtLens(StoneShape stone, double r, double ax = 0, double az = 0) => stone != null
            && (stone.Touches(CamX, CamY, CamZ, r) || ((ax != 0 || az != 0) && (stone.Touches(CamX + ax * 0.5, CamY, CamZ + az * 0.5, r) || stone.Touches(CamX + ax, CamY, CamZ + az, r))));

        /// <summary>Stone stands between the lens and the body with its feet at sim (x, z), height y: his head, chest, knees or a shoulder.</summary>
        public bool HiddenByStone(MapDef map, StoneShape stone, double x, double y, double z)
        {
            if (stone == null) return false;
            double dx = x - CamX, dz = z - CamZ, flat = Math.Max(1e-3, Math.Sqrt(dx * dx + dz * dz)), sx = -dz / flat * 0.5, sz = dx / flat * 0.5;
            return Between(map, stone, x, y + 1.9, z) || Between(map, stone, x, y + 1.25, z) || Between(map, stone, x, y + 0.5, z)
                   || Between(map, stone, x + sx, y + 1.3, z + sz) || Between(map, stone, x - sx, y + 1.3, z - sz);
        }

        /// <summary>A wall that can be broken (the grid stands for it, StoneShape does not know it).</summary>
        static bool WallCell(MapDef map, double x, double y, double z)
        {
            double top = GroundCollision.SolidTop(map, x, z);
            return y < top - GroundCollision.WallMargin && y > GroundHeight.At(map, x, z) + 0.3 && top - GroundHeight.At(map, x, z) > 0.8;
        }

        bool Between(MapDef map, StoneShape stone, double x, double y, double z)
        {
            double dx = x - CamX, dy = y - CamY, dz = z - CamZ, far = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            for (double t = 0; t < far - 0.4; t += 0.1) if (stone.Touches(CamX + dx * t / far, CamY + dy * t / far, CamZ + dz * t / far, 0.02) || WallCell(map, CamX + dx * t / far, CamY + dy * t / far, CamZ + dz * t / far)) return true;
            return false;
        }

        /// <summary>The height of the ground alone (not the walls on it); nothing off the map and over the void.</summary>
        static double Ground(MapDef map, double x, double z)
        {
            double top = GroundCollision.SolidTop(map, x, z);
            return double.IsNegativeInfinity(top) ? top : GroundHeight.At(map, x, z);
        }

        /// <summary>His eyes over the sight point (u).</summary>
        public const double EyesUp = 0.65;

        void StepRobust(in GroundFollowInput f, double dt, bool snap, double ox, double oy, double oz, double ux, double uz, double want)
        {
            OverHead = false;
            want = Math.Max(RobustNear, want);
            Pitch = CalmOwn(f, dt, snap);
            double pr = Pitch * Math.PI / 180, cp = Math.Cos(pr), sp = Math.Sin(pr);
            Allowed = want;
            if (snap) Dist = want;
            else if (dt > 0) Dist += (want - Dist) * (1 - Math.Exp(-dt / RobustWantTau));
            _atWant = Dist >= want - 0.05;
            CamX = ox - ux * cp * Dist;
            CamY = oy + sp * Dist;
            CamZ = oz - uz * cp * Dist;
            double floor = Ground(f.Map, CamX, CamZ);
            if (CamY - RobustFloor < floor) CamY = floor + RobustFloor;
            Govern(f, dt, snap, want);
            StandFree(f, dt, snap, ux, uz);
            if (!f.Strict) PastTheKaiju(f, dt, snap, ux, uz);
            Glide(f, dt, snap, ux, uz);
            if (f.Strict) KeepOut(f, snap, ux, uz);
            Blocked = Hit(f, CamX, CamY, CamZ, LensClear * 0.5);
            SightBlocked = false;
            SightR = 0;
            // The drawn look: the whole fighter (feet to head top) stays RobustFrameMargin inside the bottom and top of the picture;
            // when he is too tall for that at this distance, he is centred. Close behind him only his upper half counts.
            double near = Clamp((Dist - BodyRuleNone) / (BodyRuleFull - BodyRuleNone), 0, 1);
            double k = Clamp(f.BodyRule, 0, 1), rule = near * near * (3 - 2 * near);
            double h = Math.Max(1e-3, Math.Sqrt((CamX - f.SightX) * (CamX - f.SightX) + (CamZ - f.SightZ) * (CamZ - f.SightZ)));
            double feetY = f.SightY - RobustChestUp, headY = feetY + RobustBodyTall, fov = f.VFovDeg > 0 ? f.VFovDeg : 60;
            double sFeet = Math.Atan2(CamY - feetY, h) * 180 / Math.PI, sHead = Math.Atan2(CamY - headY, h) * 180 / Math.PI;
            double half = Math.Max(10, fov * 0.5) - RobustFrameMargin;
            double sChest = Math.Atan2(CamY - f.SightY, h) * 180 / Math.PI;
            double lo = sFeet - half, hi = sHead + half;
            double whole = lo <= hi ? Clamp(Pitch, lo, hi) : (sFeet + sHead) * 0.5;
            double chestOnly = Clamp(Pitch, sChest - half, sChest + half);
            double tilt = (chestOnly + (whole - chestOnly) * k - Pitch) * rule;
            _tilt += (tilt - _tilt) * (snap ? 1 : 1 - Math.Exp(-dt / NearTau));
            // Head, shoulders and weapon, from where the lens really stands: at once, never late.
            double ahead = (f.SightX - CamX) * ux + (f.SightZ - CamZ) * uz;
            double face = Math.Sqrt(f.FaceX * f.FaceX + f.FaceZ * f.FaceZ), ax = face > 1e-6 ? f.FaceX / face : ux, az = face > 1e-6 ? f.FaceZ / face : uz;
            double wx = ax * WeaponAhead - az * WeaponRight, wz = az * WeaponAhead + ax * WeaponRight;   // the weapon from his middle
            double wAhead = ahead + wx * ux + wz * uz;
            double sAhead = (ax * uz - az * ux) * ShouldersWide;   // the right shoulder from his middle
            bool weapon = wAhead > 0.25;   // turned to the lens with no room between them, his hand is beside it: nothing would show it
            double low = Math.Atan2(CamY - feetY - ShouldersUp, ahead - Math.Abs(sAhead));
            if (weapon) low = Math.Max(low, Math.Atan2(CamY - feetY - WeaponUp, wAhead));
            low *= 180 / Math.PI;
            double top = Math.Atan2(CamY - headY, ahead) * 180 / Math.PI, edge = Math.Max(10, fov * 0.5) - BodyMargin;
            double own = Pitch, look = own + _tilt;
            look = Math.Min(look, top + edge);
            look = Math.Max(look, Math.Min(low - edge, Math.Max(own, StonePitch)));
            bool stone = Off > 0.3;
            _room = snap ? (stone ? 0 : TiltHold) : stone ? 0 : _room + dt;
            if (_room < TiltHold) look = Math.Max(Math.Min(look, Math.Max(StonePitch, f.HandPitch)), Math.Min(_look + _handTurn, StonePitch));
            Pitch = _look = snap ? look : Calm(_look + _handTurn, look, dt);
        }

        double _look, _own, _hand, _handTurn, _room = TiltHold, _level;

        static double Calm(double from, double to, double dt) => from + Clamp(to - from, -TiltSpeed * dt, TiltSpeed * dt);

        /// <summary>The tilt the boom lies at: the player's own with what the framing of a fight adds, calmly, and level at a stone (TiltSpeed).</summary>
        double CalmOwn(in GroundFollowInput f, double dt, bool snap)
        {
            _handTurn = snap ? 0 : f.HandPitch - _hand;
            _hand = f.HandPitch;
            double to = Pitch;
            if (_room < TiltHold) to = Math.Max(Math.Min(to, Math.Max(StonePitch, f.HandPitch)), Math.Min(f.HandPitch, StonePitchLow));
            // a framed fight that ends leaves the view tipped for FightHold s: the next one often starts within them
            _level = snap || to >= _own + _handTurn - 0.5 ? 0 : _level + dt;
            if (_level > 0 && _level < FightHold) to = _own + _handTurn;
            return _own = snap ? to : Calm(_own + _handTurn, to, dt);
        }

        /// <summary>The nearest free place to the one the boom gives, kept while it is free and about as near as the best.</summary>
        void StandFree(in GroundFollowInput f, double dt, bool snap, double ux, double uz)
        {
            double bx = CamX, by = CamY, bz = CamZ;
            _through = false;
            if (!Search(f, dt, snap, ux, uz, bx, by, bz))
            {
                // nowhere near does it see him past the kaiju or a step of the ground: it stays where it is clear (his shape shows through the kaiju)
                _through = true;
                Search(f, dt, snap, ux, uz, bx, by, bz);
            }
            double k = snap ? 1 : 1 - Math.Exp(-dt / StandTau);
            _offR += (_goalR - _offR) * k;
            _offU += (_goalU - _offU) * k;
            _offB += (_goalB - _offB) * k;
            if (!Free(f, bx - uz * _offR - ux * _offB, by + _offU, bz + ux * _offR - uz * _offB, LensClear * 0.5)) { _offR = _goalR; _offU = _goalU; _offB = _goalB; }   // on its way it is in stone: no lingering
            CamX = bx - uz * _offR - ux * _offB;
            CamY = by + _offU;
            CamZ = bz + ux * _offR - uz * _offB;
        }

        bool _through;

        /// <summary>He stays near the middle of the picture: from this place he stands at most MostBeside of his distance to the side, or as far as the framing itself puts him (a fight's).</summary>
        static bool Centred(in GroundFollowInput f, double ux, double uz, double x, double z, double framed)
        {
            double dx = x - f.SightX, dz = z - f.SightZ, right = dz * ux - dx * uz, back = -(dx * ux + dz * uz);
            return back > 0.5 && Math.Abs(right) < Math.Max(Math.Max(CombatFrame.NoTurnShoulderU, framed) + 0.1, MostBeside * back);
        }

        /// <summary>Takes the best place into the goal; false when there is none at all.</summary>
        bool Search(in GroundFollowInput f, double dt, bool snap, double ux, double uz, double bx, double by, double bz)
        {
            double gx = bx - uz * _goalR - ux * _goalB, gz = bz + ux * _goalR - uz * _goalB;
            double framed = Math.Abs((bz - f.SightZ) * ux - (bx - f.SightX) * uz);
            bool kept = Centred(f, ux, uz, gx, gz, framed) && Free(f, gx, by + _goalU, gz, LensClear);
            double cost = kept ? StandCosts(_goalR, _goalU, _goalB) : 99;
            int best = -1;
            for (int i = 0; i < StandCost.Length && StandCost[i] < cost - 0.05; i++)
            {
                double x = bx - uz * StandR[i] - ux * StandB[i], z = bz + ux * StandR[i] - uz * StandB[i];
                if (!Centred(f, ux, uz, x, z, framed) || !Free(f, x, by + StandU[i], z, LensClear)) continue;
                best = i;
                break;
            }
            _betterFor = best >= 0 && kept ? _betterFor + dt : 0;
            if (best >= 0 && (snap || !kept || StandCost[best] < cost - StandKept || _betterFor > StandHold)) { _goalR = StandR[best]; _goalU = StandU[best]; _goalB = StandB[best]; _betterFor = 0; }
            return kept || best >= 0;
        }

        bool KeptOut(in GroundFollowInput f, double x, double y, double z) =>
            !Hit(f, x, y, z, LensClear) && !GroundCollision.Inside(null, x, y, z, LensClear, f.Keep, f.KeepCount) && (f.Stone == null || !f.Stone.Encloses(x, y, z));

        double _keptR, _keptU, _keptB;

        /// <summary>Watching others: where the lens would be inside anything, it takes the free place nearest to both that one and the one it had, so it goes
        /// round a tower and not through it. With none near it comes forward to him.</summary>
        void KeepOut(in GroundFollowInput f, bool snap, double ux, double uz)
        {
            if (!KeptOut(f, CamX, CamY, CamZ))
            {
                double bx = CamX, by = CamY, bz = CamZ, least = 99;
                int best = -1;
                for (int i = 0; i < StandCost.Length && StandCost[i] < least; i++)
                {
                    double r = _gr + StandR[i] - _keptR, u = _gu + StandU[i] - _keptU, b = _gb + StandB[i] - _keptB;
                    double cost = StandCost[i] + (snap ? 0 : 0.7 * Math.Sqrt(r * r + u * u + b * b));
                    if (cost >= least || !KeptOut(f, bx - uz * StandR[i] - ux * StandB[i], by + StandU[i], bz + ux * StandR[i] - uz * StandB[i])) continue;
                    least = cost;
                    best = i;
                }
                if (best >= 0)
                {
                    CamX = bx - uz * StandR[best] - ux * StandB[best];
                    CamY = by + StandU[best];
                    CamZ = bz + ux * StandR[best] - uz * StandB[best];
                }
                else
                    for (double t = 0.05; t <= 1 && !KeptOut(f, CamX, CamY, CamZ); t += 0.05)
                    {
                        CamX = bx + (f.SightX - bx) * t;
                        CamY = by + (f.SightY + EyesUp - by) * t;
                        CamZ = bz + (f.SightZ - bz) * t;
                    }
                double dx = CamX - f.SightX, dz = CamZ - f.SightZ;
                _gr = dz * ux - dx * uz;
                _gu = CamY - f.SightY;
                _gb = -(dx * ux + dz * uz);
            }
            _keptR = _gr;
            _keptU = _gu;
            _keptB = _gb;
        }

        /// <summary>The grown kaiju is wider than the cylinder that stands for it, and it does not go see-through: a lens that would stand in its body (InBody u
        /// from its side) goes straight back along the view until all of it is before the lens (Clear u), at most PastMost.</summary>
        public const double InBody = 1.2, InBodyKept = 1.7, PastClear = 1.8, PastMost = 6;
        double _past;

        void PastTheKaiju(in GroundFollowInput f, double dt, bool snap, double ux, double uz)
        {
            double to = 0;
            int n = f.Cylinders != null ? Math.Min(f.CylinderCount, f.Cylinders.Length) : 0;
            for (int i = 0; i < n; i++)
            {
                SeeThroughCylinder c = f.Cylinders[i];
                if (c.Id != 0 || c.Keep != 0 || c.Soft || c.Y1 - c.Y0 < 4) continue;   // the only one of these that walks
                double dx = CamX - c.X, dz = CamZ - c.Z, r = c.R + (_past > 0.05 ? InBodyKept : InBody), all = c.R + PastClear;
                if (dx * dx + dz * dz > r * r || CamY > c.Y1 + 0.3) continue;
                for (double b = 0.3; b <= PastMost && to <= 0; b += 0.3)
                {
                    double x = CamX - ux * b, z = CamZ - uz * b;
                    if ((x - c.X) * (x - c.X) + (z - c.Z) * (z - c.Z) < all * all || CamY - RobustFloor < GroundCollision.SolidTop(f.Map, x, z)) continue;
                    if (!Hit(f, x, CamY, z, LensClear) && (f.Stone == null || !f.Stone.Encloses(x, CamY, z))) to = b;
                }
            }
            _past += (to - _past) * (snap ? 1 : 1 - Math.Exp(-dt / StandTau));
            CamX -= ux * _past;
            CamZ -= uz * _past;
        }

        /// <summary>The lens goes to its new place over a few frames, seen from him and along his view, so that his own turning and running stay at once.</summary>
        void Glide(in GroundFollowInput f, double dt, bool snap, double ux, double uz)
        {
            double dx = CamX - f.SightX, dz = CamZ - f.SightZ, right = dz * ux - dx * uz, up = CamY - f.SightY, back = -(dx * ux + dz * uz);
            double r = right - _gr, u = up - _gu, b = back - _gb, far = Math.Sqrt(r * r + u * u + b * b), step = Math.Max(GlideFree, Math.Min(GlideSpeed * dt, GlideShare * far));
            if (!snap && dt > 0 && far > step)
            {
                double k = step / far;
                right = _gr + r * k;
                up = _gu + u * k;
                back = _gb + b * k;
                CamX = f.SightX - uz * right - ux * back;
                CamY = f.SightY + up;
                CamZ = f.SightZ + ux * right - uz * back;
            }
            _gr = right;
            _gu = up;
            _gb = back;
        }

        /// <summary>
        /// rough-spots pass 2 (item 1: hill walk 26 camera-distance reversals a minute, fights up to 53): the distance from
        /// the lens to the fighter himself is governed with hysteresis. The look-ahead lead, the pivot spring's lag, a
        /// knockback and the framing's look point all move the pivot against the fighter, and each of those used to pump the
        /// lens toward him and away again. Now the lens stays within GovBand of a held distance (moved along its own line
        /// to the fighter, so he keeps his place on screen and the rotation is untouched). The held distance moves only when
        /// the free lens has been more than GovDrift away from it for a while: out after GovOutHold (GovFitHold, and no
        /// drift margin, when the two-shot fit or the framing asked for more boom; never within GovCutRelease s of a wall
        /// cut), in after GovInHold, both slowly. A wall or prop that cuts the boom still pulls it in at once.
        /// </summary>
        public const double GovBand = 0.1, GovDrift = 0.4, GovOutHold = 1.5, GovFitHold = 0.1, GovOutTau = 0.9, GovFitTau = 0.3,
            GovInHold = 2.5, GovInTau = 2.2, GovCutRelease = 3.0;
        /// <summary>Tests and diagnostics: the governor off gives the old lens exactly.</summary>
        public static bool GovernorOn = true;
        double _gov = -1, _govOut, _govIn, _govWant, _govFitFor, _govDist, _govSinceCut = 99;
        int _govMove;   // +1 easing out, -1 easing in, 0 holding
        /// <summary>The held lens-to-fighter distance (u; negative before the first frame).</summary>
        public double HeldDistance => _gov;

        void Govern(in GroundFollowInput f, double dt, bool snap, double want)
        {
            double vx = CamX - f.SightX, vy = CamY - f.SightY, vz = CamZ - f.SightZ;
            double d = Math.Sqrt(vx * vx + vy * vy + vz * vz);
            bool fitGrew = want > _govWant + 0.05;
            _govFitFor = fitGrew ? 0.5 : Math.Max(0, _govFitFor - dt);   // the fit asked for more boom within the last 0.5 s
            _govWant = want;
            double lastDist = _govDist;
            _govDist = Dist;
            if (!GovernorOn || snap || dt <= 0 || _gov < 0 || d < 1e-3) { _gov = d; _govOut = _govIn = 0; _govMove = 0; _govSinceCut = 99; return; }
            // a wall or prop pulled the boom in this frame, or holds it at its limit (a slow release is not a cut)
            bool cut = Dist < lastDist - 0.01 || (Allowed < want - 0.05 && Dist >= Allowed - 0.01);
            _govSinceCut = cut ? 0 : _govSinceCut + dt;
            bool fit = _govFitFor > 0;
            if (cut && d < _gov) { _gov = d; _govIn = _govOut = 0; _govMove = 0; }
            else if (d > _gov + (fit || _govMove > 0 ? GovBand : GovDrift))
            {
                _govIn = 0;
                _govOut += dt;
                double hold = fit ? GovFitHold : Math.Max(GovOutHold, GovCutRelease - _govSinceCut);
                if (_govOut >= hold || _govMove > 0) { _govMove = 1; _gov += (d - GovBand - _gov) * (1 - Math.Exp(-dt / (fit ? GovFitTau : GovOutTau))); }
            }
            else if (d < _gov - (_govMove < 0 ? GovBand : GovDrift))
            {
                _govOut = 0;
                _govIn += dt;
                if (_govIn >= GovInHold || _govMove < 0) { _govMove = -1; _gov += (d + GovBand - _gov) * (1 - Math.Exp(-dt / GovInTau)); }
            }
            else { _govOut = _govIn = 0; _govMove = 0; }
            _gov = Math.Max(RobustNear, _gov);
            double held = Clamp(d, _gov - GovBand, _gov + GovBand);
            if (Math.Abs(held - d) < 1e-4) return;
            double k = held / d;
            double nx = f.SightX + vx * k, ny = f.SightY + vy * k, nz = f.SightZ + vz * k;
            double nfloor = Ground(f.Map, nx, nz);
            CamX = nx;
            CamY = Math.Max(ny, nfloor + RobustFloor);
            CamZ = nz;
        }

        /// <summary>Over-the-head fallback height above the pivot (u).</summary>
        public const double HeadLift = 1.1;
        /// <summary>True when this frame used the over-the-head fallback (tests).</summary>
        public bool OverHead { get; private set; }

        static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;
    }

    /// <summary>
    /// The auto-director (pure): picks an interesting body to follow and cuts to it with a minimum shot length. Scores:
    /// the hatched Kaiju; fighters in a duel (an enemy within 3 u); a crowd (bodies within 6 u); on or near the hill;
    /// carrying cargo or meat. A cut needs the current shot to be MinShot old and the best to beat the current by
    /// SwitchMargin (or the current target to be gone); after MaxShot the best different target is taken.
    /// </summary>
    public sealed class GroundDirector
    {
        public const int KaijuTarget = -2;
        public const double MinShot = 4.0, MaxShot = 11.0, SwitchMargin = 1.3;
        public const double DuelRange = 3.0, CrowdRange = 6.0;

        public int Current { get; private set; } = -1;
        public double ShotAge { get; private set; }
        public int Cuts { get; private set; }

        public void Reset()
        {
            Current = -1;
            ShotAge = 0;
            Cuts = 0;
        }

        /// <summary>True when the target (an actor id or KaijuTarget) exists and can be filmed.</summary>
        public static bool Valid(World w, int id)
        {
            if (w == null) return false;
            if (id == KaijuTarget) return w.Kaiju != null && w.Match.Hatched && w.Kaiju.State != KaijuState.Egg;
            return id >= 0 && id < w.ActorCount && w.Actors[id].Alive;
        }

        /// <summary>How interesting a target is right now (0 = nothing happening, below 0 = invalid).</summary>
        public static double Score(World w, int id)
        {
            if (!Valid(w, id)) return -1;
            if (id == KaijuTarget) return 6.0;
            double x = w.X[id], z = w.Z[id];
            TeamId team = w.Actors[id].Team;
            double s = 0.1;
            double nearestEnemy = double.MaxValue;
            int crowd = 0;
            for (int j = 0; j < w.ActorCount; j++)
            {
                if (j == id || !w.Actors[j].Alive) continue;
                double dx = w.X[j] - x, dz = w.Z[j] - z, d2 = dx * dx + dz * dz;
                if (d2 <= CrowdRange * CrowdRange) crowd++;
                if (w.Actors[j].Team != team && d2 < nearestEnemy) nearestEnemy = d2;
            }
            if (nearestEnemy <= DuelRange * DuelRange) s += 3.0;
            s += Math.Min(3.0, crowd * 0.4);
            HillDef hill = w.Map != null ? w.Map.Hill : null;
            if (hill != null)
            {
                double hx = x - hill.X, hz = z - hill.Z;
                if (hx * hx + hz * hz <= (hill.R + 2) * (hill.R + 2)) s += 2.0;
            }
            Actor a = w.Actors[id];
            if (a.Carry != CarryKind.None || a.CarryMeat > 0) s += 1.5;
            if (w.Match.Hatched && w.Kaiju != null && w.Kaiju.State != KaijuState.Egg)
            {
                double kx = x - w.Kaiju.X, kz = z - w.Kaiju.Z;
                if (kx * kx + kz * kz < 64) s += 1.0;
            }
            return s;
        }

        /// <summary>One frame; true when this frame is a cut (Current changed).</summary>
        public bool Step(World w, double dt)
        {
            if (w == null) return false;
            ShotAge += dt > 0 ? dt : 0;
            int best = -1;
            double bestScore = 0;
            int bestOther = -1;
            double bestOtherScore = 0;
            for (int id = KaijuTarget; id < w.ActorCount; id++)
            {
                if (id == -1) continue;
                double s = Score(w, id);
                if (s <= 0) continue;
                if (s > bestScore) { bestScore = s; best = id; }
                if (id != Current && s > bestOtherScore) { bestOtherScore = s; bestOther = id; }
            }
            if (best < 0) return false;
            bool currentValid = Valid(w, Current);
            int pick = Current;
            if (!currentValid) pick = best;
            else if (ShotAge >= MaxShot && bestOther >= 0) pick = bestOther;
            else if (ShotAge >= MinShot && best != Current && bestScore > Score(w, Current) * SwitchMargin) pick = best;
            if (pick == Current) return false;
            Current = pick;
            ShotAge = 0;
            Cuts++;
            return true;
        }

        /// <summary>Follow this target from now (a manual pick); the shot clock restarts.</summary>
        public void Force(int id)
        {
            Current = id;
            ShotAge = 0;
        }
    }
}
