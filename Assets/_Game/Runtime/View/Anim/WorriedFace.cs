using CriticalMass.Runtime.View.Art;
using UnityEngine;

namespace CriticalMass.Runtime.View.Anim
{
    /// <summary>
    /// The worried face of the young and the grown kaiju: one blend shape on the near body (ModelSpec.WorriedShape), as strong as
    /// the corruption says. It works on top of every clip. A model without the shape keeps the face it has. Written only when it
    /// changes, and nothing is allocated after the model is bound.
    /// </summary>
    public sealed class WorriedFace
    {
        SkinnedMeshRenderer _face;
        int _shape = -1;
        float _last = -1f;

        /// <summary>How worried the face is, 0 to 1, for a corruption of 0 to 1: three quarters at a half, fully at two thirds.</summary>
        public static float Worry(double corruption) => Mathf.Clamp01((float)corruption * 1.5f);

        /// <summary>The bound model has the shape.</summary>
        public bool Has => _shape >= 0;
        /// <summary>What the face shows now, 0 to 1.</summary>
        public float Shown => Has && _face != null ? _face.GetBlendShapeWeight(_shape) / 100f : 0f;

        public void Bind(ModelView m)
        {
            _face = null;
            _shape = -1;
            _last = -1f;
            string name = m?.Spec?.WorriedShape;
            if (name == null) return;
            foreach (Renderer r in m.Renderers)
            {
                if (!(r is SkinnedMeshRenderer skin) || skin.sharedMesh == null) continue;
                int i = skin.sharedMesh.GetBlendShapeIndex(name);
                if (i < 0) continue;
                _face = skin;
                _shape = i;
                return;
            }
        }

        public void Show(double corruption)
        {
            if (_shape < 0 || _face == null) return;
            float v = Mathf.Round(Worry(corruption) * 100f);
            if (v == _last) return;
            _last = v;
            _face.SetBlendShapeWeight(_shape, v);
        }
    }
}
