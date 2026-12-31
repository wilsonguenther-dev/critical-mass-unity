using System.Collections;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Flow
{
    /// <summary>
    /// The demo's first picture. The first world and menu are built in one long frame (seconds on a slow laptop) and the
    /// window was black all that time. So the first build waits a few frames: the painting, the logo and one line are drawn,
    /// then the Boot scene is loaded again and everything is built behind them exactly as after any other load. The picture
    /// goes when the menu (the same painting) is up. Demo player only. If anything here fails the game starts without it.
    /// </summary>
    public sealed class BootCurtain : MonoBehaviour
    {
        public const string Line = "Starting the game";
        /// <summary>Frames drawn before the long build: enough to be really on the screen, also with frames queued.</summary>
        public const int FramesFirst = 4;
        /// <summary>The picture never stays longer than this after the build, whatever happens.</summary>
        public const float CapSeconds = 12f;

        static bool _used;
        static BootCurtain _up;

        /// <summary>The game is not built yet: the picture is being drawn first.</summary>
        public static bool Holding { get; private set; }

        Canvas _canvas;
        GameObject _camera;
        float _builtAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            _used = Holding = false;
            _up = null;
        }

        /// <summary>Whether this start shows the picture (pure; tests).</summary>
        public static bool Wanted(bool demo, bool editor, bool batch, bool hasScreen) => demo && !editor && !batch && hasScreen;

        /// <summary>Whether the picture may go (pure; tests): something else fills the screen, or it has been up too long.</summary>
        public static bool MayGo(float sinceBuilt, bool menuPainted, bool otherScreen, bool playing) =>
            sinceBuilt >= 0f && (menuPainted || otherScreen || playing || sinceBuilt > CapSeconds);

        /// <summary>GameBootstrap asks before every build; true only for the first build of a demo start.</summary>
        public static bool HoldBuild()
        {
            if (_used) return Holding;
            _used = true;
            if (!Wanted(Demo.DemoBuild.On, Application.isEditor, Application.isBatchMode, SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)) return false;
            GameObject go = null;
            try
            {
                go = new GameObject("Boot Curtain");
                DontDestroyOnLoad(go);
                BootCurtain c = go.AddComponent<BootCurtain>();
                c.Draw();
                _up = c;
                Holding = true;
                c.StartCoroutine(c.ThenBuild());
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[CM.Boot] no first picture: " + e.Message);
                Holding = false;
                if (go != null) Destroy(go);
            }
            return Holding;
        }

        void Draw()
        {
            // Not tagged MainCamera, sees nothing: it only clears the window until the game's own camera exists.
            _camera = new GameObject("Boot Camera");
            _camera.transform.SetParent(transform, false);
            UnityEngine.Camera cam = _camera.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = MenuLook.BoldMenus ? BoldLook.Ink : MenuLook.Ink;
            cam.cullingMask = 0;
            cam.depth = -100f;

            using MenuLook.Scope look = MenuLook.BeginMenu();
            _canvas = MenuCanvas.Make(transform, "Boot Canvas", 32000, out RectTransform space);
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;   // over the game's camera canvases while they are built
            var root = (RectTransform)_canvas.transform;
            RawImage back = MenuLook.Backdrop(root, "bg-main");
            back.raycastTarget = false;
            back.transform.SetAsFirstSibling();
            if (MenuLook.Bold) BoldLook.Heroes(space);
            RawImage logo = MenuUi.Rt(space, "Logo").gameObject.AddComponent<RawImage>();
            logo.texture = Resources.Load<Texture2D>("UI/Logo/critical-mass-bible-logo@2x");
            logo.enabled = logo.texture != null;
            logo.raycastTarget = false;
            MenuUi.Place(logo.rectTransform, 80f, 10f, 590f, 460f);   // where the menu has it
            float x = 84f + MenuLook.Slide(770f, 498f);
            MenuLook.Put(space, "Line Paper", "paper", x, 770f, 760f, 104f);
            MenuUi.Label(space, "Line", CMTokens.Display, 51, MenuLook.OnPaper, TextAnchor.MiddleCenter, x + 24f, 770f, 712f, 100f, Line);
            Scale();
        }

        void Scale()
        {
            if (Screen.width > 0 && Screen.height > 0) _canvas.scaleFactor = Hud.HudLayout.Scale(Screen.width, Screen.height);
        }

        IEnumerator ThenBuild()
        {
            for (int i = 0; i < FramesFirst; i++) yield return null;
            Debug.Log($"[CM.Boot] first picture on screen {Time.realtimeSinceStartup:0.0} s after the start; building the game behind it");
            Holding = false;
            _builtAt = Time.unscaledTime;
            if (_camera != null) Destroy(_camera);
            LoadTimer.LoadIssued();
            SceneManager.LoadScene(GameBootstrap.BootScenePath);
        }

        void Update()
        {
            if (_canvas == null) { Go(); return; }
            Scale();
            if (Holding || _builtAt < 0f) return;
            // At least one full frame after the long one: its own length must not count as time on screen.
            if (_builtFrames++ < 2) { _builtAt = Time.unscaledTime; return; }
            bool other = PhotosensitivityNotice.IsShowing || LoadingScreen.IsOpen || StoryIntro.IsPlaying;
            if (MayGo(Time.unscaledTime - _builtAt, MenuCover.Painted, other, GameFlow.State == FlowState.Match)) Go();
        }
        int _builtFrames;

        void Go()
        {
            Holding = false;
            _up = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (_up == this || _up == null) Holding = false;
        }
    }
}
