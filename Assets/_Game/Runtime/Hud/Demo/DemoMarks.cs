using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// Which marks stand on the edge of the sandbox match screen, and what each is called. The hill is always one of them; the
    /// egg, the kaiju and the young kaiju only while they matter; never more than Most, and never one without its name.
    /// </summary>
    public static class DemoMarks
    {
        public const int Most = 3;
        /// <summary>The egg's mark comes this long before it hatches; a grown and a young kaiju's within these metres.</summary>
        public const double HatchSoon = 20, KaijuMetres = 40, YoungMetres = 25;
        public const string Egg = "Egg", Kaiju = "Kaiju", Wild = "Wild kaiju", Pillar = "Pillar", Bush = "Biomass", CrackedWall = "Wall", Bridge = "Bridge", Here = "Here", Friend = "Teammate";

        /// <summary>Is the mark of the egg or the grown kaiju worth its place now? Pure.</summary>
        public static bool KaijuMatters(HudState s, GuideStep step, double metres)
        {
            if (s.NoKaiju) return false;
            if (!s.Hatched || s.Kaiju == KaijuState.Egg) return s.Carry != CarryKind.None || step == GuideStep.Feed || step == GuideStep.EggNews || s.UntilHatch <= HatchSoon;
            return metres <= KaijuMetres;
        }

        /// <summary>The young kaiju's: near, or being watched, and only where a place is left. Pure.</summary>
        public static bool YoungMatters(double metres, bool watched, int placed) => watched || (metres <= YoungMetres && placed < Most);

        public static string KaijuName(HudState s) =>
            !s.Hatched || s.Kaiju == KaijuState.Egg ? Egg : s.Kaiju == KaijuState.Berserk ? Wild : Kaiju;

        /// <summary>What the mark of a class's goal points at.</summary>
        public static string GoalName(DemoAsk ask) => ask == DemoAsk.OpenTheHillWall ? CrackedWall : ask == DemoAsk.HealAFriend ? Friend : Bush;

        /// <summary>What the guide's mark points at.</summary>
        public static string GoalName(GuideStep step)
        {
            switch (step)
            {
                case GuideStep.Pillar: return Pillar;
                case GuideStep.Bush:
                case GuideStep.Gather: return Bush;
                case GuideStep.Bridge:
                case GuideStep.Dig: return Bridge;
                case GuideStep.Friends:
                case GuideStep.Heal: return Friend;
                default: return Here;
            }
        }
    }

    /// <summary>One of GameHud's edge pointers in the hill's shape and size, with its name over the distance.</summary>
    public sealed class DemoMark
    {
        readonly Text _name;

        public DemoMark(RectTransform edge)
        {
            edge.sizeDelta = 2f * HudEdgeMarkers.MarkerHalf;
            var disc = (RectTransform)edge.Find("Icon");
            var pivot = (RectTransform)edge.Find("Arrow Pivot");
            var arrow = (RectTransform)pivot.Find("Arrow");
            Text far = edge.Find("Distance").GetComponent<Text>();
            MenuUi.Place(disc, 14f, 11f, 60f, 60f);
            if (disc.childCount > 0) MenuUi.Place((RectTransform)disc.GetChild(0), 8f, 8f, 44f, 44f);
            MenuUi.Place(pivot, 44f, 41f, 0f, 0f);
            arrow.sizeDelta = new Vector2(18f, 24f);
            arrow.anchoredPosition = new Vector2(37f, 0f);
            DemoHudUi.AsDistance(far);
            DemoHudUi.AtMark(far, 1f, DemoHudUi.MarkFarY, 88f);
            _name = DemoHudUi.MarkName(edge, "");
        }

        public string Name => _name.text;
        public void Call(string name) => HudText.Set(_name, name);
    }

    /// <summary>
    /// A name, a bar or a number that belongs behind the grown kaiju is not written across it: the line from the camera to its
    /// place goes through the kaiju's body.
    /// </summary>
    public static class KaijuCover
    {
        /// <summary>The body is wider than the ring it stands on: arms, tail and crystals.</summary>
        public const float Wide = 1.35f;

        public static bool Hides(World w, UnityEngine.Camera cam, Vector3 at)
        {
            if (w == null || cam == null || !w.Match.Hatched || w.Kaiju.State == KaijuState.Egg) return false;
            bool away = View.Demo.HatchWalk.Shown(w, 1, out double x, out double z);   // the kaiju that is drawn
            Vector3 foot = SimSpace.ToWorld(x, away ? View.Demo.HatchWalk.ShownHeight : GroundHeight.At(w.Map, x, z), z);
            return Hides(cam.transform.position, at, foot, (float)w.Config.Kaiju.Radius * Wide, (float)w.Config.Render.KaijuHeight);
        }

        /// <summary>Pure: does the line from eye to at pass through the upright body before it gets there?</summary>
        public static bool Hides(Vector3 eye, Vector3 at, Vector3 foot, float radius, float height)
        {
            Vector2 d = new Vector2(at.x - eye.x, at.z - eye.z), c = new Vector2(foot.x - eye.x, foot.z - eye.z);
            float len = d.sqrMagnitude;
            if (len < 1e-4f) return false;
            float t = Vector2.Dot(c, d) / len;
            if (t <= 0f || t >= 1f || (c - d * t).sqrMagnitude > radius * radius) return false;
            return eye.y + (at.y - eye.y) * t < foot.y + height;
        }
    }
}
