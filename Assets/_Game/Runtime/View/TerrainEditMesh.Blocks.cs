using CriticalMass.Runtime.View.B13;
using UnityEngine;

namespace CriticalMass.Runtime.View
{
    /// <summary>The Builder's block set in the ground patches: a stack is its courses and one plain top (the game does not remember who
    /// stacked it); a short wall is WallView's own model, so its health and team never rebuild a patch.</summary>
    public sealed partial class TerrainEditMesh
    {
        /// <summary>Draw stacks from the block set and leave short walls to WallView (GridChunkMeshView sets it from BuilderBlocks.Ready).</summary>
        public bool Blocks;

        static readonly Color32 UnderBlock = C(92, 82, 68);

        /// <summary>The courses and the top of a stack `lift` levels high on ground g.</summary>
        void StackedBlocks(int cx, int cz, double g, int lift)
        {
            int turn = (cx * 3 + cz * 5) & 3;
            float squeeze = (float)(StepU / BuilderBlocks.StepHigh);
            for (int k = 0; k < lift; k++)
            {
                BuilderBlocks.Piece p = k == lift - 1 ? BuilderBlocks.Top : BuilderBlocks.Course((k & 1) == 1);
                Append(p, SimSpace.ToWorld(cx + 0.5, g + k * StepU, cz + 0.5), turn + k, squeeze);
                RaisedCourses++;
            }
        }

        /// <summary>What shows between the stones of a wall when nothing else paints the ground there.</summary>
        void GroundUnderWall(int cx, int cz)
        {
            double y = H(cx, cz) + 0.004;
            QuadSim(cx, y, cz, cx + 1, y, cz, cx + 1, y, cz + 1, cx, y, cz + 1, 0, 1, 0, UnderBlock, 0f, default);
        }

        void Append(BuilderBlocks.Piece p, Vector3 at, int turn, float high)
        {
            int i0 = Verts.Count;
            for (int i = 0; i < p.Verts.Length; i++)
            {
                Vector3 v = BuilderBlocks.Turned(p.Verts[i], turn);
                Verts.Add(new Vector3(at.x + v.x, at.y + v.y * high, at.z + v.z));
                Normals.Add(BuilderBlocks.Turned(p.Normals[i], turn));
                Outline.Add(BuilderBlocks.Turned(p.Outline[i], turn));
                Colors.Add(p.Colors[i]);
                Weights.Add(p.Weights[i]);
            }
            for (int i = 0; i < p.Tris.Length; i++) Tris.Add(i0 + p.Tris[i]);
        }
    }
}
