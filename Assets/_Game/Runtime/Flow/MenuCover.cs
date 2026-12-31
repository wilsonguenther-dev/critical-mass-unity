using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Dressing;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Flow
{
    /// <summary>
    /// A painted menu picture covers the whole screen, yet the backdrop match behind it was still simulated, animated and drawn
    /// at the full frame rate. Once the picture is fully up and the backdrop's world has been built and drawn for a moment (so
    /// everything it loads is still loaded early), that match waits: no tick, no fighter posed, and the world camera draws the
    /// UI layer only. The screen looks the same. Leaving the menu puts the camera back in the same call.
    /// <para>At rest (covered, and nobody has touched anything for <see cref="RestSeconds"/>) nothing on the menu moves, so it
    /// runs at the idle title's rate; the first touch brings the full rate back.</para>
    /// View only: reads the world, never writes it.
    /// </summary>
    public sealed class MenuCover : MonoBehaviour
    {
        /// <summary>The world is drawn this long after it is built, before it is hidden.</summary>
        public const float SettleSeconds = 1f;
        public const float RestSeconds = 3f;

        /// <summary>The menu hides the backdrop match now.</summary>
        public static bool On { get; private set; }
        /// <summary>A painted menu is the screen in front (covering yet or not).</summary>
        public static bool MenuUp { get; private set; }
        /// <summary>The painted picture is fully up: nothing but the menu is on screen.</summary>
        public static bool Painted { get; private set; }
        /// <summary>Covered and untouched: the idle rate applies.</summary>
        public static bool AtRest { get; private set; }
        /// <summary>The picture is fully up and the match behind it is built and still drawn: nobody sees it, but its cost is real.</summary>
        public static bool Settling { get; private set; }
        /// <summary>No camera shows the backdrop match: behind this menu, or behind the title's still.</summary>
        public static bool WorldHidden => On || TitleBackdrop.Frozen;

        /// <summary>The cover of the screen in front; another screen's cover never touches its state.</summary>
        static MenuCover _front;

        FlowScreen _screen;
        SimDriverBehaviour _driver;
        UnityEngine.Camera _cam;
        int _savedMask;
        float _builtFor, _stillFor;
        readonly HeapTidy _tidy = new HeapTidy();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            On = MenuUp = AtRest = Painted = Settling = false;
            _front = null;
        }

        public static MenuCover Attach(FlowScreen screen)
        {
            MenuCover c = screen.gameObject.AddComponent<MenuCover>();
            c._screen = screen;
            return c;
        }

        /// <summary>Whether the match behind the menu should wait (pure; tests). Only ever a backdrop, never a real match.</summary>
        public static bool ShouldCover(bool pictureUp, bool backdrop, bool building, float builtFor) =>
            pictureUp && backdrop && !building && builtFor >= SettleSeconds;

        /// <summary>Whether the menu may run at the idle rate (pure; tests). busy: a film, a loading screen or an overlay is up.</summary>
        public static bool ShouldRest(bool covered, bool busy, float untouchedFor) => covered && !busy && untouchedFor >= RestSeconds;

        void Update()
        {
            bool up = _screen != null && _screen.IsVisible;
            if (!up)
            {
                Drop();
                return;
            }
            if (_front != this)
            {
                if (_front != null) _front.Drop();
                _front = this;
            }
            MenuUp = true;
            Painted = _screen.PictureUp;
            if (_driver == null) _driver = GetComponent<SimDriverBehaviour>();
            bool backdrop = _driver != null && _driver.World != null && _driver.Request != null && _driver.Request.Backdrop;
            bool building = WorldView.Building || !backdrop || WorldView.AwaitsWorld(_driver.World);
            float dt = Time.unscaledDeltaTime;
            _builtFor = building ? 0f : _builtFor + Mathf.Min(dt, 0.1f);   // one long frame is not a settled second
            bool cover = !Application.isEditor && ShouldCover(_screen.PictureUp, backdrop, building, _builtFor);
            if (cover && !On) Cover();
            else if (!cover && On) Uncover();
            Settling = _screen.PictureUp && !building && !On && !Application.isEditor;
            if (On && _tidy.Busy) _tidy.Step(UnityEngine.Scripting.GarbageCollector.CollectIncremental);
            _stillFor = Touched() ? 0f : _stillFor + dt;
            AtRest = ShouldRest(On, StoryIntro.IsPlaying || LoadingScreen.IsOpen || OverlayGuard.Active, _stillFor);
        }

        static bool Touched()
        {
            if (AttractMode.AnyInput()) return true;
            Mouse m = Mouse.current;
            if (m != null && m.delta.ReadValue() != Vector2.zero) return true;
            Keyboard k = Keyboard.current;
            return k != null && k.anyKey.isPressed;
        }

        void Cover()
        {
            _cam = _screen.Canvas != null ? _screen.Canvas.worldCamera : null;
            if (_cam == null) return;   // the canvas draws without a camera: nothing to narrow, try again next frame
            _savedMask = _cam.cullingMask;
            _cam.cullingMask = TitleBackdrop.FrozenCullingMask(_screen.Canvas.gameObject.layer);
            On = true;
            // The world is built and nothing plays: the moment to hand back what the build needed.
            if (UnityEngine.Scripting.GarbageCollector.isIncremental) _tidy.Begin();
            Debug.Log("[CM.Title] menu covers the backdrop: camera draws the UI only, backdrop match waits");
        }

        void Uncover()
        {
            if (!On) return;
            On = false;
            _tidy.Stop();
            if (_cam != null) _cam.cullingMask = _savedMask;
            _cam = null;
        }

        /// <summary>The menu is leaving: the world is back before the fade shows it.</summary>
        public void Drop()
        {
            _stillFor = 0f;
            if (_front != this) return;
            Uncover();
            _front = null;
            MenuUp = false;
            Painted = false;
            Settling = false;
            AtRest = false;
        }

        void OnDisable() => Drop();
    }
}
