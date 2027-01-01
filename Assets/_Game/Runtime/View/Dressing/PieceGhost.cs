using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// A tree, a bush, a crystal or a prop between the third-person lens and him goes as a whole: nothing of it is cut open, so its inside is never
    /// seen. It is one of many in the mesh of its group. The group leaves out every piece on the list below (CMToonPositionCS, by the number its
    /// corners carry, FadeOwner), and the same mesh is drawn once more, after the solid world, with only those pieces in it: first their depth, so
    /// that only the nearest surface shows, then their colours, blended. Shadows stay. View only.
    /// </summary>
    public static class PieceGhost
    {
        /// <summary>As many pieces at once as the shader's list holds.</summary>
        public const int Most = 16;
        /// <summary>Before see-through stone (StoneGhost.Queue) and the kaiju (BodyGhost).</summary>
        public const int Queue = 3880;
        public const float Mode = 7f;

        static readonly int GoneId = Shader.PropertyToID("_CMGone"), CountId = Shader.PropertyToID("_CMGoneCount"), ModeId = Shader.PropertyToID("_Ghost");
        static readonly Vector4[] Gone = new Vector4[Most];
        static readonly Bounds[] Boxes = new Bounds[Most];
        static readonly Dictionary<Material, Material[]> Sets = new Dictionary<Material, Material[]>();
        static readonly HashSet<Material> Fresh = new HashSet<Material>();
        static readonly List<Renderer> Groups = new List<Renderer>();
        static int _count;
        static bool _plain;   // the lowest pictures: a piece is there or not, and nothing is drawn twice

        /// <summary>Pieces on the list now; parts of groups drawn a second time in the last frame.</summary>
        public static int Count => _count;
        public static int Parts { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() { Sets.Clear(); Fresh.Clear(); _count = 0; }

        /// <summary>How far the piece with this number has gone.</summary>
        public static float Share(float owner)
        {
            for (int i = 0; i < _count; i++) if (Mathf.Abs(Gone[i].x - owner) < 0.5f) return Gone[i].y;
            return 0f;
        }

        /// <summary>Starts a frame's list.</summary>
        public static void Begin()
        {
            _count = 0;
            _plain = StoneGhost.Plain;
        }

        /// <summary>This piece (one of its cylinders) is gone so far; a piece of several cylinders goes as far as the one that goes furthest.</summary>
        public static void Add(in SeeThroughCylinder c, float share)
        {
            if (c.Owner < 1.5f || share <= (_plain ? StoneGhost.PlainFrom : 0f)) return;
            float r = (float)c.R + 1f;
            var box = new Bounds(new Vector3((float)c.X, 0.5f * (float)(c.Y0 + c.Y1), (float)-c.Z), new Vector3(2f * r, (float)(c.Y1 - c.Y0) + 2f, 2f * r));
            for (int i = 0; i < _count; i++)
            {
                if (Mathf.Abs(Gone[i].x - c.Owner) >= 0.5f) continue;
                Gone[i].y = Mathf.Max(Gone[i].y, share);
                Boxes[i].Encapsulate(box);
                return;
            }
            if (_count >= Most) return;
            Boxes[_count] = box;
            Gone[_count++] = new Vector4(c.Owner, Mathf.Clamp01(share), 0f, 0f);
        }

        /// <summary>Ends the list: tells the shaders and draws what is on it.</summary>
        public static void Draw(WorldView view)
        {
            Parts = 0;
            if (view == null) _count = 0;
            Shader.SetGlobalVectorArray(GoneId, Gone);
            Shader.SetGlobalFloat(CountId, _count);
            if (_count == 0 || _plain) { Fresh.Clear(); return; }
            Groups.Clear();
            for (int i = 0; i < _count; i++) view.ShownWith(Gone[i].x, Groups);
            for (int g = 0; g < Groups.Count; g++)
            {
                Renderer r = Groups[g];
                if (!r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) continue;
                Material[] s = SetOf(StoneGhost.OwnOf(r));
                if (s == null) continue;
                if (!view.CellsOf(r, out StoneCells cells)) { Again(r, f.sharedMesh, 0, s); continue; }
                for (int i = 0; i < cells.All.Count;)
                {
                    StoneCells.Range q = cells.All[i];
                    bool near = false;
                    for (int k = 0; k < _count && !near; k++) near = Boxes[k].Intersects(q.Box);
                    if (near && !q.IsLeaf(i)) { i++; continue; }
                    if (near) Again(r, f.sharedMesh, q.Part, s);
                    i = q.Next;
                }
            }
        }

        static void Again(Renderer r, Mesh mesh, int part, Material[] s)
        {
            for (int k = 0; k < 2; k++)
                Graphics.RenderMesh(new RenderParams(s[k]) { layer = r.gameObject.layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = k == 1 }, mesh, part, r.localToWorldMatrix);
            Parts++;
        }

        /// <summary>Everything as it was.</summary>
        public static void Off()
        {
            _count = 0;
            Fresh.Clear();
            Shader.SetGlobalFloat(CountId, 0f);
        }

        /// <summary>The depth and the colour of a group's material, brought up to date whenever a first piece goes.</summary>
        static Material[] SetOf(Material own)
        {
            if (own == null || !own.HasProperty(ModeId)) return null;
            if (!Sets.TryGetValue(own, out Material[] s) || s[0] == null) Sets[own] = s = new[] { new Material(own), new Material(own) };
            else if (Fresh.Contains(own)) return s;
            else for (int i = 0; i < 2; i++) s[i].CopyPropertiesFromMaterial(own);
            Fresh.Add(own);
            Pair(s[0], s[1], Mode, Queue);
            s[1].SetShaderPassEnabled("SRPDefaultUnlit", false);
            return s;
        }

        /// <summary>Two copies of one material: its depth alone, then its colours blended over what is there.</summary>
        internal static void Pair(Material depth, Material colour, float mode, int queue)
        {
            StoneGhost.DepthOnly(depth);
            StoneGhost.NoOtherPasses(depth);
            depth.SetFloat(ModeId, mode);
            depth.renderQueue = queue;
            StoneGhost.Blended(colour, mode);
            StoneGhost.NoOtherPasses(colour);
            colour.renderQueue = queue + 1;
        }
    }
}
