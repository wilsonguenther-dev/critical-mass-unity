using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>
    /// Where the Builder's pieces stand when the camera is behind him, and whether his hammer reaches them from there. That camera aims
    /// 2.5 to 22 units ahead (GroundCamera.AimPoint), which BuildConfig.Reach cuts to 3: so most walls stand out of his reach (all of them
    /// while only a square's middle counted), and with the middle counting a nearer place would not have helped everywhere. Hence the guide's "Step up to your wall".
    /// </summary>
    public sealed class WallPlaceTests
    {
        const int Directions = 72, Side = 10;   // every 5 degrees, from 100 spots inside one square
        static readonly string[] Pieces = { "short wall", "tall wall", "raised block" };

        World _w;
        int _x, _z;
        double _reach, _cosHalf, _body;

        /// <summary>The Builder alone in the middle of open, level ground. tall = his team may build tall walls, as with a hut of level 2.</summary>
        void Ground(int piece)
        {
            _w = DemoKit.Sandbox(7, ClassId.Builder, c => { if (piece == 1) c.Depth.Build.TierAtHutLevel = new[] { 1 }; });
            for (int j = 1; j < _w.ActorCount; j++) { _w.Actors[j].Alive = false; _w.X[j] = -50; }
            _w.Walls.Piece[0] = (byte)(piece == 2 ? BuildPiece.Block : BuildPiece.Wall);
            _w.Walls.Tall[0] = (byte)(piece == 1 ? 1 : 0);
            _w.Actors[0].StandUp = 0;
            _w.Tick = 1000;
            ClassConfig c0 = _w.Config.Class(ClassId.Builder);
            LightWeapon lw = LightWeapons.Of(_w, ClassId.Builder);
            _reach = lw != null ? lw.Range : c0.AttackRange;
            _cosHalf = Math.Cos((lw != null ? lw.ArcDeg : c0.AttackArcDeg) / 2 * Math.PI / 180);
            _body = c0.Radius;
            foreach (ResourceNode n in _w.Nodes) n.X = -50;
            if (_w.Depth?.Sources != null) foreach (SourceNode n in _w.Depth.Sources) if (n != null) n.X = -50;
            for (int i = 0; i < _w.Map.Cells.Length; i++) { _w.Map.Cells[i] = Cell.Floor; _w.Map.Lift[i] = 0; }
            _w.GridVersion++;
            for (_z = 8; _z < _w.Map.Height - 8; _z++)
                for (_x = 8; _x < _w.Map.Width - 8; _x++)
                {
                    bool open = true;
                    for (int b = -6; b <= 6 && open; b++) for (int a = -6; a <= 6 && open; a++) open = BuilderWalls.CellRefusal(_w, _x + a, _z + b) == 0 && TerrainHeight.LiftAt(_w.Map, _x + a, _z + b) == 0;
                    if (open) return;
                }
            Assert.Fail("no open ground");
        }

        /// <summary>The distance to the nearest square of a piece that he would strike, aiming as he built; infinity = none.</summary>
        double Struck(double px, double pz, double ux, double uz, int cx, int cz, int dx, int dz, int len, bool toItsFace)
        {
            double best = double.PositiveInfinity;
            for (int k = -(len / 2); k < len - len / 2; k++)
            {
                double x = cx + k * dx + 0.5, z = cz + k * dz + 0.5;
                if (toItsFace) { x = Math.Max(x - 0.5, Math.Min(x + 0.5, px)); z = Math.Max(z - 0.5, Math.Min(z + 0.5, pz)); }
                double ex = x - px, ez = z - pz, d = Math.Sqrt(ex * ex + ez * ez);
                if (d <= _reach && (ex * ux + ez * uz) / d >= _cosHalf - 1e-9) best = Math.Min(best, d);
            }
            return best;
        }

        /// <summary>The nearest square's centre, whatever he can strike.</summary>
        static double Nearest(double px, double pz, int cx, int cz, int dx, int dz, int len)
        {
            double best = double.PositiveInfinity;
            for (int k = -(len / 2); k < len - len / 2; k++) best = Math.Min(best, Math.Sqrt(Math.Pow(cx + k * dx + 0.5 - px, 2) + Math.Pow(cz + k * dz + 0.5 - pz, 2)));
            return best;
        }

        /// <summary>True when no square of the piece touches his body: nearer than this it would push him.</summary>
        bool ClearOfHim(double px, double pz, int cx, int cz, int dx, int dz, int len)
        {
            for (int k = -(len / 2); k < len - len / 2; k++)
            {
                double x = cx + k * dx, z = cz + k * dz, ex = Math.Max(x, Math.Min(x + 1, px)) - px, ez = Math.Max(z, Math.Min(z + 1, pz)) - pz;
                if (ex * ex + ez * ez < _body * _body) return false;
            }
            return true;
        }

        void Everywhere(Action<double, double, double, double> look)
        {
            for (int i = 0; i < Side * Side; i++)
                for (int d = 0; d < Directions; d++)
                {
                    double a = d * 2 * Math.PI / Directions, px = _x + (i % Side + 0.5) / Side, pz = _z + (i / Side + 0.5) / Side;
                    _w.X[0] = _w.PrevX[0] = px; _w.Z[0] = _w.PrevZ[0] = pz;
                    look(px, pz, Math.Cos(a), Math.Sin(a));
                }
        }

        [Test]
        public void FromBehindHimNoPlaceIsNearEnoughEverywhereSoTheLineSendsHimThere([Values(0, 1, 2)] int piece)
        {
            Ground(piece);
            int all = 0, built = 0, now = 0, face = 0, touched = 0;
            double near = double.PositiveInfinity, far = 0, sum = 0;
            Everywhere((px, pz, ux, uz) =>
            {
                all++;
                _w.HasAim[0] = 1; _w.Inputs[0].AimX = px + 9 * ux; _w.Inputs[0].AimZ = pz + 9 * uz;
                Assert.IsTrue(BuilderWalls.Ghost(_w, 0, out int cx, out int cz, out int dx, out int dz, out int len, out bool tall, out bool ok));
                Assert.AreEqual(piece == 1, tall);
                if (!ok) return;
                built++;
                double d = Nearest(px, pz, cx, cz, dx, dz, len);
                near = Math.Min(near, d); far = Math.Max(far, d); sum += d;
                if (!double.IsInfinity(Struck(px, pz, ux, uz, cx, cz, dx, dz, len, false))) now++;
                for (int k = -(len / 2); k < len - len / 2; k++)
                    if (DemoHooks.Touches(_w, px, pz, ux, uz, _reach, _cosHalf, cx + k * dx, cz + k * dz, 0, out _)) { touched++; break; }
            });
            Console.WriteLine($"[wall place] {Pieces[piece]}, {all} spots and directions: as it is {built} go up, their nearest square {near:F2} to {far:F2} u away (mean {sum / built:F2}), hammer {_reach:F2} u: {100.0 * now / all:F1} % struck without a step if its middle counted, {100.0 * touched / all:F1} % where its face does (TouchFaces)");
            Assert.AreEqual(all, built);
            Assert.AreEqual(0, now);
            Assert.Less(touched, 0.5 * all, "if this changes, the line may too");

            // a shorter arm, with today's gap to every body
            double was = _w.Config.Depth.Build.Reach;
            int bestStruck = 0;
            string line = "";
            foreach (double arm in new[] { 2.5, 2.0, 1.8, 1.6, 1.5, 1.4 })
            {
                _w.Config.Depth.Build.Reach = arm;
                int up = 0, struck = 0;
                Everywhere((px, pz, ux, uz) =>
                {
                    _w.Inputs[0].AimX = px + 9 * ux; _w.Inputs[0].AimZ = pz + 9 * uz;
                    BuilderWalls.Ghost(_w, 0, out int cx, out int cz, out int dx, out int dz, out int len, out _, out bool ok);
                    if (!ok) return;
                    up++;
                    if (!double.IsInfinity(Struck(px, pz, ux, uz, cx, cz, dx, dz, len, false))) struck++;
                });
                line += $"  {arm:F1} u: {100.0 * up / all:F0} % go up, {100.0 * struck / all:F0} % struck;";
                bestStruck = Math.Max(bestStruck, struck);
            }
            _w.Config.Depth.Build.Reach = was;
            Console.WriteLine($"[wall place] {Pieces[piece]}, built nearer, same gap to bodies:{line}");
            Assert.Less(bestStruck, all);

            // the best there can be: any square of the grid whose piece does not touch his body
            int any = 0;
            int cells = piece == 2 ? 1 : 3;
            Everywhere((px, pz, ux, uz) =>
            {
                bool wallAlongZ = Math.Abs(ux) >= Math.Abs(uz), one = false, two = false;
                for (int cz = _z - 3; cz <= _z + 3; cz++)
                    for (int cx = _x - 3; cx <= _x + 3; cx++)
                    {
                        int dx = wallAlongZ ? 0 : 1, dz = wallAlongZ ? 1 : 0;
                        if (!ClearOfHim(px, pz, cx, cz, dx, dz, cells)) continue;
                        one |= !double.IsInfinity(Struck(px, pz, ux, uz, cx, cz, dx, dz, cells, false));
                        two |= !double.IsInfinity(Struck(px, pz, ux, uz, cx, cz, dx, dz, cells, true));
                    }
                if (one) any++;
                if (two) face++;
            });
            Console.WriteLine($"[wall place] {Pieces[piece]}, touching him almost: a square he can strike exists in {100.0 * any / all:F1} %; if a blow counted to the wall's face instead of its middle {100.0 * face / all:F1} %");
            Assert.Less(any, all, "so nearer, with the middle counting, could not keep the promise everywhere");
        }

        /// <summary>And what the line promises is true: whichever way he built, he walks at it, is stopped by it or stands before it, and his
        /// swing strikes it.</summary>
        [Test]
        public void HeStepsUpToItAndHisSwingLands([Values(0, 1, 2)] int piece)
        {
            double most = 0; int atOnce = 0;
            for (int d = 0; d < 16; d++)
            {
                Ground(piece);
                double a = d * Math.PI / 8, ux = Math.Cos(a), uz = Math.Sin(a), px = _x + 0.3, pz = _z + 0.6;
                _w.X[0] = _w.PrevX[0] = px; _w.Z[0] = _w.PrevZ[0] = pz;
                InputFrame Look(bool go = false, bool swing = false)
                {
                    InputFrame f = DemoKit.Still();
                    f.AimX = _w.X[0] + 9 * ux; f.AimZ = _w.Z[0] + 9 * uz;
                    if (go) { f.MoveX = ux; f.MoveZ = uz; }
                    f.Attack = swing;
                    return f;
                }
                bool Lands()
                {
                    int from = _w.EventHead;
                    DemoKit.Run(_w, 2, Look(swing: true));
                    DemoKit.Run(_w, 40, Look());
                    for (int e = from; e < _w.EventHead; e++)
                    {
                        SimEvent x = _w.Events[e % World.EventCapacity];
                        if (x.Type == SimEventType.StructureHit && x.A == 0 && x.Value > 0) return true;
                    }
                    return false;
                }
                Assert.AreEqual(BuilderWalls.Built, BuilderWalls.Build(_w, 0, px + 9 * ux, pz + 9 * uz));
                if (Lands()) { atOnce++; continue; }
                int steps = 0;
                for (; steps < 20 && !Lands(); steps++) DemoKit.Run(_w, 3, Look(go: true));
                Assert.Less(steps, 20, "direction " + d);
                most = Math.Max(most, Math.Sqrt(Math.Pow(_w.X[0] - px, 2) + Math.Pow(_w.Z[0] - pz, 2)));
            }
            Console.WriteLine($"[wall place] {Pieces[piece]}: in 16 directions his swing lands at once in {atOnce}, and in the others after {most:F1} u at most");
        }
    }
}
