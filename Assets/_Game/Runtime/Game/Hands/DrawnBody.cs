using System.Collections.Generic;
using CriticalMass.Runtime.View.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// Whether a fighter who stands in the camera's view really has a body on the screen. It looks at what the engine draws (renderers,
    /// meshes, materials, where they stand), not at what the game meant to draw: a detail level with an empty mesh, a model left
    /// switched off or a pose far away from the fighter all count. Read only; for the truth file of a -hands run.
    /// </summary>
    public static class DrawnBody
    {
        /// <summary>Fewer triangles than this is not a body.</summary>
        public const int FewestTriangles = 60;
        /// <summary>A body whose middle is further than this from the fighter is somewhere else.</summary>
        public const float FarFromFighter = 4f;

        static readonly Dictionary<int, int> Triangles = new Dictionary<int, int>();

        /// <summary>Well inside the picture, in front of the lens. Pure (tests).</summary>
        public static bool InView(Vector3 viewport, float near, float far) =>
            viewport.z > near + 0.3f && viewport.z < far && viewport.x > 0.03f && viewport.x < 0.97f && viewport.y > 0.03f && viewport.y < 0.97f;

        /// <summary>Why the fighter at chest has no visible body, or null when he has one. triangles: of the body parts drawn.</summary>
        public static string Missing(ModelView m, Vector3 chest, out int triangles)
        {
            triangles = 0;
            if (m == null || m.Root == null) return "no model";
            if (!m.Root.activeInHierarchy) return "the model is switched off";
            bool skinned = false;
            foreach (Renderer r in m.Renderers) if (r is SkinnedMeshRenderer) { skinned = true; break; }
            string why = "no part of the body is switched on", broken = null;
            foreach (Renderer r in m.Renderers)
            {
                if (r == null || (skinned && !(r is SkinnedMeshRenderer))) continue;
                string w = Part(r, chest, out int t, out bool nothingToDraw);
                if (w == null) triangles += t;
                else if (w.Length > 0) { why = w; if (nothingToDraw) broken = w; }
            }
            // Hair or a hat may still be there when the body itself is an empty mesh: that counts too.
            return triangles >= FewestTriangles ? broken : triangles > 0 ? "only " + triangles + " triangles" : why;
        }

        /// <summary>null: this part is drawn. Empty: it is not meant to be drawn now. Anything else: why it should be seen and is not.</summary>
        static string Part(Renderer r, Vector3 chest, out int triangles, out bool nothingToDraw)
        {
            triangles = 0;
            nothingToDraw = false;
            if (!r.enabled || !r.gameObject.activeInHierarchy || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) return "";
            if (r.forceRenderingOff) return r.name + " is kept from drawing";
            nothingToDraw = true;
            Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
            if (mesh == null) return r.name + " has no mesh";
            int t = Count(mesh);
            if (t == 0) return r.name + " has an empty mesh";
            Material mat = r.sharedMaterial;
            if (mat == null) return r.name + " has no material";
            if (mat.shader == null || !mat.shader.isSupported) return r.name + " has a shader that does not run";
            nothingToDraw = false;
            Bounds b = r.bounds;
            if (!(b.extents.sqrMagnitude > 1e-4f)) return r.name + " has no size";
            if (!((b.center - chest).sqrMagnitude < FarFromFighter * FarFromFighter)) return r.name + " is drawn away from the fighter";
            if (!r.isVisible) return r.name + " was not drawn by any camera";
            triangles = t;
            return null;
        }

        static int Count(Mesh mesh)
        {
            int id = mesh.GetInstanceID();
            if (Triangles.TryGetValue(id, out int n)) return n;
            long indices = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) indices += mesh.GetIndexCount(i);
            return Triangles[id] = (int)(indices / 3);
        }
    }
}
