using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Interact;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// Who stands at the egg sees what comes: a mark over the enemy who brings it food, and once the words what to do about it. It waits for the owners' yes:
    /// <see cref="Default"/> = true. The words do not say that a blow stops the feeding, because it does not: it only starts the 0.4 s of it again, and who holds the key has
    /// fed long before the next blow (GuardNestTests). Knocked out he drops all of it where he stands, and that is what they say. View only; nobody is marked whom the fog hides.
    /// </summary>
    public static class GuardNest
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;

        static bool? _on;
        public static bool On => _on ?? (_on = Default || FilmLooks.Asked(FilmLooks.Nest)).Value;
        /// <summary>Tests and pictures.</summary>
        public static void Set(bool on) => _on = on;

        /// <summary>He is marked from this far off the egg (u) until this far; and the one who guards it is as near himself.</summary>
        public const double Comes = 18, Goes = 21;
        /// <summary>So near the egg he may walk round it: he is still on his way to it.</summary>
        public const double AtTheEgg = 6;
        /// <summary>The words are read after this long, and then never said again.</summary>
        public const float ReadFor = 3f;

        static readonly string[] Words = { "Knock out the Azure fighter carrying biomass", "Knock out the Crimson fighter carrying biomass" };
        public static string Line(TeamId theirs) => Words[theirs == TeamId.Azure ? 0 : 1];

        static double ToEgg(World w, int i)
        {
            double dx = w.X[i] - w.Map.Shrine.X, dz = w.Z[i] - w.Map.Shrine.Z;
            return System.Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Fighter i is an enemy of mine, seen, with food for an egg that still takes it, no further from it than far. Pure.</summary>
        public static bool Brings(World w, int me, int i, double far)
        {
            if (i < 0 || i >= w.ActorCount || i == me || w.Match.Hatched || w.Match.BerserkLocked || w.Kaiju.State != KaijuState.Egg) return false;
            Actor a = w.Actors[i];
            return a.Alive && a.Team != w.Actors[me].Team && a.Carry == CarryKind.Biomass && a.CarryAmount > 0 && !DemoHooks.Benched(w, i) && ToEgg(w, i) <= far && MapRules.Visible(w, i, me);
        }

        /// <summary>Whom to mark: one at a time, the one nearest the egg of those who come nearer to it. Pure; looks at the match, changes nothing.</summary>
        public sealed class Watch
        {
            /// <summary>How often it looks where they are going, and how far somebody has to have come (u).</summary>
            const double Every = 0.4, Step_ = 0.3;
            WatchGap _gap;
            double[] _far = new double[0];
            sbyte[] _way = new sbyte[0];
            double _next;
            bool _here;

            public int Foe { get; private set; } = -1;

            public int Step(World w, int me)
            {
                if (_gap.Lost(w) || _far.Length != w.ActorCount)
                {
                    if (_far.Length != w.ActorCount) { _far = new double[w.ActorCount]; _way = new sbyte[w.ActorCount]; }
                    for (int i = 0; i < _far.Length; i++) { _far[i] = ToEgg(w, i); _way[i] = 0; }
                    _next = w.Match.Time + Every;
                    _here = false;
                    Foe = -1;
                }
                if (w.Match.Time >= _next)
                {
                    _next = w.Match.Time + Every;
                    for (int i = 0; i < _far.Length; i++)
                    {
                        double d = ToEgg(w, i);
                        _way[i] = (sbyte)(d < _far[i] - Step_ ? 1 : d > _far[i] + Step_ ? -1 : 0);
                        _far[i] = d;
                    }
                }
                _here = me >= 0 && me < w.ActorCount && w.Actors[me].Alive && ToEgg(w, me) <= (_here ? Goes : Comes);
                if (!_here) return Foe = -1;
                if (Foe >= 0 && Brings(w, me, Foe, Goes) && (_way[Foe] >= 0 || ToEgg(w, Foe) <= AtTheEgg)) return Foe;
                Foe = -1;
                double best = double.PositiveInfinity;
                for (int i = 0; i < w.ActorCount; i++)
                {
                    if (!Brings(w, me, i, Comes)) continue;
                    double d = ToEgg(w, i);
                    if (d < best && (_way[i] > 0 || d <= AtTheEgg)) { best = d; Foe = i; }
                }
                return Foe;
            }
        }

        /// <summary>The words, once for each player: while somebody is marked and he can do it. Pure.</summary>
        public sealed class Lesson
        {
            float _read;
            public void Forget() => _read = 0f;
            public string Step(HudState s, int foe, string line, bool open, float dt)
            {
                if (!open || foe < 0 || _read >= ReadFor || !s.HasPlayer || !s.Alive || s.Ended || s.LowHealth || s.CarryAmount > 0 || s.KaijuNear || s.Wins) return line;
                _read += dt;
                return Line(s.Team == TeamId.Azure ? TeamId.Crimson : TeamId.Azure);
            }
        }

        // ---------------------------------------------------------------- the one on the screen

        static readonly Watch Mine = new Watch();
        static readonly Lesson Told = new Lesson();

        /// <summary>Whom the screen marks now, -1 nobody.</summary>
        public static int Marked { get; private set; } = -1;

        /// <summary>The next player has not read it.</summary>
        internal static void NewPlayer() => Told.Forget();

        internal static string Speak(World w, HudState s, string line, bool quiet, float dt)
        {
            Marked = On && !quiet && s.HasPlayer && DemoHooks.On(w) ? Mine.Step(w, LocalSeat.Actor) : -1;
            return Marked < 0 ? line : Told.Step(s, Marked, line, GameSettings.GuideOn && !FirstMinutes.On && DemoMessages.Text == null && !DemoGuide.Quiet, dt);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests()
        {
            _on = null;
            Marked = -1;
            Told.Forget();
        }
    }

    /// <summary>The mark: the picture of the food in a ring of his team's colour, its tip toward his head, over his bar and his name. No word.</summary>
    public sealed class NestMark
    {
        const float Disc = 52f, Tip = 12f, Air = 6f;
        readonly RectTransform _rt;
        readonly VectorShape _ring, _tip;
        readonly HudIcon _food;
        int _team = -1;

        public bool Shown => _rt.gameObject.activeSelf;
        public RectTransform Rt => _rt;

        public NestMark(RectTransform world)
        {
            _rt = MenuUi.Rt(world, "Brings Food");
            _rt.anchorMin = _rt.anchorMax = Vector2.zero;
            _rt.pivot = new Vector2(0f, 1f);
            _rt.sizeDelta = Vector2.zero;
            _rt.gameObject.AddComponent<Canvas>();   // it follows him every frame: moving it draws nothing again
            _tip = DemoHudUi.Shape(_rt, "Tip", ShapeKind.TriangleDown, -9f, -Tip - 2f, 18f, Tip + 2f, DemoHudLook.Cream, 0f, 2.5f);
            _ring = DemoHudUi.Shape(_rt, "Ring", ShapeKind.Circle, -Disc * 0.5f, -Tip - Disc, Disc, Disc, CMTokens.WithAlpha(DemoHudLook.Tray, 0.85f), -1f, 4f);
            _ring.RimPx = 3.5f;
            _food = HudIcon.Make(_ring.transform, "Food", 8f, 8f, Disc - 16f, Disc - 16f);
            _rt.gameObject.SetActive(false);
        }

        public void Show(World w, int foe, Canvas canvas, double alpha)
        {
            UnityEngine.Camera cam = canvas.worldCamera;
            Vector2 px = default;
            bool on = foe >= 0 && foe < w.ActorCount && cam != null && PxProject.Screen(cam, PxProject.Actor(w, foe, alpha, HealthBars.Lift), 0f, out px);
            float fit = Mathf.Max(1e-4f, canvas.scaleFactor);
            if (on)
            {
                px /= fit;
                px.y = DamageNumbers.DemoTopOf(w, foe, px.y) + Air;
                on = !HudKeepOut.Covers(new Rect((px.x - Disc * 0.5f) * fit, px.y * fit, Disc * fit, (Disc + Tip) * fit));   // never over a box: then his ring and his load have to do
            }
            DemoHudUi.Show(_rt, on);
            if (!on) return;
            _rt.anchoredPosition = px;
            _food.Set(UiIcons.Biomass, UiIcons.TierFor(canvas.scaleFactor));
            int team = (int)w.Actors[foe].Team;
            if (team == _team) return;
            _team = team;
            _ring.SetRim(CMTokens.Team((TeamId)team));
            _tip.SetFill(CMTokens.Team((TeamId)team));
        }
    }
}
