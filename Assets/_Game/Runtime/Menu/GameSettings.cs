using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace CriticalMass.Runtime.Menu
{
    /// <summary>
    /// The player's settings, stored in PlayerPrefs (kept between launches), read by the settings page and by any system
    /// that honours them. View side only: nothing here reaches the sim.
    /// <para>Keys other code may read directly: cm.gore (int, GORE intensity: 2 Full, 1 Reduced, 0 Off = default (b15); View.Effects.GoreGate is the one switch every gore path asks), cm.blood (int, legacy blood on/off: 0 maps to GORE Off), cm.shake (camera shake on/off, mirrors cm.access.shake, default off),
    /// cm.damagenumbers (default 1). Volumes are linear 0..1; the AudioMixer (Resources/Audio/CMMixer) gets them as dB on
    /// the exposed parameters MasterVolume, MusicVolume and EffectsVolume. Without the mixer, master volume falls back to
    /// AudioListener.volume.</para>
    /// </summary>
    public static class GameSettings
    {
        public const string MasterKey = "cm.audio.master";
        public const string MusicKey = "cm.audio.music";
        public const string EffectsKey = "cm.audio.effects";
        // controls-1 round 2 (veteran hygiene): mutes next to the sliders, and silence while the window is in the background.
        public const string MuteMusicKey = "cm.audio.muteMusic";
        public const string MuteEffectsKey = "cm.audio.muteEffects";
        public const string MuteInBackgroundKey = "cm.audio.muteInBackground";
        /// <summary>b15: the announcer's own level (a multiplier on its voice, 0..1) and the less-sound switch.</summary>
        public const string AnnouncerKey = "cm.audio.announcer";
        public const string LessSoundKey = "cm.audio.lessSound";
        public const string ColourBlindTeamsKey = "cm.access.colourBlindTeams";
        public const string WidthKey = "cm.video.width";
        public const string HeightKey = "cm.video.height";
        public const string FullScreenKey = "cm.video.fullscreen";
        public const string VSyncKey = "cm.video.vsync";
        public const string QualityKey = "cm.video.quality";
        public const string ShakeKey = "cm.shake";
        // Physics audit M11 / DG-94 / DG-106. The keys are PR #28's (SettingsExtras, DG-30) so both branches read and write
        // the same stored values: shake is an int amount 0..100, default 0 (off, owner decision OD-6), reduce flashing an int.
        /// <summary>Camera shake amount 0..100 (int, default 0 = off); same key as PR #28's SettingsExtras.ShakeAmountKey.</summary>
        public const string ShakeScaleKey = "cm.access.shake";
        /// <summary>Legacy (before b15): the old opt-in "reduce flashing" switch. No longer read: the safe look is now the
        /// default for everyone, whatever this key holds (see IntenseFlashingKey).</summary>
        public const string ReduceFlashingKey = "cm.access.reduceFlashing";
        /// <summary>
        /// b15 safe defaults (blind-spot audit C1): INTENSE FLASHING (1 on, default 0 = off). Off, the game's flashes are
        /// photosensitivity-safe: at most 3 full-screen or edge flashes in any second (View.Moments.FlashSafety, WCAG 2.3.1),
        /// no full-screen invert, the hit flash as a light tint, a steady damage edge, pulses at 2 Hz or less. A new key so
        /// nobody inherits the old uncapped default; players opt in from Settings > Access.
        /// </summary>
        public const string IntenseFlashingKey = "cm.access.intenseFlashing";
        /// <summary>Story intro at EVERY launch (b15 safe defaults, owner-approved 2026-11-17: default off, so the film plays on
        /// the first launch only (StoryIntro.SeenKey) and from WATCH INTRO; Settings > Game turns every-launch back on).</summary>
        public const string IntroAtLaunchKey = "cm.story.atLaunch";
        /// <summary>Story intro 3: the intro film's subtitles (drawn by the engine under the picture), on by default.</summary>
        public const string IntroSubtitlesKey = "cm.story.subtitles";
        /// <summary>Reduce motion (1 on, default 0): no camera shake, no combat zoom, no Kaiju spotlight.</summary>
        public const string ReduceMotionKey = "cm.reducedMotion";   // one key: StoryIntro, AttractMode, big moments and world reactions read it too
        public const string DamageNumbersKey = "cm.damagenumbers";
        public const string GuideKey = "cm.demo.guide";
        /// <summary>px lane C (2026-11-22): the directional hit kick's scale (0 off .. 1.5; default 1). Separate from the
        /// accessibility CAMERA SHAKE slider; REDUCE MOTION zeroes the kick whatever this says.</summary>
        public const string HitKickKey = "cm.access.hitKick";
        public const float HitKickMax = 1.5f, HitKickDefault = 1f;
        public const string BloodKey = "cm.blood";
        /// <summary>GORE intensity (2 Full, the default; 1 Reduced; 0 Off).</summary>
        public const string GoreKey = "cm.gore";
        /// <summary>Frame-rate limit: 30, 60 or 120 frames per second, or 0 = the display's refresh rate (default 60).</summary>
        public const string FpsCapKey = "cm.fpsCap";
        /// <summary>"Save power in background": 15 fps while the game is not the front window: 1 on, 0 off (default, DG-51).</summary>
        public const string BgThrottleKey = "cm.bgThrottle";
        /// <summary>Easy movement: lane assist and corner sliding, 1 on (default), 0 off.</summary>
        public const string MoveAssistKey = "cm.moveAssist";
        /// <summary>Easy movement: direction keys follow the map's grid instead of the screen, 1 on, 0 off (default).</summary>
        public const string KeysFollowMapKey = "cm.keysFollowMap";
        /// <summary>b16: the CANCEL button (feint / hit-cancel) for this player, 1 on (default), 0 off.</summary>
        public const string CancelButtonKey = "cm.cancelButton";
        /// <summary>feat/ground-camera: CAMERA HIGH (default) or GROUND (experimental, play from behind the fighter).</summary>
        public const string GroundCameraKey = "cm.camera.ground";
        // feat/follow-camera-1: the play view (0 top-down, 1 third person, 2 first person), the follow mode (auto behind the
        // player by default, or manual orbit by mouse / right stick), its sensitivity (x100) and the low views' field of view.
        public const string CameraViewKey = "cm.camera.view", CameraManualKey = "cm.camera.manual",
            CameraSensKey = "cm.camera.sens", CameraFovKey = "cm.camera.fov", ViewDistanceKey = "cm.camera.above", CameraInvertYKey = "cm.camera.invertY";
        /// <summary>fix/px-combat-camera: the third-person COMBAT CAMERA (over-the-shoulder framing in a melee fight, on by
        /// default) and its strength (0..1, default 1 = the designed framing).</summary>
        public const string CombatCameraKey = "cm.camera.combat", CombatCameraStrengthKey = "cm.camera.combatStrength";
        /// <summary>DG-53: the settings format version, so a later build can migrate or reset stored keys safely.</summary>
        public const string PrefsVersionKey = "cm.prefsVersion";
        public const int PrefsVersion = 1;
        /// <summary>World reactions' name for the one reduce-motion key (same key as ReduceMotionKey).</summary>
        public const string ReducedMotionKey = ReduceMotionKey;

        /// <summary>Every key this class writes (tests back these up and restore them).</summary>
        public static readonly string[] AllKeys =
        {
            MasterKey, MusicKey, EffectsKey, MuteMusicKey, MuteEffectsKey, MuteInBackgroundKey, AnnouncerKey, LessSoundKey, ColourBlindTeamsKey, WidthKey, HeightKey, FullScreenKey, VSyncKey, QualityKey, ShakeKey,
            DamageNumbersKey, GuideKey, BloodKey, GoreKey, FpsCapKey, BgThrottleKey, MoveAssistKey, KeysFollowMapKey, CancelButtonKey, GroundCameraKey, "cm.camera.heading", CameraViewKey, CameraManualKey, CameraSensKey, CameraFovKey, ViewDistanceKey, CameraInvertYKey, PrefsVersionKey,
            ShakeScaleKey, ReduceFlashingKey, IntenseFlashingKey, ReduceMotionKey, IntroAtLaunchKey, IntroSubtitlesKey, HitKickKey,
            CombatCameraKey, CombatCameraStrengthKey,
        };

        public const string MixerResource = "Audio/CMMixer";
        public const string MasterParam = "MasterVolume";
        public const string MusicParam = "MusicVolume";
        public const string EffectsParam = "EffectsVolume";

        /// <summary>Raised after any setting changes (the HUD or effects may re-read their flags).</summary>
        public static event Action Changed;

        // ---- audio ----
        public static float MasterVolume { get => GetF(MasterKey, 1f); set { SetF(MasterKey, Mathf.Clamp01(value)); ApplyAudio(); } }
        public static float MusicVolume { get => GetF(MusicKey, 0.8f); set { SetF(MusicKey, Mathf.Clamp01(value)); ApplyAudio(); } }
        public static float EffectsVolume { get => GetF(EffectsKey, 1f); set { SetF(EffectsKey, Mathf.Clamp01(value)); ApplyAudio(); } }
        /// <summary>Music muted, the slider kept (PlayerPrefs cm.audio.muteMusic, default off).</summary>
        public static bool MuteMusic { get => GetB(MuteMusicKey, false); set { SetB(MuteMusicKey, value); ApplyAudio(); } }
        /// <summary>Sound effects muted, the slider kept (PlayerPrefs cm.audio.muteEffects, default off).</summary>
        public static bool MuteEffects { get => GetB(MuteEffectsKey, false); set { SetB(MuteEffectsKey, value); ApplyAudio(); } }
        /// <summary>Everything silent while another window has the focus (PlayerPrefs cm.audio.muteInBackground, default off).</summary>
        public static bool MuteInBackground { get => GetB(MuteInBackgroundKey, false); set { SetB(MuteInBackgroundKey, value); ApplyAudio(); } }
        /// <summary>b15: the announcer's voice level, 0..1 on top of EFFECTS (PlayerPrefs cm.audio.announcer, default 1).</summary>
        public static float AnnouncerVolume { get => GetF(AnnouncerKey, 1f); set => SetF(AnnouncerKey, Mathf.Clamp01(value)); }
        /// <summary>b15: LESS SOUND (PlayerPrefs cm.audio.lessSound, default off): only your own sounds, threats and the big
        /// moments from the crowd, no birds, and the score's rhythm stem at 60%.</summary>
        public static bool LessSound { get => GetB(LessSoundKey, false); set => SetB(LessSoundKey, value); }

        /// <summary>
        /// The colour-blind team palette (blue / amber instead of cyan / coral) on HUD, rings and team text (PlayerPrefs
        /// cm.access.colourBlindTeams, default off). Mirrored into CMTokens.ColourBlindTeams, which every view reads.
        /// </summary>
        public static bool ColourBlindTeams
        {
            get => GetB(ColourBlindTeamsKey, false);
            set
            {
                SetB(ColourBlindTeamsKey, value);
                CriticalMass.Runtime.Hud.Style.CMTokens.ColourBlindTeams = value;
            }
        }

        static bool _appFocused = true;

        /// <summary>The window gained or lost the focus (CursorAutoHide reports it each frame); re-applies the mix on a change.</summary>
        public static void SetAppFocused(bool focused)
        {
            if (_appFocused == focused) return;
            _appFocused = focused;
            ApplyAudio();
        }

        /// <summary>
        /// The linear volumes actually played: the sliders, with the two mutes and the background mute applied. Pure, so the
        /// tests pin it without a mixer.
        /// </summary>
        public static (float master, float music, float effects) Mix(float master, float music, float effects,
            bool muteMusic, bool muteEffects, bool muteInBackground, bool focused)
        {
            if (muteInBackground && !focused) master = 0f;
            return (Mathf.Clamp01(master), muteMusic ? 0f : Mathf.Clamp01(music), muteEffects ? 0f : Mathf.Clamp01(effects));
        }

        // ---- game ----
        /// <summary>Camera shake allowed: ShakeScale above 0 (cm.shake is kept in step for older readers).</summary>
        public static bool CameraShake
        {
            // The ACCESS amount decides once it exists; before that the older on/off key does (default off on a fresh install).
            get => CmPrefs.HasKey(ShakeScaleKey) ? ShakeScale > 0f : GetB(ShakeKey, false);
            set => ShakeScale = value ? 1f : 0f;
        }

        /// <summary>The shake steps the settings page cycles through, in screen order (off is the default).</summary>
        public static readonly float[] ShakeSteps = { 0f, 0.5f, 1f };

        /// <summary>
        /// Camera shake strength 0..1, stored as the int amount 0..100 (default 0: off). CameraShake reads it; ReduceMotion
        /// overrides it to 0 in FeelGate. Writing it keeps the older on/off flag cm.shake in step.
        /// </summary>
        public static float ShakeScale
        {
            get => Mathf.Clamp(CmPrefs.GetInt(ShakeScaleKey, 0), 0, 100) / 100f;
            set
            {
                int v = Mathf.Clamp(Mathf.RoundToInt(value * 100f), 0, 100);
                CmPrefs.SetInt(ShakeKey, v > 0 ? 1 : 0);
                CmPrefs.SetInt(ShakeScaleKey, v);
                Save();
            }
        }

        /// <summary>INTENSE FLASHING opted into (default off).</summary>
        public static bool IntenseFlashing { get => GetB(IntenseFlashingKey, false); set => SetB(IntenseFlashingKey, value); }
        /// <summary>The safe flash look is in force: true unless the player opted into intense flashing (b15: the default).
        /// Setting it writes the opt-in key (true = intense off).</summary>
        public static bool ReduceFlashing { get => !IntenseFlashing; set => IntenseFlashing = !value; }
        public static bool ReduceMotion { get => GetB(ReduceMotionKey, false); set => SetB(ReduceMotionKey, value); }
        public static bool IntroAtLaunch { get => GetB(IntroAtLaunchKey, false); set => SetB(IntroAtLaunchKey, value); }
        public static bool IntroSubtitles { get => GetB(IntroSubtitlesKey, true); set => SetB(IntroSubtitlesKey, value); }
        /// <summary>Same setting as ReduceMotion (world reactions' name): sway, springs, launches and the edge flash at 25%.</summary>
        public static bool ReducedMotion { get => ReduceMotion; set => ReduceMotion = value; }
        /// <summary>Floating damage numbers shown.</summary>
        /// <summary>The demo's guide: who you are, a first job, what wins. Every match until the egg hatches.</summary>
        public static bool GuideOn { get => GetB(GuideKey, true); set => SetB(GuideKey, value); }
        public static bool DamageNumbers { get => GetB(DamageNumbersKey, true); set => SetB(DamageNumbersKey, value); }
        /// <summary>px lane C: the hit kick scale (HitKickKey), clamped 0..HitKickMax; tests may pin it with HitKickOverride.</summary>
        public static float HitKickScale
        {
            get => HitKickOverride ?? Mathf.Clamp(GetF(HitKickKey, HitKickDefault), 0f, HitKickMax);
            set => SetF(HitKickKey, Mathf.Clamp(value, 0f, HitKickMax));
        }
        public static float? HitKickOverride;
        /// <summary>Blood effects on: any GORE level but Off (older callers; setting it picks GORE Full or Off).</summary>
        public static bool Blood
        {
            get => Gore != global::CriticalMass.Runtime.View.Effects.GoreLevel.Off;
            set { SetB(BloodKey, value); Gore = value ? global::CriticalMass.Runtime.View.Effects.GoreLevel.Full : global::CriticalMass.Runtime.View.Effects.GoreLevel.Off; }
        }

        /// <summary>
        /// GORE intensity (PlayerPrefs cm.gore). b15 safe defaults (owner-approved 2026-11-17; the bible's tone is
        /// "competitive chaos without gore"): OFF is the default; REDUCED and FULL stay one settings step away. Migration: the
        /// key is written only when a player changes the setting (a default is never written), so a stored value is an
        /// explicit choice and is kept as it is: a player who chose FULL keeps FULL. Everyone else (no key, or only the old
        /// BLOOD switch) starts at OFF. Read through View.Effects.GoreGate.Current; CombatFx applies a change live.
        /// </summary>
        public static global::CriticalMass.Runtime.View.Effects.GoreLevel Gore
        {
            get
            {
                if (CmPrefs.HasKey(GoreKey))
                {
                    int v = CmPrefs.GetInt(GoreKey, 2);
                    return v <= 0 ? global::CriticalMass.Runtime.View.Effects.GoreLevel.Off : v == 1 ? global::CriticalMass.Runtime.View.Effects.GoreLevel.Reduced : global::CriticalMass.Runtime.View.Effects.GoreLevel.Full;
                }
                return global::CriticalMass.Runtime.View.Effects.GoreGate.DefaultLevel;
            }
            set { CmPrefs.SetInt(GoreKey, (int)value); CmPrefs.Save(); }
        }
        /// <summary>
        /// "Movement assist" (cm.moveAssist, default on): one direction key follows a bridge it points along (within 50
        /// degrees) and a blocked move slides along corners and rails (Input.MoveAssist).
        /// </summary>
        public static bool MovementAssist { get => GetB(MoveAssistKey, true); set => SetB(MoveAssistKey, value); }
        /// <summary>
        /// "Keys follow the map" (cm.keysFollowMap, default off): W, A, S and D move along the map's grid axes instead
        /// of screen up, left, down and right. The controller stick stays screen-relative.
        /// </summary>
        public static bool KeysFollowMap { get => GetB(KeysFollowMapKey, false); set => SetB(KeysFollowMapKey, value); }
        /// <summary>b16 "Cancel button (feint)" (cm.cancelButton, default on): with it off this player's cancel presses never reach
        /// the sim (HumanInputState.CancelButton). The rule itself (CombatFeelConfig.CancelEnabled) is in the match config.</summary>
        public static bool CancelButton { get => GetB(CancelButtonKey, true); set => SetB(CancelButtonKey, value); }
        /// <summary>A low view (third or first person) is chosen: the "low view on" switch, kept for the ground view's
        /// callers and older saves. Turning it on brings back the last low view (third person if none was chosen).</summary>
        public static bool GroundCamera { get => GetB(GroundCameraKey, false); set => SetB(GroundCameraKey, value); }

        /// <summary>The play view. An older save with only the ground-camera switch on reads as third person.</summary>
        public static CriticalMass.Runtime.Camera.CameraView CameraView
        {
            get
            {
                // The ground-camera key stays the "low view on" switch (older saves and tests use it); the view key says which.
                if (!GetB(GroundCameraKey, false)) return CriticalMass.Runtime.Camera.CameraView.TopDown;
                // b16: with FollowCamera.FirstPersonEnabled off (the demo default) a stored first person reads as third person
                return CmPrefs.GetInt(CameraViewKey, 1) == 2 && CriticalMass.Runtime.Camera.FollowCamera.FirstPersonEnabled
                    ? CriticalMass.Runtime.Camera.CameraView.FirstPerson : CriticalMass.Runtime.Camera.CameraView.ThirdPerson;
            }
            set
            {
                // lane C fix round (review defect 12, the owner's ruling: first person is hidden): with the switch off the
                // setter refuses FirstPerson and stores THIRD PERSON, so nothing can ask for a view the game does not give.
                if (value == CriticalMass.Runtime.Camera.CameraView.FirstPerson && !CriticalMass.Runtime.Camera.FollowCamera.FirstPersonEnabled)
                    value = CriticalMass.Runtime.Camera.CameraView.ThirdPerson;
                if (value != CriticalMass.Runtime.Camera.CameraView.TopDown) CmPrefs.SetInt(CameraViewKey, (int)value);
                SetB(GroundCameraKey, value != CriticalMass.Runtime.Camera.CameraView.TopDown);
            }
        }

        /// <summary>Manual camera (off by default): nothing but his hand turns the third-person camera (it re-centres after 3 s). Off =
        /// AUTO: his hand turns it just the same, and it comes round behind the way he walks.</summary>
        public static bool CameraManual { get => GetB(CameraManualKey, false); set => SetB(CameraManualKey, value); }

        /// <summary>fix/px-combat-camera: COMBAT CAMERA on (default) / off; tests may pin it with CombatCameraOverride.</summary>
        public static bool CombatCamera
        {
            get => CombatCameraOverride ?? GetB(CombatCameraKey, true);
            set => SetB(CombatCameraKey, value);
        }
        public static bool? CombatCameraOverride;

        /// <summary>COMBAT CAMERA strength 0..1 (default 1); tests may pin it with CombatCameraStrengthOverride.</summary>
        public static float CombatCameraStrength
        {
            get => CombatCameraStrengthOverride ?? Mathf.Clamp01(GetF(CombatCameraStrengthKey, 1f));
            set => SetF(CombatCameraStrengthKey, Mathf.Clamp01(value));
        }
        public static float? CombatCameraStrengthOverride;

        /// <summary>Mouse / stick up looks down in the low views (off by default).</summary>
        public static bool CameraInvertY { get => GetB(CameraInvertYKey, false); set => SetB(CameraInvertYKey, value); }

        /// <summary>Camera speed in the low views, 0.25 to 3 (default 1): the hand's own turning, and a little of the follow's.</summary>
        public static float CameraSensitivity
        {
            get => Mathf.Clamp(CmPrefs.GetInt(CameraSensKey, 100), 25, 300) / 100f;
            set { CmPrefs.SetInt(CameraSensKey, Mathf.Clamp(Mathf.RoundToInt(value * 100f), 25, 300)); CmPrefs.Save(); }
        }

        /// <summary>How far away the view from above is, -1 near to 1 far, 0 = the middle (Camera/ViewZoom).</summary>
        public static double ViewDistance
        {
            get => Mathf.Clamp(CmPrefs.GetInt(ViewDistanceKey, 0), -100, 100) / 100.0;
            set { CmPrefs.SetInt(ViewDistanceKey, Mathf.Clamp(Mathf.RoundToInt((float)value * 100f), -100, 100)); CmPrefs.Save(); }
        }

        /// <summary>Field of view of the third- and first-person views (degrees, 50 to 90, default 65).</summary>
        public static int CameraFov
        {
            get => Mathf.Clamp(CmPrefs.GetInt(CameraFovKey, CriticalMass.Runtime.Camera.FollowCamera.FovDefault),
                CriticalMass.Runtime.Camera.FollowCamera.FovMin, CriticalMass.Runtime.Camera.FollowCamera.FovMax);
            set { CmPrefs.SetInt(CameraFovKey, Mathf.Clamp(value, CriticalMass.Runtime.Camera.FollowCamera.FovMin, CriticalMass.Runtime.Camera.FollowCamera.FovMax)); CmPrefs.Save(); }
        }

        // ---- video ----
        /// <summary>The frame-rate limit choices in screen order (FramePolicy.CapChoices): 30, 60, 120, 144, 0 = OFF (locked to
        /// the display), -1 = UNLIMITED (vsync off).</summary>
        public static readonly int[] FpsCapOptions = CriticalMass.Runtime.Game.FramePolicy.CapChoices;
        public const int DefaultFpsCap = CriticalMass.Runtime.Game.FramePolicy.DefaultCap;   // perf-smooth-1: OFF (vsync, one frame per refresh)

        /// <summary>
        /// Frame-rate limit (cm.fpsCap): 30, 60, 120, 144, 0 (off: the display's refresh rate) or -1 (unlimited); default 60. Stored here; FrameGovernor
        /// applies it (Reapply on save).
        /// </summary>
        public static int FpsCap
        {
            get
            {
                int v = CmPrefs.GetInt(FpsCapKey, DefaultFpsCap);
                return Array.IndexOf(FpsCapOptions, v) >= 0 ? v : DefaultFpsCap;
            }
            set
            {
                CmPrefs.SetInt(FpsCapKey, Array.IndexOf(FpsCapOptions, value) >= 0 ? value : DefaultFpsCap);
                Save();
                CriticalMass.Runtime.Game.FrameGovernor.Reapply();   // FrameGovernor applies it on the next frame
            }
        }

        /// <summary>Save power in background: 15 fps when the game is not the front window (cm.bgThrottle, default off, DG-51).</summary>
        public static bool BackgroundThrottle { get => GetB(BgThrottleKey, false); set { SetB(BgThrottleKey, value); CriticalMass.Runtime.Game.FrameGovernor.Reapply(); } }

        public static bool FullScreen { get => GetB(FullScreenKey, true); set { SetB(FullScreenKey, value); ApplyVideo(); } }

        /// <summary>
        /// polish-audit-1: stores the window mode the player picked outside Settings (Alt+Enter, the OS full-screen
        /// control) without re-applying video, so Settings and the next launch agree with the screen (FrameGovernor).
        /// </summary>
        public static void RememberFullScreen(bool full)
        {
            if (GetB(FullScreenKey, true) != full) SetB(FullScreenKey, full);
        }
        public static bool VSync { get => GetB(VSyncKey, true); set { SetB(VSyncKey, value); ApplyVideo(); } }

        /// <summary>Quality level index (QualitySettings.names); -1 = Automatic (AutoQuality).</summary>
        public static int Quality
        {
            get => CmPrefs.GetInt(QualityKey, -1);
            set
            {
                CmPrefs.SetInt(QualityKey, value);
                Save();
                CriticalMass.Runtime.Game.FrameGovernor.ChooseQuality(value);
                ApplyVideo();
            }
        }

        /// <summary>The stored resolution, or (0, 0) for "the current one".</summary>
        public static Vector2Int Resolution
        {
            get => new Vector2Int(CmPrefs.GetInt(WidthKey, 0), CmPrefs.GetInt(HeightKey, 0));
            set
            {
                CmPrefs.SetInt(WidthKey, value.x);
                CmPrefs.SetInt(HeightKey, value.y);
                Save();
                ApplyVideo();
            }
        }

        /// <summary>Distinct screen sizes the display offers, smallest first, always including the current size.</summary>
        public static List<Vector2Int> ResolutionOptions()
        {
            var list = new List<Vector2Int>();
            foreach (UnityEngine.Resolution r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (!list.Contains(v)) list.Add(v);
            }
            var cur = new Vector2Int(Screen.width, Screen.height);
            if (!list.Contains(cur)) list.Add(cur);
            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }

        /// <summary>Linear 0..1 to mixer decibels (0 = -80 dB, 1 = 0 dB).</summary>
        public static float ToDecibels(float linear) => linear <= 0.0001f ? -80f : Mathf.Max(-80f, 20f * Mathf.Log10(linear));

        static AudioMixer _mixer;
        static bool _mixerLooked;

        /// <summary>The game's mixer (Resources/Audio/CMMixer), or null when it is missing.</summary>
        public static AudioMixer Mixer
        {
            get
            {
                if (!_mixerLooked)
                {
                    _mixerLooked = true;
                    _mixer = Resources.Load<AudioMixer>(MixerResource);
                }
                return _mixer;
            }
        }

        /// <summary>The mixer group new music sources should use (null without the mixer).</summary>
        public static AudioMixerGroup MusicGroup => Group("Music");
        /// <summary>The mixer group new sound effect sources should use (null without the mixer).</summary>
        public static AudioMixerGroup EffectsGroup => Group("Effects");

        static AudioMixerGroup Group(string name)
        {
            AudioMixer m = Mixer;
            if (m == null) return null;
            AudioMixerGroup[] g = m.FindMatchingGroups(name);
            return g != null && g.Length > 0 ? g[0] : null;
        }

        /// <summary>Pushes the volumes to the mixer (or the listener when there is no mixer).</summary>
        public static void ApplyAudio()
        {
            if (!Application.isPlaying) return;   // edit mode (tests): never touch the mixer asset or the editor's listener
            AudioMixer m = Mixer;
            (float master, float music, float effects) = Mix(MasterVolume, MusicVolume, EffectsVolume, MuteMusic, MuteEffects, MuteInBackground, _appFocused);
            if (m != null)
            {
                m.SetFloat(MasterParam, ToDecibels(master));
                m.SetFloat(MusicParam, ToDecibels(music));
                m.SetFloat(EffectsParam, ToDecibels(effects));
                AudioListener.volume = 1f;
            }
            else AudioListener.volume = master;
        }

        /// <summary>True where the window may be changed (player builds; never the editor, batch mode or tests).</summary>
        public static bool CanChangeWindow => !Application.isEditor && !Application.isBatchMode;

        /// <summary>Applies quality, vertical sync, resolution and window mode (player builds only).</summary>
        public static void ApplyVideo()
        {
            // Never in the editor: QualitySettings changes there edit ProjectSettings/QualitySettings.asset.
            if (!CanChangeWindow) return;
            // The quality level, vertical sync and the frame limit are FrameGovernor's alone (it applies them on its next frame).
            CriticalMass.Runtime.Game.FrameGovernor.Reapply();
            Vector2Int r = ClampedResolution(Resolution, Display.main.systemWidth, Display.main.systemHeight);
            int w = r.x > 0 ? r.x : Screen.width, h = r.y > 0 ? r.y : Screen.height;
            // DG-52: borderless fullscreen-window or a window, never exclusive fullscreen or a display-mode change; the
            // governor spaces changes at least 1 s apart.
            FullScreenMode mode = FullScreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (w != Screen.width || h != Screen.height || Screen.fullScreenMode != mode) CriticalMass.Runtime.Game.FrameGovernor.RequestWindow(w, h, mode);
        }

        /// <summary>DG-52: a saved size larger than the display shrinks to fit it (aspect kept); (0, 0) stays "current".</summary>
        public static Vector2Int ClampedResolution(Vector2Int saved, int displayW, int displayH)
        {
            if (saved.x <= 0 || saved.y <= 0) return saved;
            (int w, int h) = CriticalMass.Runtime.Game.FramePolicy.ClampToNative(saved.x, saved.y, displayW, displayH);
            return new Vector2Int(w, h);
        }

        /// <summary>Applies every stored setting (boot).</summary>
        public static void ApplyAll()
        {
            CriticalMass.Runtime.Hud.Style.CMTokens.ColourBlindTeams = ColourBlindTeams;
            ApplyAudio();
            ApplyVideo();
        }

        /// <summary>Restores every default (deletes the stored keys) and applies them.</summary>
        public static void ResetAll()
        {
            for (int i = 0; i < AllKeys.Length; i++) CmPrefs.DeleteKey(AllKeys[i]);
            Save();
            Flush();
            CriticalMass.Runtime.Game.FrameGovernor.ChooseQuality(-1);
            ApplyAll();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplyOnBoot()
        {
            _mixerLooked = false;
            _mixer = null;
            Application.quitting -= OnQuit;
            Application.quitting += OnQuit;
            CheckPrefsVersion();
            if (Application.isBatchMode) return;   // gates and tests keep the project's settings
            if (CriticalMass.Runtime.Game.GamePaths.IsolatedRun) return;   // a -dataDir measurement run keeps its own window and quality
            ApplyAll();
        }

        static void OnQuit() => Flush();

        /// <summary>DG-53: stamps cm.prefsVersion; a newer format (a later build ran) is kept and logged, never misread.</summary>
        static void CheckPrefsVersion()
        {
            int v = CmPrefs.GetInt(PrefsVersionKey, 0);
            if (v == PrefsVersion) return;
            if (v > PrefsVersion)
            {
                Debug.LogWarning($"[CM.Settings] settings were saved by a newer build (format {v}); reading what this build knows");
                return;
            }
            // The very first run starts at half volume; a machine that has played before, or has a volume, keeps what it has.
            // Recordings, gates and tests stay at the project's level.
            if (StartsQuiet(v, CmPrefs.HasKey(MasterKey)) && !Application.isBatchMode && !CriticalMass.Runtime.Game.GamePaths.IsolatedRun)
                CmPrefs.SetFloat(MasterKey, FirstRunVolume);
            CmPrefs.SetInt(PrefsVersionKey, PrefsVersion);
            _dirty = true;
        }

        public const float FirstRunVolume = 0.5f;
        /// <summary>Nothing was ever saved here and nobody chose a volume (pure).</summary>
        public static bool StartsQuiet(int savedFormat, bool hasVolume) => savedFormat == 0 && !hasVolume;

        static float GetF(string k, float d) => CmPrefs.GetFloat(k, d);
        static bool GetB(string k, bool d) => CmPrefs.GetInt(k, d ? 1 : 0) != 0;

        static void SetF(string k, float v)
        {
            CmPrefs.SetFloat(k, v);
            Save();
        }

        static void SetB(string k, bool v)
        {
            CmPrefs.SetInt(k, v ? 1 : 0);
            Save();
        }

        static bool _dirty;

        /// <summary>Disk writes of the settings since boot (DG-53 test: 100 volume changes, 0 saves until the page closes).</summary>
        public static int SaveCount { get; private set; }

        /// <summary>true while a change waits for Flush.</summary>
        public static bool Dirty => _dirty;

        /// <summary>The last save failure, or null.</summary>
        public static string LastSaveError { get; private set; }

        /// <summary>DG-53: a change is kept in memory and marked; it reaches the disk when the page closes (Flush), not per tick.</summary>
        static void Save()
        {
            _dirty = true;
            Changed?.Invoke();
        }

        /// <summary>
        /// Writes pending changes to disk: the settings page and pause menu call it when they close, and the game at quit.
        /// Returns false (and shows "Settings could not be saved") when the write failed.
        /// </summary>
        public static bool Flush()
        {
            if (!_dirty) return true;
            if (CriticalMass.Runtime.Game.GamePaths.IsolatedRun)
            {
                _dirty = false;   // a -dataDir measurement run never writes the player's saved settings
                return true;
            }
            try
            {
                CmPrefs.SetInt(PrefsVersionKey, PrefsVersion);
                CmPrefs.Save();
                _dirty = false;
                SaveCount++;
                LastSaveError = null;
                return true;
            }
            catch (Exception e)
            {
                LastSaveError = e.Message;
                Debug.LogError($"[CM.Settings] settings could not be saved: {e.Message}");
                CriticalMass.Runtime.Game.FrameGovernor.ShowNotice("Settings could not be saved.");
                return false;
            }
        }
    }
}
