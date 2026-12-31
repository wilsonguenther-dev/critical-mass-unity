using System;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// World finish: the corruption shows on the ground. The island where it is gathered has dead grass, black roots and purple
    /// light; and a purple stain round the egg spreads as the match's corruption number rises: none at 0, five units at 50, over
    /// nine at 100. Two shader values, set once a frame (CMCorrupt.hlsl). Reads the match, never writes it.
    /// </summary>
    [GameOverlay(Order = 81, Scope = OverlayScope.Always)]
    public sealed class SpoiltGround : MonoBehaviour
    {
        /// <summary>How far the dead ground reaches from the middle of its island (u): all of the island, none of the next one.</summary>
        public const float IslandReach = 11f;
        /// <summary>How fast the stain follows the number (points a second), so a delivery is seen to spread.</summary>
        public const float Rate = 14f;

        static readonly int SpoiltId = Shader.PropertyToID("_CMSpoilt"), StainId = Shader.PropertyToID("_CMStain");

        SimDriverBehaviour _driver;
        World _world;
        float _shown;

        /// <summary>Pictures only (-worldTour): the number to draw the stain at instead of the match's; below 0 = the match's own.</summary>
        public static float Preview = -1f;

        /// <summary>The corruption number the stain is drawn at now (tests, pictures).</summary>
        public float Shown => _shown;

        void OnDisable() => Clear();

        static void Clear()
        {
            GroundKinds.Island = GroundKinds.Stain = Vector4.zero;
            Shader.SetGlobalVector(SpoiltId, Vector4.zero);
            Shader.SetGlobalVector(StainId, Vector4.zero);
        }

        void LateUpdate()
        {
            if (_driver == null) _driver = GetComponent<SimDriverBehaviour>();
            World w = _driver != null ? _driver.World : null;
            if (w == null || !WorldSwitches.On(WorldSwitch.Corrupt)) { _world = null; Clear(); return; }
            float number = DemoHooks.CorruptionNumber(w);
            if (w != _world)
            {
                _world = w;
                _shown = number;
                Shader.SetGlobalVector(SpoiltId, GroundKinds.Island = Island(w.Map));
            }
            _shown = Preview >= 0f ? Preview : Mathf.MoveTowards(_shown, number, Rate * Time.deltaTime);
            Shader.SetGlobalVector(StainId, GroundKinds.Stain = Stain(w.Map, _shown));
        }

        /// <summary>The corruption island: middle (world x, z), reach, strength; zero on a map without one.</summary>
        public static Vector4 Island(MapDef map)
        {
            PointXZ[] n = map != null ? map.CorruptionNodes : null;
            if (n == null || n.Length == 0) return Vector4.zero;
            double x = 0, z = 0;
            foreach (PointXZ p in n) { x += p.X / n.Length; z += p.Z / n.Length; }
            return new Vector4((float)x, (float)-z, IslandReach, 1f);
        }

        /// <summary>The stain at a corruption number of 0 to 100.</summary>
        public static Vector4 Stain(MapDef map, float number)
        {
            if (map == null || map.Shrine == null || !(number > 0f)) return Vector4.zero;
            float n = Mathf.Clamp(number, 0f, 100f);
            return new Vector4((float)map.Shrine.X, (float)-map.Shrine.Z, 1.2f + n * 0.082f, Mathf.Clamp01(n / 12f));
        }
    }
}
