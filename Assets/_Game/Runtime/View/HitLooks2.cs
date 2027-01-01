using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View
{
    /// <summary>
    /// Four looks behind one switch that waits for the owners' yes. A yes is one line: <see cref="Default"/> = true.
    /// <list type="bullet">
    /// <item>A HIT: a splash that opens the way the blow goes (FxScene.Blow) and a short light in the victim's own team colour that leaves
    /// his shading and outline (CombatFx). Seen from above there is no X on him, and no frame round the enemy a press would hit: his ring
    /// on the ground closes, thickens and points at him instead (UnitRings).</item>
    /// <item>A HOLE IN A BRIDGE: open to the sky, with a narrow cut edge and the torn boards (TerrainEditMesh.Bridge).</item>
    /// <item>A SLAM THAT SPARES YOU: a thin broken ring of the kaiju's side. Nothing filled, no safe line, no arrow. Whoever it can hit, and
    /// everybody when he is wild, sees the full warning as before.</item>
    /// <item>A CONTESTED HILL: the ring carries both teams' colours in turn (WorldView). Gold is you.</item>
    /// </list>
    /// It is read while the world is made: a change shows with the next match.
    /// </summary>
    public static class HitLooks2
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;
        /// <summary>Turns it on for one filmed run (an automation flag must be there too).</summary>
        public const string Flag = "-hitlooks2";

        static bool? _on;
        public static bool On => _on ?? (_on = Default || AutoplayArgs.HasAutomationFlag(Flag)).Value;
        /// <summary>Tests and pictures.</summary>
        public static void Set(bool on) => _on = on;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests() => _on = null;

        // ---------------------------------------------------------------- the light on a struck body

        /// <summary>How much of a struck body the light covers: all effects, and with reduced flashing (my own hits, others'). The rest is
        /// the body's own shading, so he keeps his shape.</summary>
        public const float FlashShare = 0.45f, FlashShareSafe = 0.22f, FlashShareSafeOther = 0.18f;
        /// <summary>How far the light goes from the team's colour toward cream.</summary>
        public const float FlashTowardCream = 0.3f;

        public static Color FlashColour(Color teamGlow) => Color.Lerp(teamGlow, new Color(1f, 0.97f, 0.9f, 1f), FlashTowardCream);

        public static float FlashShareOf(bool reduceFlashing, bool own) => !reduceFlashing ? FlashShare : own ? FlashShareSafe : FlashShareSafeOther;

        // ---------------------------------------------------------------- whose slam

        /// <summary>The kaiju's slam cannot hit this player: he fights for their side (the rules' own answer).</summary>
        public static bool SlamSpares(World w, int me)
        {
            if (w == null || w.Kaiju == null || me < 0 || me >= w.ActorCount) return false;
            KaijuState s = w.Kaiju.State;
            return (s == KaijuState.Azure || s == KaijuState.Crimson) && !Kaiju.KaijuHostileTo(w, me);
        }

        // ---------------------------------------------------------------- the hill's ring

        /// <summary>The ring's model, and the turns round the whole ring (half of them each team's).</summary>
        public const string HillRing = "cm_hill_rim_";
        public const int RingTurns = 12;
        /// <summary>CM/Toon's codes for a light that takes the team's first and second marker colour (an eighth each).</summary>
        public const byte FirstCode = 96, SecondCode = 223;

        /// <summary>
        /// The ring's lights in turns: stretches of 30 degrees that take the first and the second marker colour. The model's pieces end on
        /// these borders, so no triangle has both. The same triangles, the same draw.
        /// </summary>
        public static void InTurns(Vector3[] v, Color32[] c)
        {
            if (v == null || c == null || c.Length != v.Length || v.Length == 0) return;
            Vector3 min = v[0], max = v[0];
            foreach (Vector3 p in v) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            Vector3 size = max - min;
            int up = size.x < size.y && size.x < size.z ? 0 : size.y < size.z ? 1 : 2;   // it lies flat: its thin way is up
            for (int i = 0; i < v.Length; i++)
            {
                int code = Mathf.RoundToInt(c[i].a * 8f / 255f);
                if (code != 5 && code != 6) continue;
                float a = Mathf.Atan2(v[i][(up + 2) % 3], v[i][(up + 1) % 3]) * Mathf.Rad2Deg + 360f;
                c[i].a = (Mathf.FloorToInt(a * RingTurns / 360f) & 1) == 0 ? FirstCode : SecondCode;
            }
        }

        /// <summary>The two colours of the ring. held: what it has today for this state.</summary>
        public static (Color first, Color second) RingColours(HillState s, Color held)
        {
            if (s == HillState.Contested) return (CMTokens.Team(TeamId.Azure), CMTokens.Team(TeamId.Crimson));
            if (CMTokens.ColourBlindTeams && s == HillState.Azure) held = CMTokens.Team(TeamId.Azure);
            if (CMTokens.ColourBlindTeams && s == HillState.Crimson) held = CMTokens.Team(TeamId.Crimson);
            return (held, held);
        }
    }
}
