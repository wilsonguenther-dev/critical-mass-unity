using System;
using CriticalMass.Runtime.View.Dressing;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>The grown kaiju strikes, so it is never gone from the third-person picture. It was: a player lost his life to something that was not drawn.</summary>
    public sealed class SolidKaijuTests
    {
        // a fight's lens (sim x, height, sim z), 5.2 u behind him and 6.3 up; he stands at 0, 0
        const double Lx = -5.2, Ly = 6.3, H = 5.0;
        static readonly Vector3 Lens = new Vector3(-5.2f, 6.3f, 0f), Him = new Vector3(0f, GrownWindow.MiddleUp, 0f);

        static bool Covers(double x, double z, double at) => BodyGhost.Covers(BodyGhost.Hatched, Lx, Ly, 0, 0, 0, 0, x, 0, z, Math.Cos(at), Math.Sin(at), H, false);

        /// <summary>How much of it is drawn: the mean over its chest, head, arms, hips and tail where they face the lens, as the shader has it.</summary>
        static float Drawn(double x, double z, double at, float open, bool ours, out float least)
        {
            (double Fwd, double Side, double R, double Top)[] parts = { (.06, 0, .36, .84), (.33, 0, .15, .82), (.06, .38, .16, .72), (.06, -.38, .16, .72), (-.22, 0, .24, .71), (-.38, 0, .16, .58) };
            float sum = 0f, n = 0f;
            least = 1f;
            foreach (var p in parts)
                for (double a = 0; a < 6.28; a += 0.3) for (double up = 0.1; up < p.Top; up += 0.08)
                {
                    double cx = x + (Math.Cos(at) * p.Fwd - Math.Sin(at) * p.Side) * H, cz = z + (Math.Sin(at) * p.Fwd + Math.Cos(at) * p.Side) * H;
                    var q = new Vector3((float)(cx + Math.Cos(a) * p.R * H), (float)(up * H), (float)(cz + Math.Sin(a) * p.R * H));
                    Vector3 way = q - Lens;
                    if (way.x * Math.Cos(a) + way.z * Math.Sin(a) > 0 || way.magnitude < GrownWindow.LensThere) continue;   // its far side, or right at the lens
                    float left = GrownWindow.Left(q, Lens, Him, GrownWindow.Radius * open, GrownWindow.Rest(ours, open)), size = 1f / way.sqrMagnitude;
                    sum += left * size;
                    n += size;
                    least = Mathf.Min(least, left);
                }
            return n > 0 ? sum / n : 1f;
        }

        static float Open(bool hides, bool ours, bool striking, float seconds = 1f, float from = 0f)
        {
            float open = from, held = 0f;
            for (float t = 0; t < seconds; t += 1f / 60f) open = BodyGhost.Opens(open, ref held, hides, ours, striking, 1f / 60f, false);
            return open;
        }

        /// <summary>Anywhere within 8 m in front of the camera, whichever way it looks, an enemy's is there, and our own never goes.</summary>
        [Test]
        public void AGrownKaijuBeforeTheCameraIsDrawn()
        {
            int covered = 0;
            for (double far = 1; far <= 8; far += 0.5) for (double z = -2.5; z <= 2.5; z += 0.5) for (double at = 0; at < 6.28; at += Math.PI / 4)
            {
                double x = Lx + far;
                if (!Covers(x, z, at)) continue;
                covered++;
                foreach (bool ours in new[] { false, true })
                {
                    float drawn = Drawn(x, z, at, Open(true, ours, false), ours, out _);
                    Assert.Greater(drawn, ours ? 0.4f : 0.7f, $"{(ours ? "ours" : "an enemy's")} {far} u before the lens, {z} beside, looking {at * 57.3:0}");
                }
            }
            Assert.Greater(covered, 100);
        }

        /// <summary>Solid in the first frame of a wind-up, however far its window was open, until the blow is over; then the window opens again.</summary>
        [Test]
        public void AnEnemysIsSolidInItsBlow()
        {
            float held = 0f, open = BodyGhost.Opens(1f, ref held, true, false, true, 1f / 60f, false);
            Assert.AreEqual(0f, open, "the first frame");
            Drawn(-2, 0, 0, open, false, out float least);
            Assert.AreEqual(1f, least, 1e-4, "all of it");
            Assert.AreEqual(1f, Open(true, false, false), "after it");
            Assert.AreEqual(1f, Open(true, true, true), "our own hurts nobody here");
            int until = -1;
            Assert.IsFalse(BodyGhost.Striking(false, 100, 18, ref until));
            Assert.IsTrue(BodyGhost.Striking(true, 101, 18, ref until));
            Assert.IsTrue(BodyGhost.Striking(false, 110, 18, ref until) && BodyGhost.Striking(false, 119, 18, ref until), "the arm is still on its way down");
            Assert.IsFalse(BodyGhost.Striking(false, 120, 18, ref until));
            Assert.IsTrue(BodyGhost.Striking(true, 5000, 18, ref until));
            Assert.IsFalse(BodyGhost.Striking(false, 3, 18, ref until), "a new match");
        }

        /// <summary>The window shows him from his shoulders to his knees, and nothing behind him opens.</summary>
        [Test]
        public void TheWindowShowsHim()
        {
            float at(float up, float side, float way) => GrownWindow.Left(Vector3.Lerp(Lens, new Vector3(0, up, side), way), Lens, Him, GrownWindow.Radius, 0f);
            foreach (float way in new[] { 0.3f, 0.5f, 0.9f })
                foreach (float up in new[] { 0.4f, 1f, 1.7f }) foreach (float side in new[] { -0.4f, 0f, 0.4f })
                    Assert.Less(at(up, side, way), 0.3f, $"{up} {side} {way}");
            Assert.AreEqual(1f, at(1f, 1.4f, 0.5f), 1e-4, "beside him it is there");
            Assert.AreEqual(1f, at(1f, 0f, 1.2f), 1e-4, "behind him too");
            Assert.IsTrue(BodyGhost.LensInIt(BodyGhost.Hatched, 0, 2, 0, 1.5, 0, 0, 1, 0, H) && !BodyGhost.LensInIt(BodyGhost.Hatched, 0, 2, 0, 5, 0, 0, 1, 0, H));
        }
    }
}
