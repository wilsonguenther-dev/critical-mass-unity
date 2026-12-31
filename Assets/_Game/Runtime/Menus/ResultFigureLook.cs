using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>
    /// How the fighter on the results page is painted and lit (CM/ResultFigure): his own materials, the page's four lights, and the
    /// shadows he casts on himself. Nothing of the match's look or light is used, and the match never uses this.
    /// <para>The lights hang on the camera, never on him, as in the approved picture. Their strengths there are Blender's, where a sun of
    /// strength pi makes white paint white; divided by pi they are this shader's.</para>
    /// </summary>
    public sealed class ResultFigureLook
    {
        public const string ShaderResource = "CMResultFigure";

        /// <summary>A light: toward it as the camera sees it (x right, y away from us, z up), its strength, its colour (plain numbers, no
        /// screen curve), and whether it casts a shadow.</summary>
        public readonly struct Lamp
        {
            public readonly Vector3 Toward, Colour;
            public readonly bool Shadow;
            public Lamp(float x, float y, float z, float strength, float r, float g, float b, bool shadow)
            {
                Toward = new Vector3(x, y, z).normalized;
                Colour = new Vector3(r, g, b) * (strength / Mathf.PI);
                Shadow = shadow;
            }
        }

        /// <summary>Key, the two from behind, fill. The first three have the shadow pictures.</summary>
        public static readonly Lamp[] Lamps =
        {
            new Lamp(-0.95f, -0.95f, 0.95f, 3.3f, 1f, 0.925f, 0.80f, true),
            new Lamp(1f, 1.05f, 0.55f, 5.2f, 0.42f, 0.88f, 1f, true),
            new Lamp(-1f, 1.15f, 0.75f, 2.6f, 1f, 0.95f, 0.86f, true),
            new Lamp(0.80f, -1.20f, 0.05f, 0.55f, 0.80f, 0.88f, 1f, false),
        };
        public static readonly Vector3 Sky = new Vector3(0.66f, 0.76f, 0.98f) * 0.5f;

        /// <summary>One shadow picture: this many pixels a side, for a box this far round a point this high on his axis.</summary>
        public const int ShadowPx = 1024, Shadows = 3;
        public const float ShadowReach = 1.7f, ShadowMiddle = 1.3f;
        /// <summary>What the shadow pictures take: a distance and a depth for every pixel (pure).</summary>
        public const long ShadowBytes = (long)ShadowPx * ShadowPx * Shadows * (4 + 2);

        /// <summary>From "seen by the camera" to the world, for a camera that stands upright and looks along flat (pure).</summary>
        public static Vector3 InWorld(Vector3 seen, Vector3 flat)
        {
            flat.y = 0f;
            flat.Normalize();
            return Vector3.Cross(Vector3.up, flat) * seen.x + flat * seen.y + Vector3.up * seen.z;
        }

        static readonly int IdLight = Shader.PropertyToID("_CMFigureLight"), IdColour = Shader.PropertyToID("_CMFigureLightColour"), IdSky = Shader.PropertyToID("_CMFigureSky"),
            IdCentre = Shader.PropertyToID("_CMFigureCentre"), IdRight = Shader.PropertyToID("_CMFigureRight"), IdUp = Shader.PropertyToID("_CMFigureUp"),
            IdDepth = Shader.PropertyToID("_CMFigureDepth"), IdOn = Shader.PropertyToID("_CMFigureShadowOn"), IdShadow = Shader.PropertyToID("_CMFigureShadow"),
            IdTile = Shader.PropertyToID("_CMFigureTile"), IdShine = Shader.PropertyToID("_Shine");

        // kept for the whole run once it is loaded: a shader that goes is built again by the graphics driver at its next use
        static Shader _shader;

        public static Shader LoadShader() => _shader != null ? _shader : _shader = Resources.Load<Shader>(ShaderResource);

        /// <summary>The Healer's lantern: how bright its glass is, every tenth of a second of her two winning clips (healer_lantern_glow.json, a
        /// test compares); beaten it stays at LampBeaten. LampGain: the light a 1 adds to the glass, in its own cream on both teams.</summary>
        public const float LampBeaten = -0.35f, LampGain = 0.4f;
        static readonly float[] LampVictory = { 0f, 0f, 0.02f, 0.26f, 0.62f, 0.93f, 1f, 1f, 1f, 1f, 1f, 0.98f, 0.92f, 0.85f, 0.77f, 0.7f, 0.66f, 0.65f };
        static readonly float[] LampLoop =
        {
            0.65f, 0.65f, 0.65f, 0.65f, 0.65f, 0.65f, 0.65f, 0.65f, 0.65f, 0.65f, 0.65f, 0.69f, 0.77f, 0.88f, 0.96f, 1f, 1f,
            1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 0.98f, 0.92f, 0.85f, 0.77f, 0.7f, 0.66f, 0.65f,
        };

        /// <summary>The lamp this long into a clip (pure). A loop goes round; anything else stays at its last value.</summary>
        public static float LampAt(string clip, double seconds)
        {
            float[] c = clip == ResultStage.Victory ? LampVictory : clip == ResultStage.VictoryLoop ? LampLoop : null;
            if (c == null) return LampBeaten;
            double at = System.Math.Max(0, seconds) * 10;
            if (clip == ResultStage.VictoryLoop) at %= c.Length - 1;
            int i = Mathf.Min((int)at, c.Length - 1);
            return Mathf.Lerp(c[i], c[Mathf.Min(i + 1, c.Length - 1)], (float)(at - i));
        }

        public void Shine(string clip, double seconds)
        {
            if (_lamp != null) _lamp.SetFloat(IdShine, LampGain * LampAt(clip, seconds));
        }

        /// <summary>What she holds is a lamp, and its picture says where it shines.</summary>
        static bool HasLamp(ArtEntry e) => e.Paint != null && e.Key == ArtMapping.HealerNew;

        Material _body, _face, _lamp;
        UnityEngine.Camera _cam;
        RenderTexture _shadow;
        CommandBuffer _cmd;

        /// <summary>The shadow pictures have been drawn at least once (tests).</summary>
        public bool Shaded { get; private set; }

        /// <summary>His two materials. The pictures are the detailed model's; a pack without them (a test's) uses the match's.</summary>
        public bool Paint(ArtEntry e, ModelSpec spec, TeamId team)
        {
            Shader sh = LoadShader();
            if (sh == null) return false;
            _body = Material(sh, spec, team, e.Paint != null ? e.Paint : ArtMaterials.BaseMapOf(spec));
            _face = Material(sh, spec, team, e.Paint != null ? e.Face : spec.LiveFace != null ? Resources.Load<Texture2D>(spec.LiveFace.Picture) : null);
            if (HasLamp(e))
            {
                _lamp = Material(sh, spec, TeamId.Azure, e.Paint);   // the same on both teams
                _lamp.SetFloat("_Lamp", 1f);
            }
            return true;
        }

        static Material Material(Shader sh, ModelSpec spec, TeamId team, Texture2D picture)
        {
            TeamSwatch to = ArtMapping.Swatch(spec, team);
            var m = new Material(sh) { name = "Result " + spec.Key };
            if (picture != null) m.SetTexture("_BaseMap", picture);
            m.SetColor("_TeamCloth", ArtMaterials.Hex(to.Cloth));
            m.SetColor("_TeamGlow", ArtMaterials.Hex(to.Glow));
            m.SetColor("_DefaultCloth", ArtMaterials.Hex(spec.Authored.Cloth));
            m.SetColor("_DefaultGlow", ArtMaterials.Hex(spec.Authored.Glow));
            m.SetFloat("_Swap", team == TeamId.Azure ? 0f : 1f);   // he is painted in the blue team's colours: blue is the paint itself
            m.SetFloat(ArtMaterials.CrystalRed, ArtMaterials.RedCrystals(spec, team) ? 1f : 0f);
            return m;
        }

        /// <summary>The line's colour: what his picture is cleared to, at no strength, so half-covered pixels stay dark.</summary>
        public static Color Ink => new Color(0.113725f, 0.078431f, 0.086275f, 0f);

        public void Dress(ModelView fighter)
        {
            for (int i = 0; i < fighter.Renderers.Length; i++)
            {
                Renderer r = fighter.Renderers[i];
                if (r == null) continue;
                r.sharedMaterial = FighterLod.RoleOf(fighter.RendererNames[i]) == FighterLod.Role.Face ? _face
                    : _lamp != null && r.name.EndsWith("Tool_Near", System.StringComparison.Ordinal) ? _lamp : _body;
                r.shadowCastingMode = ShadowCastingMode.Off;   // the scene's lights have no business with him
            }
        }

        /// <summary>Hangs the lights on his camera and gets the shadow pictures ready: from now on they are drawn just before it draws.</summary>
        public void Light(ModelView fighter, UnityEngine.Camera cam, Vector3 feet)
        {
            _cam = cam;
            var toward = new Vector4[Lamps.Length];
            var colour = new Vector4[Lamps.Length];
            Vector4[] right = new Vector4[Shadows], up = new Vector4[Shadows], depth = new Vector4[Shadows];
            for (int i = 0; i < Lamps.Length; i++)
            {
                Vector3 l = InWorld(Lamps[i].Toward, cam.transform.forward);
                toward[i] = new Vector4(l.x, l.y, l.z, Lamps[i].Shadow ? 1f : 0f);
                colour[i] = Lamps[i].Colour;
                if (i >= Shadows) continue;
                Vector3 r = Vector3.Cross(Vector3.up, l).normalized;
                right[i] = r / ShadowReach;
                up[i] = Vector3.Cross(l, r) / ShadowReach;
                depth[i] = -l / ShadowReach;
            }
            Shader.SetGlobalVectorArray(IdLight, toward);
            Shader.SetGlobalVectorArray(IdColour, colour);
            Shader.SetGlobalVector(IdSky, Sky);
            Shader.SetGlobalVectorArray(IdRight, right);
            Shader.SetGlobalVectorArray(IdUp, up);
            Shader.SetGlobalVectorArray(IdDepth, depth);
            Vector3 middle = feet + Vector3.up * ShadowMiddle;
            Shader.SetGlobalVector(IdCentre, new Vector4(middle.x, middle.y, middle.z, ShadowPx));
            Shader.SetGlobalFloat(IdOn, 0f);

            RenderTextureFormat f = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RFloat) ? RenderTextureFormat.RFloat : RenderTextureFormat.ARGBFloat;
            _shadow = new RenderTexture(ShadowPx * Shadows, ShadowPx, 16, f, RenderTextureReadWrite.Linear) { name = "Result Figure Shadows", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            _shadow.Create();
            Shader.SetGlobalTexture(IdShadow, _shadow);

            int pass = _body.FindPass("FigureShadow");
            _cmd = new CommandBuffer { name = "Result Figure Shadows" };
            _cmd.SetRenderTarget(_shadow);
            _cmd.ClearRenderTarget(true, true, Color.white);
            for (int i = 0; i < Shadows && pass >= 0; i++)
            {
                _cmd.SetViewport(new Rect(i * ShadowPx, 0f, ShadowPx, ShadowPx));
                _cmd.SetGlobalFloat(IdTile, i);
                foreach (Renderer r in fighter.Renderers)
                    if (r != null && r.enabled && r.gameObject.activeInHierarchy) _cmd.DrawRenderer(r, _body, 0, pass);
            }
            _cmd.SetGlobalFloat(IdOn, pass >= 0 ? 1f : 0f);
            RenderPipelineManager.beginCameraRendering += OnCamera;
        }

        void OnCamera(ScriptableRenderContext context, UnityEngine.Camera cam)
        {
            if (cam != _cam || _cam == null || _cmd == null || _shadow == null) return;
            context.ExecuteCommandBuffer(_cmd);
            Shaded = true;
        }

        public void Release()
        {
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            _cam = null;
            Shaded = false;
            _cmd?.Release();
            _cmd = null;
            if (_shadow != null)
            {
                Shader.SetGlobalFloat(IdOn, 0f);
                Shader.SetGlobalTexture(IdShadow, Texture2D.whiteTexture);
                _shadow.Release();
                Object.Destroy(_shadow);
            }
            _shadow = null;
            if (_body != null) Object.Destroy(_body);
            if (_face != null) Object.Destroy(_face);
            if (_lamp != null) Object.Destroy(_lamp);
            _body = _face = _lamp = null;
        }
    }
}
