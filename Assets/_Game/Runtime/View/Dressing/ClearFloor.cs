using System;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// World finish: nothing taller than a fighter stands between the match camera and floor a fighter can use. Measured from
    /// the camera's own side (Unity yaw 225) and its flattest pitch (38). Three things were in the way because of where or how
    /// big they are, and are put right here: the hill's two giant stones, the arch over the egg, and crystals beside a path or a
    /// bridge. Trees, posts and towers keep their place and fade instead (<see cref="SceneryFade"/>). Pictures only: every place
    /// the plan chose stays, no cell, wall or height of the match changes.
    /// </summary>
    public static class ClearFloor
    {
        /// <summary>The flattest the match camera gets (degrees).</summary>
        public const double LowPitch = 38;
        /// <summary>The hill's giant stones: this much of their size, about their own feet on the wall. Full size one hid 28 floor cells
        /// and the other 14; now 7 between them, and there they fade.</summary>
        public const float StoneSize = 0.4f;
        /// <summary>A fighter's chest above the floor (u): the part that must stay in sight.</summary>
        public const double Chest = 1.0;
        /// <summary>A crystal is never cut below this share of its size.</summary>
        public const double SmallestCrystal = 0.45;

        public const string StoneLeft = "cm_hill_horn_l", StoneRight = "cm_hill_horn_r", Arch = "cm_shrine_core", HillBanner = "cm_gate_post_ring", StartPad = "cm_respawn_pad";
        // The middle of each stone's foot in its own model (they stand on top of the hill's wall).
        static readonly Vector3 FootLeft = new Vector3(5.93f, 2.25f, -8.71f), FootRight = new Vector3(-5.93f, 2.25f, -8.71f);

        public static void Apply(WorldPlan plan, MapDef map, bool turned)
        {
            for (int i = 0; i < plan.Placements.Count; i++)
            {
                WorldPlacement p = plan.Placements[i];
                if (p.Piece == StoneLeft || p.Piece == StoneRight)
                {
                    // They belong on the far side of the ring: the half turn had carried them round to the near one.
                    if (turned) p.Matrix = WorldDresser.HalfTurn(p.Matrix);
                    p.Matrix *= About(p.Piece == StoneLeft ? FootLeft : FootRight, StoneSize);
                }
                else if (p.Piece == Arch) p.Matrix = QuarterTurn(p.Matrix);
                else if (p.Piece == StartPad) p.Matrix *= Matrix4x4.Rotate(Quaternion.Euler(0f, 45f, 0f));   // its cross stands upright on the screen, not as an X
                else if (p.Piece == HillBanner)
                {
                    if (CrestFacesCamera(p.Matrix)) continue;
                    p.Matrix *= Matrix4x4.Scale(new Vector3(-1f, 1f, -1f));   // half a turn about its own post
                }
                else if (p.Cat == "crystal" && SceneryLodTable.Rows.TryGetValue(p.Piece, out SceneryLodRow row))
                {
                    float s = (float)CrystalSize(map, p.SimX, p.SimZ, p.Y, row.Height);
                    if (s >= 1f) continue;
                    p.Matrix *= Matrix4x4.Scale(new Vector3(s, s, s));
                }
                else continue;
                plan.Placements[i] = p;
            }
        }

        /// <summary>True when the crest of a banner of the hill or the shrine (it hangs on the -z side of its post) looks towards the match camera. The half
        /// turn of the kit had left them all looking away.</summary>
        public static bool CrestFacesCamera(Matrix4x4 m)
        {
            double yaw = WorldDresser.MatchCameraYaw * Math.PI / 180.0;
            return m.m02 * Math.Sin(yaw) + m.m22 * Math.Cos(yaw) > 0.0;
        }

        /// <summary>Scaled about a point of the model.</summary>
        static Matrix4x4 About(Vector3 at, float s)
        {
            Matrix4x4 m = Matrix4x4.Scale(new Vector3(s, s, s));
            m.m03 = at.x * (1f - s); m.m13 = at.y * (1f - s); m.m23 = at.z * (1f - s);
            return m;
        }

        /// <summary>m x a quarter turn about the model's own up axis (exact). The shrine's foot is a square, so it still covers the
        /// same cells; its arch runs from corner to corner and now stands across the picture with the egg inside it.</summary>
        public static Matrix4x4 QuarterTurn(Matrix4x4 m)
        {
            Vector4 x = m.GetColumn(0), z = m.GetColumn(2);
            m.SetColumn(0, new Vector4(-z.x, -z.y, -z.z, -z.w));
            m.SetColumn(2, x);
            return m;
        }

        /// <summary>How big (share of full size) a crystal of this height may be so the chest of a fighter behind it stays in sight.</summary>
        public static double CrystalSize(MapDef map, double x, double z, double y, double height)
        {
            double yaw = WorldDresser.MatchCameraYaw * Math.PI / 180, slope = Math.Tan(LowPitch * Math.PI / 180);
            double ax = Math.Sin(yaw), az = -Math.Cos(yaw);   // away from the camera, sim space
            double size = 1;
            for (double d = 0.5; d * slope < height; d += 0.25)
            for (int side = -1; side <= 1; side++)
            {
                double px = x + ax * d - az * side * 0.6, pz = z + az * d + ax * side * 0.6;
                if (!Usable(map, px, pz)) continue;
                double room = GroundHeight.IslandHeightAt(map, px, pz) - y + Chest + d * slope;
                size = Math.Min(size, room / height);
            }
            return Math.Max(SmallestCrystal, size);
        }

        /// <summary>Floor or bridge a fighter can stand on.</summary>
        public static bool Usable(MapDef map, double x, double z)
        {
            int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z);
            if (cx < 0 || cz < 0 || cx >= map.Width || cz >= map.Height) return false;
            byte t = map.Cells[cz * map.Width + cx];
            return t == Cell.Floor || t == Cell.Bridge || t == Cell.BreakableDestroyed;
        }
    }
}
