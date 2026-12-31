using System;
using UnityEngine;

namespace CriticalMass.Runtime.View.Art
{
    /// <summary>
    /// The moving face: SetLiveFace(true) draws the _Near body and the _Face mesh in place of _LOD0, PoseFace turns the eyes and
    /// lids and sets the expression. Off, the model is drawn exactly as before. Demo.LiveFaces decides who gets one.
    /// </summary>
    public sealed partial class ModelView
    {
        bool _live, _faceLooked;
        SkinnedMeshRenderer _face;
        FaceRig _faceRig;
        Transform[] _faceBones;
        Quaternion[] _faceRest;
        int _effortShape = -1, _hurtShape = -1, _cheerShape = -1;

        /// <summary>The model came with a moving face, and all of it is there.</summary>
        public bool HasLiveFace
        {
            get
            {
                if (!_faceLooked) FindFace();
                return _face != null;
            }
        }

        public bool LiveFaceOn => _live;

        /// <summary>The moving face is what is drawn now: switched on, and the model is near enough for its best body.</summary>
        public bool LiveFaceDrawn => _live && (_hero ? !_hasHero : _lod <= 0);

        void FindFace()
        {
            _faceLooked = true;
            if (Spec == null || Spec.LiveFace == null) return;
            _faceRig = Root.GetComponent<FaceRig>();
            if (_faceRig == null || _faceRig.Right.Length != FaceRig.Names.Length || _faceRig.Up.Length != FaceRig.Names.Length) return;
            SkinnedMeshRenderer face = null, body = null;
            bool near = false;
            for (int i = 0; i < Renderers.Length; i++)
            {
                if (_roles[i] == FighterLod.Role.Face) face = Renderers[i] as SkinnedMeshRenderer;
                else if (_roles[i] == FighterLod.Role.Near) near = true;
                else if (_roles[i] == FighterLod.Role.Lod0) body = Renderers[i] as SkinnedMeshRenderer;
            }
            if (face == null || !near || face.sharedMesh == null) return;
            var bones = new Transform[FaceRig.Names.Length];
            var rest = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = Bone(FaceRig.Names[i]);
                if (bones[i] == null) return;
                rest[i] = bones[i].localRotation;   // every clip holds these bones still, so whatever is playing this is their rest
            }
            _effortShape = Shape(face.sharedMesh, LiveFaceSpec.EffortShape);
            _hurtShape = Shape(face.sharedMesh, LiveFaceSpec.HurtShape);
            _cheerShape = Shape(face.sharedMesh, LiveFaceSpec.CheerShape);
            // the box Unity tests against the screen: the whole body's, so the face never goes missing in a fall
            if (body != null && body.rootBone == face.rootBone) face.localBounds = body.localBounds;
            _faceBones = bones;
            _faceRest = rest;
            _face = face;
        }

        static int Shape(Mesh mesh, string name)
        {
            for (int i = 0; i < mesh.blendShapeCount; i++)
                if (mesh.GetBlendShapeName(i).EndsWith(name, StringComparison.Ordinal)) return i;
            return -1;
        }

        public void SetLiveFace(bool on)
        {
            on = on && HasLiveFace;
            if (on == _live) return;
            _live = on;
            if (!on) PoseFace(default);
            ApplyDraws();
        }

        /// <summary>Whether renderer i draws, once the moving face has had its say.</summary>
        bool LiveDraw(int i, bool on)
        {
            switch (_roles[i])
            {
                case FighterLod.Role.Near:
                case FighterLod.Role.Face: return LiveFaceDrawn;
                case FighterLod.Role.Lod0: return on && !LiveFaceDrawn;
                default: return on;
            }
        }

        public void PoseFace(in FacePose p)
        {
            if (!HasLiveFace) return;
            LiveFaceSpec f = Spec.LiveFace;
            for (int i = 0; i < _faceBones.Length; i++)
            {
                if (_faceBones[i] == null) continue;
                Vector3 right = _faceRig.Right[i], up = _faceRig.Up[i];
                Quaternion turn;
                if (i < 2) turn = Quaternion.AngleAxis(p.LookRight, up) * Quaternion.AngleAxis(p.LookDown, right);
                else
                {
                    bool upper = i < 4;
                    float lean = LiveFaceSpec.TiltDeg * p.Tilt * (upper ? 1f : LiveFaceSpec.LowerTiltShare) * (i % 2 == 0 ? -1f : 1f);
                    turn = Quaternion.AngleAxis(lean, Vector3.Cross(right, up)) * Quaternion.AngleAxis(upper ? f.UpperDeg * p.Upper : -f.LowerDeg * p.Lower, right);
                }
                _faceBones[i].localRotation = _faceRest[i] * turn;
            }
            if (_effortShape >= 0) _face.SetBlendShapeWeight(_effortShape, p.Effort * 100f);
            if (_hurtShape >= 0) _face.SetBlendShapeWeight(_hurtShape, p.Hurt * 100f);
            if (_cheerShape >= 0) _face.SetBlendShapeWeight(_cheerShape, p.Cheer * 100f);
        }
    }
}
