using System;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>
    /// The stage of the demo's results page: the player's own class, the match's real model with its weapon in hand, on a
    /// stone plinth under a hanging cloth in the team colour. It plays the win or the lose clip and turns slowly. One camera
    /// draws it into one picture, on the class preview's layer and far below the map; both exist only while the page is open.
    /// The clips are found by name (<see cref="Victory"/>, <see cref="Defeat"/>) and loop; a model without them stands in its
    /// idle clip. With no graphics device (tests) nothing is built.
    /// </summary>
    public sealed class ResultStage
    {
        public const string Victory = "Victory", Defeat = "Defeat";
        /// <summary>Degrees a second.</summary>
        public const float TurnSpeed = 18f;
        const int Layer = ClassPreview.Layer;
        const float Fov = 24f;
        /// <summary>The camera stands this far to the side of the sun, so the light falls over its shoulder and still models the face.</summary>
        const float BesideSun = 32f;
        static readonly Vector3 Origin = new Vector3(-5000f, -800f, -5000f);

        GameObject _rig;
        UnityEngine.Camera _cam;
        RenderTexture _rt;
        ModelView _fighter;
        string _clip;
        double _seconds;
        float _yaw;

        public Texture Texture => _rt;
        public bool Built => _rig != null;
        public string Clip => _clip;

        /// <summary>The clip for this end of the match (pure): the win or the lose clip if the model has it, else idle. A draw is idle.</summary>
        public static string ClipFor(MatchResult winner, TeamId mine, Func<string, bool> has)
        {
            string want = winner == MatchResult.Azure || winner == MatchResult.Crimson
                ? (winner == MatchResult.Azure) == (mine == TeamId.Azure) ? Victory : Defeat : ArtMapping.Idle;
            return has(want) ? want : ArtMapping.Idle;
        }

        static bool HasGraphics => SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        /// <summary>Builds the stage for this fighter; false when there is nothing to show. w, h: the size of its picture on the page.</summary>
        public bool Show(ClassId cls, TeamId team, MatchResult winner, float w, float h)
        {
            Release();
            if (!Application.isPlaying || !HasGraphics) return false;
            ArtCatalog cat = ArtCatalog.Load();
            string key = ArtMapping.ClassModel(cls);
            ArtEntry e = cat != null && key != null ? cat.Find(key) : null;
            if (e == null || ArtMapping.Spec(key) == null) return false;

            _rig = new GameObject("Result Stage");
            _rig.transform.position = Origin;
            _rig.transform.rotation = Quaternion.Euler(0f, LitYaw(), 0f);
            // the camera looks along the rig's -z; the fighter faces +z, toward it
            string cloth = team == TeamId.Azure ? Palette.Azure : Palette.Crimson;
            Prim(PrimitiveType.Cylinder, "Plinth", new Vector3(0f, -0.16f, 0f), new Vector3(2.5f, 0.16f, 2.5f), Palette.Stone);
            Prim(PrimitiveType.Cylinder, "Step", new Vector3(0f, -0.42f, 0f), new Vector3(3.1f, 0.12f, 3.1f), Palette.Stone);
            Prim(PrimitiveType.Cube, "Cloth", new Vector3(0f, 1.9f, -1.9f), new Vector3(2.1f, 4.6f, 0.05f), cloth);

            _fighter = new ModelView(e, _rig.transform, "Result " + key);
            _fighter.SetMaterial(ArtMaterials.ForTeam(_fighter.Spec, team));
            _fighter.SetActive(true);
            HeldWeapon kind = WeaponProps.Plan(cls, _fighter.Spec);
            if (kind != HeldWeapon.None)
                WeaponProps.Attach(_fighter.Bone(WeaponProps.HandBone) ?? _fighter.Bone(WeaponProps.HandBoneFallback), kind, team, cat);
            SetLayer(_fighter.Root.transform);
            _clip = ClipFor(winner, team, _fighter.HasClip);
            _seconds = 0;
            _yaw = -24f;
            Pose();

            _rt = new RenderTexture(Mathf.RoundToInt(w * 1.5f), Mathf.RoundToInt(h * 1.5f), 24, RenderTextureFormat.ARGB32) { name = "Result Stage", antiAliasing = 4 };
            _rt.Create();
            var go = new GameObject("Result Stage Camera");
            go.transform.SetParent(_rig.transform, false);
            _cam = go.AddComponent<UnityEngine.Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = CMTokens.ParseHex("#4A3350");
            _cam.cullingMask = 1 << Layer;
            _cam.fieldOfView = Fov;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 40f;
            _cam.targetTexture = _rt;
            CameraExtensions.GetUniversalAdditionalCameraData(_cam).renderShadows = false;   // the cheap picture: no second shadow map
            Frame(w / h);
            return true;
        }

        /// <summary>The rig's turn that puts the sun beside the camera.</summary>
        static float LitYaw()
        {
            Light sun = RenderSettings.sun;
            if (sun == null) return 0f;
            Vector3 to = -sun.transform.forward;   // from the fighter toward the light
            return Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + BesideSun;
        }

        /// <summary>Room for the whole fighter and for arms thrown up, from slightly above.</summary>
        void Frame(float aspect)
        {
            float tall = 1.6f, wide = 1.2f;
            foreach (Renderer r in _fighter.Renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                tall = Mathf.Max(tall, r.bounds.max.y - Origin.y);
                wide = Mathf.Max(wide, Mathf.Max(r.bounds.size.x, r.bounds.size.z));
            }
            tall = Mathf.Min(tall, 3f);
            wide = Mathf.Min(wide, 3f);
            float dist = Distance(tall, wide, aspect);
            var at = new Vector3(0f, tall * 0.5f + 0.05f, 0f);
            Vector3 from = at + new Vector3(0f, dist * 0.14f, dist);
            _cam.transform.localPosition = from;
            _cam.transform.localRotation = Quaternion.LookRotation(at - from, Vector3.up);
        }

        /// <summary>How far away the camera stands so that the fighter, a third more above and a little at the sides fits (pure).</summary>
        public static float Distance(float tall, float wide, float aspect)
        {
            float half = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
            return Mathf.Max(tall * 1.5f * 0.5f / half, wide * 1.15f * 0.5f / (half * aspect)) + wide * 0.5f;
        }

        void Prim(PrimitiveType type, string name, Vector3 at, Vector3 scale, string hex)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            go.transform.SetParent(_rig.transform, false);
            go.transform.localPosition = at;
            go.transform.localScale = scale;
            go.layer = Layer;
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = ToonMaterials.Prop(hex);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void SetLayer(Transform t)
        {
            t.gameObject.layer = Layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i));
        }

        public void Tick(float dt)
        {
            if (_fighter == null) return;
            _seconds += dt;
            _yaw = Mathf.Repeat(_yaw + TurnSpeed * dt, 360f);
            Pose();
        }

        void Pose()
        {
            _fighter.SetFacing(Quaternion.Euler(0f, _yaw, 0f));
            _fighter.BeginPose();
            _fighter.Pose(_clip, _seconds, 1f, true);
            _fighter.Evaluate();
        }

        /// <summary>The page closed: the model, the camera and the picture are gone.</summary>
        public void Release()
        {
            if (_fighter != null) _fighter.Dispose();
            _fighter = null;
            _clip = null;
            if (_cam != null) _cam.targetTexture = null;
            _cam = null;
            if (_rt != null)
            {
                _rt.Release();
                UnityEngine.Object.Destroy(_rt);
            }
            _rt = null;
            if (_rig != null) UnityEngine.Object.Destroy(_rig);
            _rig = null;
        }
    }
}
