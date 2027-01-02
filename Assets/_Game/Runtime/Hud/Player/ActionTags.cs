using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Hud.Player
{
    /// <summary>
    /// Plan items 13, 16, 18, 28 (P2 "a blocked hit says why", P6 "every button does something"): one word system for
    /// what my press did when it did not do what I wanted, shown WHERE it happened (WorldWords pills):
    /// my swing reached a body and dealt nothing or less (HitBlocked): IMMUNE / PROTECTED / DODGED / WARD / BLOCKED (a wall
    /// between) / SHIELD -N / TOO CLOSE -N, on the target; my wind-up was cancelled by a stagger (AttackCancel): SWING STOPPED,
    /// on me; a press the sim could not act on (ActionRefused, and the older per-system refusals OreMined &lt; 0, WallBuilt
    /// &lt; 0, DeliverRefused, JumpRefused, BridgeRepaired -2): the reason in plain words per button and class, on me; my
    /// feint: FEINT. Only the local player's events. One identical word a second at most.
    /// The wording tables are pure and public so the tests prove every PlayerReasons code has words (PxHudTagTests).
    /// </summary>
    public sealed class ActionTags
    {
        public const float Seconds = 1.1f, RefusalSeconds = 1.6f, TargetLift = 2.1f, SelfLift = 2.35f;
        /// <summary>S2's new HitBlocked code for the Farmer's point-blank glancing blow (TOO CLOSE). Read by name at run
        /// time from PlayerReasons when it lands (lane S2); until then this value. See FINDINGS "Needs from other lanes".</summary>
        public static readonly int BlockedGlancing = ReasonCode("BlockedGlancing", 8);
        // Lane S2's other new codes, keyed by NUMBER so the words exist before and after the combine (S2 67b56400).
        /// <summary>Lane S1's CriticalHit kinds (Value of the view-only event; lead's call 12).</summary>
        public const int CritCounter = 1, CritPunish = 2, CritBackHit = 3;

        /// <summary>The critical word: mine = I dealt it (on the target), else I took it (on me). Unknown kinds fall back.</summary>
        public static string CriticalWords(int kind, bool mine)
        {
            switch (kind)
            {
                case CritCounter: return mine ? "COUNTER!" : "COUNTERED";
                case CritPunish: return mine ? "PUNISH!" : "PUNISHED";
                case CritBackHit: return mine ? "BACK HIT!" : "HIT FROM BEHIND";
                default: return mine ? "CRITICAL!" : "CRITICAL HIT";
            }
        }

        public const int ButtonStationBuy = 8, RefusedCarrying = 11, RefusedInAir = 12, RefusedRuleOff = 13, WorldGather = 10;

        /// <summary>A PlayerReasons constant by name (fallback when the lane that adds it has not merged yet).</summary>
        public static int ReasonCode(string name, int fallback)
        {
            System.Reflection.FieldInfo f = typeof(PlayerReasons).GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            return f != null && f.IsLiteral && f.FieldType == typeof(int) ? (int)f.GetRawConstantValue() : fallback;
        }

        // ------------------------------------------------------------------ words (pure)

        /// <summary>The word for a HitBlocked code; amount = damage lost (SHIELD / TOO CLOSE show it when over 0).</summary>
        public static string BlockedWords(int code, int amount)
        {
            switch (code)
            {
                case PlayerReasons.BlockedSpawnProtect: return "PROTECTED";
                case PlayerReasons.BlockedDodge: return "DODGED";
                case PlayerReasons.BlockedWard: return "WARD";
                case PlayerReasons.BlockedWall: return "WALL IN THE WAY";
                case PlayerReasons.BlockedPassive: return "IMMUNE";
                case PlayerReasons.BlockedImmune: return "IMMUNE";
                case PlayerReasons.BlockedShield: return Blocked;   // review fix (defect 6): a shield that takes the hit says BLOCKED
                case PlayerReasons.BlockedGuard: return Blocked;    // class moves T2-1 (lane 6): a frontal guard cut the hit
                case PlayerReasons.BlockedParried: return ParryWord;   // class moves T2-1: the parry negated it (large, see OnDefended)
                case PlayerReasons.BlockedAir: return AirborneWord;    // class moves T2-7: the swing passed under a jump
            }
            if (code == BlockedGlancing) return TooClose;   // review fix (defect 15): small and once per target per 2 s, no number
            // a code appended later (lane DM's dodge report, ...): worded by its constant's name, never an exception
            string name = BlockedName(code);
            if (name != null)
            {
                if (name.IndexOf("Dodg", System.StringComparison.OrdinalIgnoreCase) >= 0) return Dodged;
                if (name.IndexOf("Parr", System.StringComparison.OrdinalIgnoreCase) >= 0) return "PARRIED";
                if (name.IndexOf("Glanc", System.StringComparison.OrdinalIgnoreCase) >= 0) return TooClose;
            }
            return Blocked;
        }

        /// <summary>The demo says whose blow it was: one word over two fighters left a newcomer guessing.</summary>
        public const string HeBlocked = "BLOCKED YOUR HIT", IBlocked = "YOU BLOCKED IT";
        public static string Whose(string word, bool demo, bool mine) => !demo || word != Blocked ? word : mine ? IBlocked : HeBlocked;

        public const string Blocked = "BLOCKED", Dodged = "DODGED", TooClose = "TOO CLOSE";
        public const float GlanceRepeat = 2f;
        /// <summary>In the demo a tag says what to do, in four words at most.</summary>
        public const string StepBack = "STEP BACK A BIT", GoAround = "GO AROUND IT", JumpOver = "JUMP OVER IT";

        /// <summary>A blow from too near, which hit for less. mine: I struck it. The demo tells the striker what to do, and says nothing to the one who was hit: "too close" was no help to him. Pure.</summary>
        public static string GlanceWords(bool demo, bool mine) => !demo ? TooClose : mine ? StepBack : null;

        /// <summary>The answer to a swing at something that stands (word: SolidWord). In the demo bare rock says how to get past it, and in a fight nothing: there the blow was meant for somebody. Pure.</summary>
        public static string SolidAnswer(string word, bool low, bool demo, bool fight) => !demo || word != CantBreak ? word : fight ? null : low ? JumpOver : GoAround;

        static System.Collections.Generic.Dictionary<int, string> _blockedNames;
        /// <summary>The PlayerReasons Blocked* constant with this value (null when none), read once by reflection.</summary>
        public static string BlockedName(int code)
        {
            if (_blockedNames == null)
            {
                _blockedNames = new System.Collections.Generic.Dictionary<int, string>();
                foreach (System.Reflection.FieldInfo f in typeof(PlayerReasons).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
                    if (f.IsLiteral && f.FieldType == typeof(int) && f.Name.StartsWith("Blocked") && !_blockedNames.ContainsKey((int)f.GetRawConstantValue()))
                        _blockedNames[(int)f.GetRawConstantValue()] = f.Name;
            }
            return _blockedNames.TryGetValue(code, out string n) ? n : null;
        }

        /// <summary>True when a HitBlocked code is my own defence working (a dodge or a shield): worth a word over me.</summary>
        public static bool IsDefence(int code)
        {
            if (code == PlayerReasons.BlockedDodge || code == PlayerReasons.BlockedShield) return true;
            // class moves (lane 6): my guard, my parry and my jump over a swing are my defence working too
            if (code == PlayerReasons.BlockedGuard || code == PlayerReasons.BlockedParried || code == PlayerReasons.BlockedAir) return true;
            string n = BlockedName(code);
            return n != null && (n.IndexOf("Dodg", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Parr", System.StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>The name of a PlayerReasons.Button* code.</summary>
        public static string ButtonWords(int button)
        {
            switch (button)
            {
                case PlayerReasons.ButtonAttack: return "ATTACK";
                case PlayerReasons.ButtonAbility: return "SKILL";
                case PlayerReasons.ButtonDigPlace: return "DIG";
                case PlayerReasons.ButtonInteract: return "USE";
                case PlayerReasons.ButtonDodge: return "DASH";
                case PlayerReasons.ButtonCancel: return "CANCEL";
                case PlayerReasons.ButtonJump: return "JUMP";
                case ButtonStationBuy: return "UPGRADE";
                case PlayerReasons.ButtonGuard: return "GUARD";
                default: return "PRESS";
            }
        }

        /// <summary>The plain reason for an ActionRefused (button, why) for a class; cooldown = seconds left (0 unknown).</summary>
        public static string RefusalWords(int button, int why, ClassId cls, int cooldown)
        {
            bool dig = button == PlayerReasons.ButtonDigPlace;
            bool builder = cls == ClassId.Builder;
            switch (why)
            {
                case PlayerReasons.RefusedCooldown: return Cooldown(cooldown);
                case PlayerReasons.RefusedNoTarget:
                    if (dig && cls == ClassId.Miner) return "NO ORE VEIN HERE";
                    if (dig) return "NOTHING TO DIG HERE";
                    if (cls == ClassId.Healer && (button == PlayerReasons.ButtonAttack || button == PlayerReasons.ButtonAbility)) return "NOBODY TO MEND";
                    if (button == PlayerReasons.ButtonInteract) return "NOTHING TO USE HERE";
                    return "NOTHING IN REACH";
                case PlayerReasons.RefusedNotYourClass:
                    if (dig) return "ONLY MINERS AND BUILDERS DIG";
                    if (button == PlayerReasons.ButtonAbility) return "NO SKILL ON THIS CLASS";
                    return "YOUR CLASS CAN'T DO THAT";
                case PlayerReasons.RefusedNoResource:
                    if (builder || dig) return "NEED WOOD";
                    if (cls == ClassId.Demolitions) return "NO TNT READY";
                    return "NOTHING TO SPEND";
                case PlayerReasons.RefusedBlockedPlace when button == PlayerReasons.ButtonDodge: return "NO ROOM TO DASH";   // lane DM: a dodge into a wall
                case PlayerReasons.RefusedBlockedPlace: return builder || button == PlayerReasons.ButtonAbility ? "CAN'T BUILD HERE" : dig ? "CAN'T DIG HERE" : "NOT HERE";
                case PlayerReasons.RefusedStaggered: return "STAGGERED";
                case PlayerReasons.RefusedCarryFull: return "CARRY FULL";
                case PlayerReasons.RefusedOutOfRange: return "OUT OF RANGE";
                case PlayerReasons.RefusedNothingToCancel: return "NOTHING TO CANCEL";
                case PlayerReasons.RefusedTeamLimit: return "TEAM LIMIT REACHED";
                case RefusedCarrying: return button == PlayerReasons.ButtonDodge ? "CAN'T DASH WHILE CARRYING" : "PUT YOUR LOAD DOWN FIRST";
                case RefusedInAir: return button == PlayerReasons.ButtonDodge ? "CAN'T DASH IN THE AIR" : "ALREADY IN THE AIR";
                case RefusedRuleOff: return button == ButtonStationBuy ? "STATION UPGRADES ARE OFF: THE HUT LEVELS THE TEAM" : "OFF IN THIS MATCH";
                case PlayerReasons.RefusedGuarding: return "LOWER YOUR GUARD FIRST";
                case PlayerReasons.RefusedGliding: return "NOT WHILE GLIDING";
                case PlayerReasons.RefusedLanding: return button == PlayerReasons.ButtonJump ? "JUMP NOT READY" : "LANDING";
                case PlayerReasons.RefusedParryLockout: return "PARRY NOT READY";
                default: return "CAN'T DO THAT NOW";
            }
        }

        /// <summary>Words for the older refusal events, as (words, PlayerReasons.Refused* code for the ledger).</summary>
        public static string OreRefusal(int code, out int reason)
        {
            switch (code)
            {
                case -1: reason = PlayerReasons.RefusedNoTarget; return "NO ORE VEIN HERE";
                case -2: reason = PlayerReasons.RefusedCarryFull; return "CARRY FULL";
                case -3: reason = PlayerReasons.RefusedCarryFull; return "HANDS FULL: DROP YOUR LOAD";
                case -4: reason = PlayerReasons.RefusedTeamLimit; return "HUT AT MAX LEVEL";
                default: reason = PlayerReasons.RefusedStaggered; return "CAN'T MINE RIGHT NOW";
            }
        }

        public static string WallRefusal(int code, out int reason)
        {
            reason = PlayerReasons.RefusedBlockedPlace;
            switch (code)
            {
                case -1: return "OFF THE MAP";
                case -2: return "CAN'T BUILD ON THIS GROUND";
                case -3: return "KEEP THIS SPOT FREE";   // which place it is: WhyNot.Wall
                case -4: return "SOMEONE IS IN THE WAY";
                case -5: reason = PlayerReasons.RefusedNoResource; return "NEED WOOD";
                case -7: return "WOULD BLOCK THE PATH";
                case -8: reason = PlayerReasons.RefusedCooldown; return "TOO FAST";
                case -9: reason = PlayerReasons.RefusedTeamLimit; return "WALL LIMIT REACHED";
                case -10: reason = PlayerReasons.RefusedStaggered; return "CAN'T BUILD WHILE DOWN";
                default: return TerrainHeight.Word(code, null) ?? "CAN'T BUILD HERE";   // too high, level ground only, someone is standing there
            }
        }

        public static string DeliverRefusal(int code) => code == 2 ? "YOUR CLASS CAN'T CORRUPT" : "YOUR CLASS CAN'T FEED THE EGG";
        public static string JumpRefusal(int code) => code == 2 ? "TOO LATE TO JUMP" : "NO ROOM TO LAND";
        /// <summary>lane S3: the words of SimEventType.AutopilotChanged for the local player (Value 1 took over, 0 handed back).</summary>
        public const string AutopilotOn = "Autopilot on: press any key", AutopilotOff = "You have control";
        public const string Interrupted = "SWING STOPPED", Feint = "FEINT", CantBreak = "CAN'T BREAK", OwnWall = "CAN'T BREAK YOUR OWN WALL", MinerBreaks = "THE MINER CAN BREAK THIS", HoldsPath = "THIS BLOCK KEEPS THE PATH OPEN", NeedWoodRepair = "NEED WOOD TO REPAIR";

        static readonly string[] CooldownWords = BuildCooldown();
        static string[] BuildCooldown()
        {
            var a = new string[61];
            a[0] = "ON COOLDOWN";
            for (int i = 1; i < a.Length; i++) a[i] = "ON COOLDOWN " + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + " s";
            return a;
        }
        public static string Cooldown(int seconds) => CooldownWords[Mathf.Clamp(seconds, 0, CooldownWords.Length - 1)];

        static readonly string[] ShieldMinus = new string[200], CloseMinus = new string[200];
        static string Minus(string head, int n)
        {
            string[] cache = head[0] == 'S' ? ShieldMinus : CloseMinus;
            n = Mathf.Clamp(n, 0, cache.Length - 1);
            return cache[n] ?? (cache[n] = head + n.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        // ------------------------------------------------------------------ showing

        readonly WorldWords _words;

        public WorldWords Words => _words;

        public ActionTags(RectTransform world)
        {
            _words = new WorldWords(world, "Action Tag", 8);
        }

        public void Clear() => _words.Clear();

        public void Tick(World w, double alpha, UnityEngine.Camera cam, float scale, float dt) => _words.Tick(w, alpha, cam, scale, dt);

        /// <summary>HitBlocked where I am the attacker (A target, Value code, Radius damage lost).</summary>
        public void OnBlocked(World w, int target, int code, double x, double z, double lost)
        {
            int amount = Mathf.RoundToInt((float)lost);
            bool glance = code == BlockedGlancing;
            string text = glance ? GlanceWords(DemoHud.Active, true) : Whose(BlockedWords(code, amount), DemoHud.Active, false);
            Vector3 at = PxProject.Point(w, x, z, TargetLift);
            Text t = glance
                ? _words.Show(text, 1500 + (target & 63), target >= 0 && target < w.ActorCount ? target : -1, at, TargetLift,
                    PxPalette.Cream, CriticalMass.Runtime.Hud.Style.CMTokens.Stone.Color, false, 0.8f, GlanceRepeat)
                : (code == PlayerReasons.BlockedParried ? SizeNext(Mathf.RoundToInt(WorldWords.StrongSize * LargeWordScale)) : _words).Show(text, 1000 + code * 4 + (target & 3), target >= 0 && target < w.ActorCount ? target : -1, at, TargetLift,
                    PxPalette.StrikeInk, PxPalette.Strike, true, Seconds);
            if (t != null) PlayerFeedback.Report(FeedbackChannel.BlockedTag, target, amount, t, code);
        }

        /// <summary>Review fix (defect 6): MY defence worked (HitBlocked with me as the target: a dodge, a shield, a parry
        /// appended later): DODGED / BLOCKED in my word row, cream on a brass rim (a success, not a hurt).</summary>
        public const string PerfectWord = "PERFECT";
        const int GlanceOnMeKey = 2450;
        float _defendedWordAt = -10f;

        public void OnDefended(World w, int me, int attacker, int code, double lost) => OnDefended(w, me, attacker, code, lost, 0);

        /// <summary>tier 1 on a dodge = a perfect dodge (lane DM, HitBlocked Tier 1): PERFECT, a little larger, instead of DODGED.</summary>
        public void OnDefended(World w, int me, int attacker, int code, double lost, int tier)
        {
            if (code == BlockedGlancing)
            {
                // review fix round 3 (pass-3 defect 4): a glance on my raised shield is BLOCKED only, one pill
                if (Time.unscaledTime - _defendedWordAt < 0.6f || GlanceWords(DemoHud.Active, false) == null) return;
                // review fix round 2 (pass-2 defect 6): a glancing hit ON me says it too, small and rate-limited (one word per
                // GlanceRepeat seconds), the same soft stone pill my glancing hit on him shows
                Text g = _words.Show(BlockedWords(code, 0), GlanceOnMeKey, me, Vector3.zero, SelfLift, PxPalette.Cream,
                    CriticalMass.Runtime.Hud.Style.CMTokens.Stone.Color, false, 0.8f, GlanceRepeat);
                if (g != null) PlayerFeedback.Report(FeedbackChannel.BlockedTag, me, Mathf.RoundToInt((float)lost), g, code);
                return;
            }
            if (!IsDefence(code)) return;
            _words.Hide(GlanceOnMeKey);
            _defendedWordAt = Time.unscaledTime;
            bool perfect = tier >= 1 && code == PlayerReasons.BlockedDodge;
            if (perfect) _words.NextSize = Mathf.RoundToInt(WorldWords.StrongSize * 1.25f);
            if (code == PlayerReasons.BlockedParried) _words.NextSize = Mathf.RoundToInt(WorldWords.StrongSize * LargeWordScale);   // class moves: PARRY is large
            bool first = code == PlayerReasons.BlockedShield && FirstBlock(w);
            if (first) _words.NextScale = FirstBlockScale;
            Text t = _words.Show(perfect ? PerfectWord : first ? FirstBlockWord : Whose(BlockedWords(code, 0), DemoHud.Active, true), 2400 + code, me, Vector3.zero, SelfLift, PxPalette.Cream, PxPalette.Brass, true, first ? FirstBlockSeconds : Seconds);
            if (first && t != null)
            {
                _blockSaid = true;
                LoudOrder.Start(Shout.MyFeat, Time.unscaledTimeAsDouble);
            }
            if (t != null) PlayerFeedback.Report(FeedbackChannel.BlockedTag, me, Mathf.RoundToInt((float)lost), t, code);
        }

        /// <summary>The demo: the first blow my raised shield takes in a match says so large, once: it is how a player learns what the
        /// button does. It is a feat of mine (LoudOrder): while something louder has the moment it stays the small word, and the next one is told.</summary>
        public const string FirstBlockWord = "BLOCKED!";
        public const float FirstBlockScale = 2f, FirstBlockSeconds = 1.8f;
        World _blockWorld;
        int _blockTick;
        bool _blockSaid;

        bool FirstBlock(World w)
        {
            if (!DemoHud.Active) return false;
            if (!ReferenceEquals(w, _blockWorld) || w.Tick < _blockTick) _blockSaid = false;   // a new match, or the same one begun again
            _blockWorld = w;
            _blockTick = w.Tick;
            return !_blockSaid && LoudOrder.Free(Shout.MyFeat, Time.unscaledTimeAsDouble);
        }

        public void OnInterrupted(World w, int me)
        {
            Text t = _words.Show(Interrupted, 2000, me, Vector3.zero, SelfLift, PxPalette.Cream, PxPalette.Hurt, true, Seconds);
            if (t != null) PlayerFeedback.Report(FeedbackChannel.InterruptedTag, me, 1f, t);
        }

        /// <summary>A critical I dealt: the word above the number on the target (damage ink on a magenta rim).</summary>
        public Text OnCriticalDealt(World w, int victim, int kind, float bonus)
        {
            Text t = _words.Show(CriticalWords(kind, true), 2100 + kind * 64 + (victim & 63), victim >= 0 && victim < w.ActorCount ? victim : -1,
                victim >= 0 && victim < w.ActorCount ? PxProject.Actor(w, victim, 1.0, CritLift) : Vector3.zero, CritLift, PxPalette.StrikeInk, PxPalette.Strike, true, 0.9f);
            if (t != null) PlayerFeedback.Report(FeedbackChannel.DamageNumber, victim, bonus, t, 100 + kind);
            return t;
        }

        /// <summary>A critical I took: the reason over my fighter, cream on a hurt rim.</summary>
        public Text OnCriticalTaken(World w, int me, int attacker, int kind, float bonus)
        {
            Text t = _words.Show(CriticalWords(kind, false), 2200 + kind, me, Vector3.zero, SelfLift + 0.25f, PxPalette.Cream, PxPalette.Hurt, true, 1.3f);
            if (t != null) PlayerFeedback.Report(FeedbackChannel.OwnHurtVignette, attacker, bonus, t, 100 + kind);
            return t;
        }

        public const float CritLift = 3.0f;


        // ------------------------------------------------------------------ class moves (lane 6): the new verbs' words
        // Every word below shows only when its sim event arrives, and every event is pushed only while its switch is on, so
        // with every switch off none of these can appear. Words never flash: a pill fades in and out (WorldWords), so the
        // reduce-flashing setting needs no other path here.

        public const string ParryWord = "PARRY", AirborneWord = "AIRBORNE", GuardBreakWord = "GUARD BREAK", GuardBrokenWord = "GUARD BROKEN",
            BaitedWord = "BAITED", LungeWord = "LUNGE", ChargedWord = "CHARGED", FinisherWord = "FINISHER", TrippedWord = "TRIPPED",
            SecondWindWord = "SECOND WIND", ParriedOnMeWord = "PARRIED";
        /// <summary>Large words (PARRY, GUARD BREAK, BAITED on the victim) are this many times the strong pill size.</summary>
        public const float LargeWordScale = 1.35f;

        /// <summary>The words a class-moves event shows (pure, tested). mine = the local fighter did it (attacker / feinter /
        /// slider / charger); onMe = it happened to the local fighter. Null = nothing to say for this viewer.</summary>
        public static string MovesWords(SimEventType type, double value, int tier, bool mine, bool onMe)
        {
            switch (type)
            {
                case SimEventType.GuardBreak: return onMe ? GuardBrokenWord : mine ? GuardBreakWord : null;
                case SimEventType.FeintBaited: return mine ? BaitedWord : onMe ? BaitedWord : null;
                case SimEventType.Lunge: return mine ? LungeWord : null;
                case SimEventType.HeavyRelease: return mine && value >= 0.999 ? ChargedWord : null;
                case SimEventType.ComboStep: return mine ? tier >= 1 ? FinisherWord : CriticalMass.Runtime.View.B17.MovesRead.ComboWord((int)System.Math.Round(value)) : null;
                case SimEventType.Slide: return value > 0 && (mine || onMe) ? TrippedWord : null;
                case SimEventType.SecondWind: return onMe ? SecondWindWord : null;
                default: return null;
            }
        }

        /// <summary>GUARD BREAK on the broken guard (large, hurt rim) when I broke it; GUARD BROKEN over me when mine broke.</summary>
        public void OnGuardBreak(World w, int guard, int attacker, int me)
        {
            bool onMe = guard == me;
            string text = MovesWords(SimEventType.GuardBreak, 0, 0, attacker == me, onMe);
            if (text == null) return;
            _words.NextSize = Mathf.RoundToInt(WorldWords.StrongSize * LargeWordScale);
            Text t = _words.Show(text, 5000 + (guard & 63), guard >= 0 && guard < w.ActorCount ? guard : -1, Vector3.zero, onMe ? SelfLift : TargetLift,
                onMe ? PxPalette.Cream : PxPalette.StrikeInk, onMe ? PxPalette.Hurt : PxPalette.Strike, true, Seconds);
            if (t != null) PlayerFeedback.Report(FeedbackChannel.BlockedTag, guard, 0f, t, 900 + (int)SimEventType.GuardBreak);
        }

        /// <summary>T1-4a: my feint baited him: FEINT (small) on me and BAITED (large) on the victim.</summary>
        public void OnFeintBaited(World w, int feinter, int victim, int me)
        {
            if (feinter != me && victim != me) return;
            if (feinter == me) OnFeint(w, me);
            if (victim < 0 || victim >= w.ActorCount) return;
            _words.NextSize = Mathf.RoundToInt(WorldWords.StrongSize * LargeWordScale);
            bool onMe = victim == me;
            Text t = _words.Show(BaitedWord, 5100 + (victim & 63), victim, Vector3.zero, onMe ? SelfLift + 0.25f : TargetLift,
                onMe ? PxPalette.Cream : PxPalette.StrikeInk, onMe ? PxPalette.Hurt : PxPalette.Strike, true, Seconds);
            if (t != null) PlayerFeedback.Report(FeedbackChannel.BlockedTag, victim, 0f, t, 900 + (int)SimEventType.FeintBaited);
        }

        /// <summary>A self word of the new verbs (LUNGE, CHARGED, x2 / x3 / FINISHER on the target, SECOND WIND): key keeps one per kind.</summary>
        public Text OnMovesWord(World w, string text, int key, int actor, bool strong, bool large, Color ink, Color rim, float seconds, int reason)
        {
            if (string.IsNullOrEmpty(text)) return null;
            if (large) _words.NextSize = Mathf.RoundToInt(WorldWords.StrongSize * LargeWordScale);
            bool onSelf = actor == HudBinder.LocalActor;
            Text t = _words.Show(text, key, actor >= 0 && actor < w.ActorCount ? actor : -1, Vector3.zero, onSelf ? SelfLift : TargetLift, ink, rim, strong, seconds);
            if (t != null) PlayerFeedback.Report(FeedbackChannel.BlockedTag, actor, 0f, t, reason);
            return t;
        }

        WorldWords SizeNext(int size) { _words.NextSize = size; return _words; }

        public void OnFeint(World w, int me) => _words.Show(Feint, 2001, me, Vector3.zero, SelfLift, PxPalette.Cream, PxPalette.Brass, false, 0.8f);

        /// <summary>Any refusal for me: words already chosen, reason = PlayerReasons.Refused* code.</summary>
        public void OnRefused(World w, int me, string text, int reason, int key)
        {
            if (DemoHud.Active) { DemoMessages.Say(text, Urgency.Answer, 1.8f); return; }
            Text t = _words.Show(text, 3000 + key, me, Vector3.zero, SelfLift, PxPalette.Cream, CriticalMass.Runtime.Hud.Style.CMTokens.Stone.Color, false, RefusalSeconds);
            if (t != null) PlayerFeedback.Report(FeedbackChannel.RefusalTag, me, key, t, reason);
        }

        /// <summary>ActionRefused for me (B button, Value why).</summary>
        public void OnActionRefused(World w, int me, int button, int why)
        {
            Actor a = w.Actors[me];
            int cd = 0;
            if (why == PlayerReasons.RefusedCooldown)
                cd = Mathf.CeilToInt((float)(button == PlayerReasons.ButtonAttack ? a.AttackCd : button == PlayerReasons.ButtonAbility ? a.AbilityCd : 0.0));
            OnRefused(w, me, (DemoHud.Active ? WhyNot.Press(w, me, button, why) : null) ?? RefusalWords(button, why, a.Cls, cd), why, button * 32 + why);
        }

        /// <summary>lane S3: the idle autopilot took my fighter (on) or handed it back (off): a short tag over my fighter.</summary>
        public void OnAutopilot(World w, int me, bool on)
        {
            Text t = _words.Show(on ? AutopilotOn : AutopilotOff, on ? 2300 : 2301, me, Vector3.zero, SelfLift, PxPalette.Cream, PxPalette.Brass, false, on ? 2.0f : 1.2f);
            if (t != null) PlayerFeedback.Report(FeedbackChannel.RefusalTag, me, on ? 1f : 0f, t, 0);
        }

        /// <summary>Why this one stands: it is his own side's, or it takes a Miner; anything else just cannot be broken.</summary>
        public static string SolidWord(World w, double x, double z)
        {
            int cx = (int)System.Math.Floor(x), cz = (int)System.Math.Floor(z);
            if (w == null || w.Map == null || cx < 0 || cz < 0 || cx >= w.Map.Width || cz >= w.Map.Height) return CantBreak;
            byte t = w.Map.Cells[cz * w.Map.Width + cx];
            return t == Cell.LowWall || t == Cell.Barricade ? OwnWall : t == Cell.BreakableIntact || t == Cell.BreakableCracked ? MinerBreaks : CantBreak;
        }

        const int RockAgainTicks = 90;   // 3 s
        double _rockX = double.NaN, _rockZ;
        int _rockTick;

        /// <summary>A structure that cannot be broken (StructureSolid, Value 0) answered my swing.</summary>
        public void OnCantBreak(World w, double x, double z, int kind)
        {
            // In a fight one blow beside an enemy may meet a wall by chance; the second at the same stone is meant for it.
            bool again = x == _rockX && z == _rockZ && w.Tick - _rockTick is > 0 and < RockAgainTicks;
            (_rockX, _rockZ, _rockTick) = (x, z, w.Tick);
            string word = kind == PlayerReasons.StructureBlock ? HoldsPath : SolidAnswer(SolidWord(w, x, z), DemoHooks.JumpsStone(w, (int)System.Math.Floor(x), (int)System.Math.Floor(z)), DemoHud.Active, PxFight.Active && !again);
            if (word == null) return;
            if (DemoHud.Active) { DemoMessages.Say(word, Urgency.Answer, 1.8f); return; }
            Text t = _words.Show(word, 4000, -1, PxProject.Point(w, x, z, 1.6f), 1.6f, PxPalette.Cream, CriticalMass.Runtime.Hud.Style.CMTokens.Stone.Color, true, Seconds);
            if (t != null) PlayerFeedback.Report(FeedbackChannel.WorldActionPop, -1, 0f, t, kind);
        }
    }
}
