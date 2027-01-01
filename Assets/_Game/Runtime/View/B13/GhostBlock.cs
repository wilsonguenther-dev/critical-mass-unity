using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.View.Affordance;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View.B13
{
    /// <summary>
    /// The Builder's preview as a see-through ghost of the block he is about to set, in his team's colour, with the blocks' own ink
    /// line. Where he cannot build it is the same ghost in stone grey, never red (red is a team), and the prompt says why. It waits for
    /// the owners' yes. A yes is one line: <see cref="Default"/> = true. Off = the white frame and the red cross (BuildPreview), as they
    /// approved it, and nothing of this is made.
    /// <para>Three draws a cell (depth, faces, line), 1 cell in the demo, only for a Builder and only while he aims. Made with the
    /// match and drawn once under the ground while the loading screen is up, so the first ghost costs nothing new.</para>
    /// </summary>
    public static class GhostBlock
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;
        /// <summary>Turns it on for one filmed run (an automation flag must be there too).</summary>
        public const string Flag = "-ghostblock";
        public const float Solid = 0.40f, LineSolid = 0.9f;
        /// <summary>Most cells of one piece.</summary>
        public const int Cells = 5;
        public const string ShaderResource = "CMGhostBlock";
        /// <summary>No room: the grey of a kaiju nobody owns.</summary>
        public const string GreyHex = B16.UnderRings.NeutralRing;

        static bool? _on;
        public static bool On => _on ?? (_on = Default || AutoplayArgs.HasAutomationFlag(Flag)).Value;
        /// <summary>Tests and pictures.</summary>
        public static void Set(bool on) => _on = on;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests() => _on = null;

        /// <summary>The ghost's colour: the team's (also the colour-blind pair), or grey where he cannot build.</summary>
        public static Color Colour(TeamId team, bool ok)
        {
            Color c = ok || !ColorUtility.TryParseHtmlString(GreyHex, out Color g) ? CMTokens.Team(team) : g;
            c.a = Solid;
            return c;
        }

        /// <summary>Why not, in the prompt's words; null while it is only a moment's wait. why: BuilderWalls.GhostWhy, said: the scan's
        /// own words where it knows more (his own body, a ladder there, the hill).</summary>
        public static string Reason(int why, string said)
        {
            if (said == AffWords.StepBack) return "Step back";
            if (said == AffWords.LadderThere) return "Something is there";
            if (said == AffordanceScan.HillKeepoutWord) return "Not on the hill";
            if (why == BuilderWalls.RefusedKeepOut)
                for (KeepOut k = KeepOut.Base; k <= KeepOut.Spring; k++)
                    if (said == Hud.Player.WhyNot.PlaceSmall(k)) return Menu.MenuWords.Sentence(Hud.Player.WhyNot.Place(k));
            switch (why)
            {
                case TerrainHeight.RefusedTooHigh: return "Too high";
                case TerrainHeight.RefusedTooDeep: return "Too deep";
                case TerrainHeight.RefusedLevelOnly: return "Only on level ground";
                case TerrainHeight.RefusedSomeone:
                case BuilderWalls.RefusedOccupied: return "No room";
                case BuilderWalls.RefusedKeepOut: return "Too close";
                case BuilderWalls.RefusedOutside: return "Too far";
                case BuilderWalls.RefusedGround: return "No ground here";
                case BuilderWalls.RefusedWood: return "Not enough wood";
                case BuilderWalls.RefusedRoute: return "It would close the way";
                case BuilderWalls.RefusedFull: return "No more blocks";
                default: return null;
            }
        }

        /// <summary>The objects of the ghost; one set, kept by WallView.</summary>
        internal sealed class Set3
        {
            readonly Transform[] _at = new Transform[Cells];
            readonly MeshFilter[] _filter = new MeshFilter[Cells];
            readonly MeshRenderer[] _renderer = new MeshRenderer[Cells];
            readonly Material[] _mats;
            readonly Mesh _top;
            int _shown = 1;

            public static Set3 Make(Transform parent, MapDef map)
            {
                Shader sh = Resources.Load<Shader>(ShaderResource);
                return sh == null || !BuilderBlocks.Ready ? null : new Set3(parent, map, sh);
            }

            Set3(Transform parent, MapDef map, Shader sh)
            {
                _mats = new[] { Mat(sh, "depth", 0, 3011), Mat(sh, "faces", 1, 3012), Mat(sh, "line", 2, 3013) };
                _mats[0].SetFloat("_ZWrite", 1f);
                _mats[0].SetFloat("_Mask", 0f);
                _mats[2].SetFloat("_Cull", (float)CullMode.Front);
                _mats[2].SetFloat("_LinePx", ToonMaterials.StructureOutlinePx);
                Color ink = CMTokens.VoidNavy.Color;
                ink.a = LineSolid;
                _mats[2].SetColor("_Color", ink);
                _top = BuilderBlocks.ToMesh(BuilderBlocks.Top, "Ghost block top");
                for (int i = 0; i < Cells; i++)
                {
                    var go = new GameObject("Ghost block");
                    go.transform.SetParent(parent, false);
                    _at[i] = go.transform;
                    _filter[i] = go.AddComponent<MeshFilter>();
                    _filter[i].sharedMesh = _top;
                    MeshRenderer r = _renderer[i] = go.AddComponent<MeshRenderer>();
                    r.sharedMaterials = _mats;   // more materials than parts: Unity draws the part once with each
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    r.enabled = i == 0;
                }
                // The first one waits inside the rock of the hill: the loading screen's warm-up draws it there and nobody sees it.
                _at[0].position = SimSpace.ToWorld(map.Hill.X, GroundHeight.At(map, map.Hill.X, map.Hill.Z) - 1.0, map.Hill.Z);
            }

            static Material Mat(Shader sh, string name, int part, int queue)
            {
                var m = new Material(sh) { name = "Ghost block " + name, renderQueue = queue };
                m.SetFloat("_Part", part);
                return m;
            }

            /// <summary>Colours the ghost for its next cells.</summary>
            public void Paint(Color c) => _mats[1].SetColor("_Color", c);

            /// <summary>Cell i of the ghost: the wall block, or the plain top one of a stack, as tall as the real one will be.</summary>
            public void Put(int i, Vector3 foot, int turn, TeamId team, bool stack, float high)
            {
                if (i >= Cells) return;
                _filter[i].sharedMesh = stack ? _top : BuilderBlocks.Wall(team, BuilderBlocks.Whole);
                float full = stack ? BuilderBlocks.StepHigh : WallView.ShortTop;
                _at[i].SetPositionAndRotation(foot, BuilderBlocks.TurnOf(turn));
                _at[i].localScale = new Vector3(1f, Mathf.Max(0.05f, high) / full, 1f);
                if (!_renderer[i].enabled) _renderer[i].enabled = true;
            }

            /// <summary>Only the first n are drawn. None before the match can be seen: the warm-up still needs the first.</summary>
            public void Only(int n)
            {
                if (n == _shown || (n == 0 && MenuCover.WorldHidden)) return;
                _shown = n;
                for (int i = n; i < Cells; i++) if (_renderer[i].enabled) _renderer[i].enabled = false;
            }

            public void Destroy()
            {
                foreach (Material m in _mats) Object.Destroy(m);
                Object.Destroy(_top);
            }
        }
    }
}
