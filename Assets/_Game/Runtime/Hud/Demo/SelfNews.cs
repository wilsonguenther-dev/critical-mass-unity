using CriticalMass.Runtime.Menus;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// What a newcomer did or what was done to him, said in one line when it happens, because a number or a picture alone left him guessing: that the egg ate what he gave it,
    /// what the shield he raised is good for and that it comes back, and who knocked him out once he stands in his base again. Words pure; only Tick and Ate say them.
    /// </summary>
    public static class SelfNews
    {
        public const string ShieldUp = "Shield up: blocks hits from the front";
        public const float EggSeconds = 2.6f, ShieldSeconds = 3.2f, BackSeconds = 4f;
        /// <summary>Two meals so close together are one (match seconds): a load of two kinds arrives as two.</summary>
        public const double OneMeal = 1;

        public static string EggAte(int units) => "The egg ate " + units;
        public static string ShieldDown(int seconds) => seconds > 0 ? "Shield gone: back in " + seconds + (seconds == 1 ? " second" : " seconds") : "Shield ready again";

        /// <summary>Who or what it was, for the moment he is back: the board that said so may have been up while he looked away. Null when nobody knows.</summary>
        /// <param name="near">hunt 4 (H2): he leapt and comes back beside the spot (DemoHooks.BackBeside, read as he goes over).</param>
        public static string Back(int killer, DamageCause cause, string who, bool near = false)
        {
            if (KnockedOutWords.ByFighter(killer, cause) || KnockedOutWords.ByKaiju(cause)) return who + " knocked you out. You are back";
            if (cause == DamageCause.Fall && killer < 0 && killer != Damage.KaijuSource && near) return "You are back near the edge";
            return cause == DamageCause.Fall ? "You fell. You are back" : cause == DamageCause.Crush ? "A pillar fell on you. You are back" : null;
        }

        /// <summary>The first shield of a match: one line when it goes up, one when it is used up.</summary>
        public struct ShieldWatch
        {
            bool _up, _toldUp, _toldDown;

            /// <summary>1 = it went up just now, 2 = it is used up, for the first time each; else 0.</summary>
            public int Step(bool warrior, double left)
            {
                bool up = warrior && left > 0, was = _up;
                _up = up;
                if (up && !was && !_toldUp) { _toldUp = true; return 1; }
                if (!up && was && warrior && !_toldDown) { _toldDown = true; return 2; }
                return 0;
            }
        }

        static World _for;
        static int _tick, _ate;
        static double _ateAt;
        static ShieldWatch _shield;
        static string _outBy;
        static bool _out;

        static void Mine(World w)
        {
            if (!ReferenceEquals(w, _for) || w.Tick < _tick) ResetStatics();
            _for = w;
            _tick = w.Tick;
        }

        internal static void Tick(World w, int me)
        {
            Mine(w);
            if (me < 0 || me >= w.ActorCount || w.Match.Phase != MatchPhase.Playing) return;
            Actor a = w.Actors[me];
            int shield = _shield.Step(a.Cls == ClassId.Warrior && a.Alive, a.AbilityActive);
            if (shield == 1) DemoMessages.Say(ShieldUp, Urgency.Answer, ShieldSeconds);
            else if (shield == 2)
            {
                DemoMessages.Drop(ShieldUp);
                // the number that stands on the picture of his shield in this moment
                DemoMessages.Say(ShieldDown(Mathf.CeilToInt((float)a.AbilityCd)), Urgency.Answer, ShieldSeconds);
            }
            if (!a.Alive)
            {
                if (_out) return;
                _out = true;
                int by = a.LastAttacker >= 0 && a.LastAttacker < w.ActorCount ? a.LastAttacker : -1;
                _outBy = Back(by, a.LastCause, KnockedOutWords.Who(by, a.LastCause, by >= 0 ? w.Actors[by].Team : a.Team, by >= 0 ? w.Actors[by].Cls : a.Cls),
                    DemoHooks.BackBeside(w, me));
            }
            else if (_out)
            {
                _out = false;
                DemoMessages.Say(_outBy, Urgency.Tip, BackSeconds);
            }
        }

        /// <summary>The egg took units from him, by hand or from a throw that came down in it.</summary>
        internal static void Ate(World w, int units)
        {
            if (units <= 0) return;
            Mine(w);
            if (_ate > 0 && w.Match.Time - _ateAt < OneMeal)
            {
                DemoMessages.Drop(EggAte(_ate));
                _ate += units;
            }
            else _ate = units;
            _ateAt = w.Match.Time;
            DemoMessages.Say(EggAte(_ate), Urgency.Answer, EggSeconds, Ui.UiIcons.EggFor(Ui.UiIcons.Egg, View.Art.NewKaijuEgg.Purple(w)));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _for = null;
            _tick = _ate = 0;
            _ateAt = 0;
            _shield = default;
            _outBy = null;
            _out = false;
        }
    }
}
