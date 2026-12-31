using System;
using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Anim
{
    /// <summary>
    /// Demo tools, lane 5: the drawing half of "every attack has three beats" in a sandbox match. No numbers here: the times are
    /// FeelDemoConfig and the looks are FeelLook, both in Sim/Demo/DemoHooks.Feel.cs. Off (a normal match) nothing here runs.
    /// </summary>
    public static class HitFeelDemo
    {
        /// <summary>The match on screen is a sandbox match (CombatFx sets it every tick; the hit star's size reads it).</summary>
        public static bool Active { get; private set; }

        /// <summary>The panel's STEERING HELP switch; starts from FeelDemoConfig.MovementAssist in every new match.</summary>
        public static bool SteeringHelp;
        static World _seen;

        public static bool On(World w) => w != null && w.Demo != null;
        public static bool On(GameConfig c) => c != null && c.Depth.Demo != null && c.Depth.Demo.On;

        /// <summary>Statics outlive a play session when the domain is not reloaded.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() { Active = false; SteeringHelp = false; _seen = null; }

        public static float BurstSizeScale => Active ? (float)FeelLook.BurstSizeShare : 1f;
        /// <summary>SoundFeed: the whoosh on the press. FxScene: the fan's filling and outline. All 1 in a normal match.</summary>
        public static float PressGain(World w) => On(w) ? (float)FeelLook.PressGainShare : 1f;
        public static float FanFill => Active ? (float)FeelLook.FanFillShare : 1f;
        public static float FanEdge => Active ? (float)FeelLook.FanEdgeShare : 1f;
        public static double BurstLifeScale => Active ? FeelLook.BurstLifeShare : 1.0;

        /// <summary>Once per sim tick (CombatFx): the switch, and the swish of every weapon that starts forward on this tick.</summary>
        public static void OnTick(World w)
        {
            Active = On(w);
            if (!Active) { _seen = null; return; }
            if (!ReferenceEquals(_seen, w)) { _seen = w; SteeringHelp = w.Config.Depth.Demo.Feel.MovementAssist; }
            if (!(FeelLook.SwishGain > 0)) return;
            double perSecond = w.Config.SimHz * w.Dur.Pace;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (!a.Alive || !a.SwingPending) continue;
                int strike = Math.Max(1, (int)Math.Round(FeelBeat.StrikeOf(a.SwingWindup / perSecond) * perSecond));
                if (w.Tick != a.SwingTick + a.SwingWindup - strike) continue;
                CombatSoundHooks.Play(Swish(a.Cls), w.X[i], w.Z[i], false, (float)FeelLook.SwishGain, SwishPitch(w, a.Cls));
            }
        }

        static CombatCue Swish(ClassId c) => c == ClassId.Builder || c == ClassId.Warrior ? CombatCue.SwingHeavy
            : c == ClassId.Miner || c == ClassId.Farmer ? CombatCue.SwingMid : CombatCue.SwingLight;

        /// <summary>Slow classes swish low, quick ones high: the wind-up of this class between the slowest and the quickest.</summary>
        static float SwishPitch(World w, ClassId c)
        {
            double lo = double.PositiveInfinity, hi = 0;
            FeelSwing[] s = w.Config.Depth.Demo.Feel.Swings;
            for (int k = 0; k < s.Length; k++) { lo = Math.Min(lo, s[k].WindupSeconds); hi = Math.Max(hi, s[k].WindupSeconds); }
            double u = hi > lo ? (s[(int)c].WindupSeconds - lo) / (hi - lo) : 0.5;
            return (float)(FeelLook.SwishPitchQuick + (FeelLook.SwishPitchSlow - FeelLook.SwishPitchQuick) * u);
        }

        /// <summary>The row of FeelLook.Swings an action uses: the class's swing, the mend or the TNT throw.</summary>
        public static FeelSwingLook Look(ClassId cls, byte cast) =>
            FeelLook.Swings[cast == FeelCast.Mend ? FeelLook.MendRow : cast == FeelCast.Throw ? FeelLook.ThrowRow : (int)cls];

        /// <summary>The clip under a sandbox attack: the look table's, when it names one this model has.</summary>
        public static string SwingClip(ModelView m, GameConfig cfg, ClassId cls, string own)
        {
            if (!On(cfg)) return own;
            string c = Look(cls, FeelCast.None).Clip;
            return !string.IsNullOrEmpty(c) && m.HasClip(c) ? c : own;
        }

        public static string CastClip(ModelView m, byte cast)
        {
            string c = cast == FeelCast.Throw ? ArtMapping.Throw : ArtMapping.Cast;
            return m.HasClip(c) ? c : m.HasClip(ArtMapping.Attack) ? ArtMapping.Attack : null;
        }

        /// <summary>
        /// Pulls the arms, chest and head into the attack's poses, after the clip wrote the bones. Every target is absolute (a
        /// direction in the fighter's own space), and the next evaluation rewrites the bones from the clips, so nothing adds up.
        /// p: FeelPose.V blended for this moment; k: 0..1; tip: the far end of the weapon in handslot space.
        /// </summary>
        public static void Apply(ModelView m, double[] p, float k, Transform slot, Vector3 tip)
        {
            if (k <= 0.001f) return;
            Transform root = m.Transform;
            Vector3 f = root.forward, u = root.up, r = root.right;
            Turn(m.Bone(ModelView.UpperBodyRootBone), 0.5f);
            Turn(m.Bone("chest"), 0.5f);
            Transform head = m.Bone("head");
            if (head != null) head.rotation = Quaternion.AngleAxis(-(float)p[0] * 0.7f * k, u) * head.rotation;   // the eyes stay on the target
            Transform ur = m.Bone("upperarm.r"), lr = m.Bone("lowerarm.r"), hr = m.Bone("hand.r");
            Aim(ur, lr, 3);
            Aim(lr, hr, 5);
            if (hr != null && slot != null && tip.sqrMagnitude > 1e-6f) AimVector(hr, slot.TransformPoint(tip) - slot.position, 7);
            Transform ul = m.Bone("upperarm.l"), ll = m.Bone("lowerarm.l"), hl = m.Bone("hand.l");
            Aim(ul, ll, 9);
            Aim(ll, hl, 11);

            void Turn(Transform bone, float share)
            {
                if (bone == null) return;
                float s = share * k;
                Quaternion q = Quaternion.AngleAxis((float)p[0] * s, u) * Quaternion.AngleAxis((float)p[1] * s, r) * Quaternion.AngleAxis(-(float)p[2] * s, f);
                bone.rotation = q * bone.rotation;
            }

            void Aim(Transform bone, Transform child, int at)
            {
                if (bone != null && child != null) AimVector(bone, child.position - bone.position, at);
            }

            void AimVector(Transform bone, Vector3 now, int at)
            {
                if (now.sqrMagnitude < 1e-8f) return;
                float side = (float)p[at] * Mathf.Deg2Rad, up = (float)p[at + 1] * Mathf.Deg2Rad;
                Vector3 want = (f * Mathf.Cos(side) + r * Mathf.Sin(side)) * Mathf.Cos(up) + u * Mathf.Sin(up);
                Quaternion to = Quaternion.FromToRotation(now, want) * bone.rotation;
                bone.rotation = Quaternion.Slerp(bone.rotation, to, k);
            }
        }
    }

    /// <summary>
    /// Steering help off in a sandbox match. HumanInputSource (order -100) copies the saved setting into the input state; this runs
    /// right after it and before the sim takes the frame, and never touches the player's saved setting. CombatFx adds it.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public sealed class HitFeelSteering : MonoBehaviour
    {
        HumanInputSource _source;

        void Awake() => _source = GetComponent<HumanInputSource>();

        void Update()
        {
            if (!HitFeelDemo.Active) return;
            if (_source == null) _source = FindFirstObjectByType<HumanInputSource>();
            if (_source != null) _source.State.MovementAssist = HitFeelDemo.SteeringHelp;
        }
    }
}
