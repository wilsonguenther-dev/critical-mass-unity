using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View
{
    /// <summary>
    /// The switch for the healing spot's own look; it waits for the owners' yes, because it changes both bases. A yes is one line:
    /// <see cref="Default"/> = true. On: the glowing ring in the team's colour, which looks like the ring to stand in, is plain stone, and the small cross in the
    /// team's colour is a large green one with a cream edge; small green crosses rise (HealSpotView) from whoever is being healed there, and only then.
    /// The crystals at the rim keep the team's colour and say whose base it is. Off: as it was. View only.
    /// </summary>
    public static class HealSpot
    {
        public const bool Default = false;
        public const string Flag = "-healSpot";
        /// <summary>A cool leaf green: far from the lime of biomass, the egg and the kaiju, and from the blue team's own colour.</summary>
        public const string Green = "#2FC277", Edge = "#F7F0E3";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool? _asked;
        public static bool On => Override ?? (_asked ?? (_asked = FilmLooks.InUse(Default, Flag))).Value;

        /// <summary>The cross is so much larger than the one in the model, and lies so much higher, clear of the slabs (in the model's metres).</summary>
        public const float Larger = 1.5f, Lift = 0.05f;
        /// <summary>In the model the cross ends here, the ring here; what is further out in the team's colour are the crystals.</summary>
        const float Tip = 0.868f, CrossEnds = 1.3f, RingEnds = 3f;
        static readonly Color32 StoneTop = new Color32(104, 96, 84, 0), StoneSide = new Color32(82, 76, 68, 0);

        /// <summary>A point in the team's colour (the codes of CMToonCommon: 4 dark, 5 and 6 glow).</summary>
        public static bool IsTeams(Color32 c) => c.a >= 112 && c.a <= 207;
        static bool IsGlow(Color32 c) => c.a >= 144;

        /// <summary>The start pad's points: the ring turns to stone, the cross grows and turns green. The place of a point says which it is, in any size the model comes in.</summary>
        public static void Paint(Vector3[] v, Color32[] c)
        {
            float near = float.PositiveInfinity;
            for (int i = 0; i < v.Length && i < c.Length; i++) if (IsTeams(c[i])) near = Mathf.Min(near, Away(v[i]));
            if (float.IsInfinity(near) || near < 1e-4f) return;
            float one = near / Tip;
            Color32 g = Hud.Style.CMTokens.ParseHex(Green), e = Hud.Style.CMTokens.ParseHex(Edge);
            g.a = 64;   // code 2: its own colour, lit by itself, for both teams
            e.a = 0;
            for (int i = 0; i < v.Length && i < c.Length; i++)
            {
                if (!IsTeams(c[i])) continue;
                float r = Away(v[i]) / one;
                if (r < CrossEnds)
                {
                    c[i] = IsGlow(c[i]) ? g : e;
                    v[i] = new Vector3(v[i].x * Larger, v[i].y + Lift * one, v[i].z * Larger);
                }
                else if (r < RingEnds) c[i] = IsGlow(c[i]) ? StoneTop : StoneSide;
            }
        }

        static float Away(Vector3 p) => Mathf.Sqrt(p.x * p.x + p.z * p.z);

        /// <summary>Is the spot healing him in this moment? The rule's own question (Heal.HealSystem), so that the sign never says what does not happen.</summary>
        public static bool Heals(World w, int id)
        {
            Actor a = w.Actors[id];
            return w.Config.Heal.HpPerTick > 0 && a.Alive && a.Hp < a.MaxHp && Heal.InFountainZone(w, a.Team, w.X[id], w.Z[id]);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _asked = null;
        }
    }
}
