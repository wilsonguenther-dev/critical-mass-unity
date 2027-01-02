// Headless columns of demo matches with a stand-in for the player (what is played: tools/sim-columns/columns.txt). Compiled only with -p:SimColumns=true, by
// tools/balance/balance-report.sh columns: it asks the Sim for internals (tools/ci/Sim/InternalsForColumns.cs), which no other build may see.
// One match = one line K (seed, class, whose kaiju, lead at the hatch, at 1:00 and at the end, won) and one line S (what was counted, name=number).
using System;
using System.Collections.Generic;
using System.Globalization;
using CriticalMass.Sim;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

namespace CriticalMass.Balance
{
    static class Columns
    {
        const double Dt = 1 / 30.0;

        /// <summary>The player: newcomer, middling or strong; +late0.8 = he sees a stomp's warning only after 0.8 s; +still = he stands still in its ring.</summary>
        static string _seat;
        static bool _slow, _still;
        static string[] _switches;
        static InputFrame[] _hands;
        static SortedDictionary<string, double> _sum;

        static void Add(string key, double v = 1) { _sum.TryGetValue(key, out double old); _sum[key] = old + v; }

        static string F(double d) => d.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>columns PLAYER SWITCHES FIRST COUNT: seeds FIRST to FIRST + COUNT - 1, each with all six classes.</summary>
        public static int Play(string[] a)
        {
            if (a.Length != 5) throw new ArgumentException("columns PLAYER SWITCHES FIRST COUNT");
            string[] player = a[1].Split('+');
            _seat = player[0];
            if (_seat != "newcomer" && _seat != "middling" && _seat != "strong") throw new ArgumentException("player " + a[1]);
            for (int i = 1; i < player.Length; i++)
            {
                if (player[i] == "late0.8") _slow = true;
                else if (player[i] == "still") _still = true;
                else throw new ArgumentException("player " + a[1]);
            }
            _switches = a[2] == "off" ? new string[0] : a[2].Split('+');
            int first = int.Parse(a[3], CultureInfo.InvariantCulture), count = int.Parse(a[4], CultureInfo.InvariantCulture);
            for (int s = first; s < first + count; s++) for (int cls = 0; cls < 6; cls++) Match(s, cls);
            return 0;
        }

        static World Make(int seed, int cls)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            cfg.Depth.Demo.Bots.Play(BotMix.Balanced);
            foreach (string s in _switches)
            {
                // the same as the start flags of the demo
                if (s == "stompLate") cfg.Depth.Demo.Stomp.LateEyes = true;
                else if (s == "stompCrowd") cfg.Depth.Demo.Stomp.AtCrowd = true;
                else if (s == "stompThrow") cfg.Depth.Demo.Stomp.Throw = true;
                else if (s == "stompWide") cfg.Kaiju.SlamRadius = 6;
                else if (s == "edgeFall") cfg.Depth.Demo.Edge.On = true;
                else throw new ArgumentException("switch " + s);
            }
            return World.CreateWorld(new WorldOptions
            {
                Seed = 1000 + seed * 77, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = (ClassId)cls, Config = cfg,
                BotDifficulty = BotDifficulty.Easy, AllyBotDifficulty = BotDifficulty.Normal,
            });
        }

        // ------------------------------------------------------------------ the stand-in

        /// <summary>What a computer fighter would press in his place, late and with mistakes. Newcomer: 10 ticks late (his feet 2), half his blows, few abilities and
        /// jumps, no dash, 1.5 s of every 8 standing. Middling: 6 ticks, three blows of four, half the abilities and jumps, no dash. Strong: 3 ticks.</summary>
        static InputFrame Hands(World w)
        {
            bool weak = _seat == "newcomer", mid = _seat == "middling";
            int lag = weak ? 10 : mid ? 6 : 3;
            double miss = weak ? 0.5 : mid ? 0.25 : 0, ability = weak ? 0.15 : mid ? 0.5 : 1;
            if (w.Tick < 2 || _hands == null)
            {
                _hands = new InputFrame[32];
                for (int i = 0; i < 32; i++) { _hands[i] = SimInput.EmptyInput(); _hands[i].AimX = _hands[i].AimZ = double.NaN; }
            }
            InputFrame f = SimInput.EmptyInput();
            Kaiju k = w.Kaiju;
            double warning = k.TelegraphIn;
            bool warned = k.State != KaijuState.Egg && warning > 0;
            int age = w.Dur.SlamTelegraph - StompCue.TicksToBlow(w);
            if (warned && _slow && age < 24 - (weak ? 2 : lag)) k.TelegraphIn = 0;   // he has not seen it yet; put back at once
            BotBrain.FillBotInput(w, 0, f);
            k.TelegraphIn = warning;
            _hands[w.Tick & 31] = f;
            InputFrame o = _hands[(w.Tick - lag) & 31];
            if (weak)
            {
                InputFrame eye = _hands[(w.Tick - 2) & 31];
                o.MoveX = eye.MoveX;
                o.MoveZ = eye.MoveZ;
            }
            if (BotSkill.Roll(w, 0, 901, w.Tick / 10) < miss) o.Attack = false;
            if (BotSkill.Roll(w, 0, 902, w.Tick / 10) >= ability) o.Ability = false;
            if (weak || mid)
            {
                o.Dodge = false;
                if (BotSkill.Roll(w, 0, 903, w.Tick / 15) >= (mid ? 0.5 : 0.1)) o.Jump = false;
            }
            if (weak && w.Tick % 240 < 45) o.MoveX = o.MoveZ = 0;
            if (_still && warned && Kaiju.KaijuHostileTo(w, 0))
            {
                double x = w.X[0] - k.TelegraphX, z = w.Z[0] - k.TelegraphZ, r = KaijuTypes.SlamRadius(w);
                if (x * x + z * z <= r * r) { o.MoveX = o.MoveZ = 0; o.Jump = o.Dodge = false; }
            }
            return o;
        }

        /// <summary>One step in the order of MatchTick, but the plan of his side does not count him: a person is nobody's computer fighter. A Farmer feeds the egg until it
        /// hatches, every other class goes for the hill.</summary>
        static void Step(World w, BotsState st, InputFrame scratch)
        {
            Actor a = w.Actors[0];
            st.HumanDrivenTick = w.Tick;
            st.Role[0] = (byte)(a.Cls == ClassId.Farmer && !w.Match.Hatched ? BotsState.RoleKaiju : BotsState.RoleHill);
            st.RoleSince[0] = w.Match.Time;
            InputFrame f = Hands(w);
            DemoHooks.BeginTick(w);
            BotReflex.BeginFills(w);
            SimInput.ApplyInput(w, 0, f);
            st.HumanDrivenTick = -10;
            BotBrain.BotsThink(w, SimStep.Dt(w.Config));
            st.HumanDrivenTick = w.Tick;
            st.Job[0] = 0;
            st.HillSquad[0] = 0;
            st.Supply[0] = 0;
            st.Corrupt[0] = 0;
            st.Rally[0] = 0;
            int period = BotSkill.ThinkPeriod(w, 0, st.ThinkPeriod);
            if (a.Alive && (w.Tick % period == 0 || a.AiState == AiState.None)) BotFsm.ThinkBot(w, st, 0);
            for (int id = 1; id < w.ActorCount; id++)
            {
                BotBrain.FillBotInput(w, id, scratch);
                DemoHooks.BotFrame(w, id, scratch);
                SimInput.ApplyInput(w, id, scratch);
            }
            st.HumanDrivenTick = -10;
            BotReflex.EndFills(w);
            SimStep.Step(w);
        }

        // ------------------------------------------------------------------ the match and what is counted

        static bool Target(World w, int i) => w.Actors[i].Alive && !(w.Actors[i].SpawnProtect > 0) && Kaiju.KaijuHostileTo(w, i);

        static double Far(double x, double z) => Math.Sqrt(x * x + z * z);

        static void Match(int seed, int cls)
        {
            World w = Make(seed, cls);
            InputFrame scratch = SimInput.EmptyInput();
            BotsState st = BotBrain.GetBotsState(w);
            int n = w.ActorCount, head = w.EventHead;
            _hands = null;
            _sum = new SortedDictionary<string, double>();
            foreach (string z in new[] { "ko", "koMe", "stomps", "hitE", "hitMe", "koStomp", "koStompMe" }) _sum[z] = 0;
            bool[] start = new bool[n], inside = new bool[n], hit = new bool[n], leaving = new bool[n];
            int clawAt = -1, clawHits = 0, whose = 0;
            bool clawOn = false, hatched = false;
            double atHatch = 0, atOne = 0;
            while (w.Match.Phase != MatchPhase.Ended && w.Tick < 15000)
            {
                bool thrown = w.Demo.Edge != null && w.Demo.Edge.Over[0] != 0;   // a stomp carries him over the rim: his fall is no leap
                Step(w, st, scratch);
                Kaiju k = w.Kaiju;
                double ring = KaijuTypes.SlamRadius(w), hillX = w.Map.Hill.X, hillZ = w.Map.Hill.Z, hillR2 = w.Config.Hill.Radius * w.Config.Hill.Radius;
                bool up = k.State != KaijuState.Egg && k.KoIn <= 0;
                if (up) Add("upS", Dt);
                if (up && w.Actors[0].Alive && w.Match.Phase != MatchPhase.Ended)
                {
                    double x = w.X[0] - k.X, z = w.Z[0] - k.Z, d2 = x * x + z * z;
                    bool foe = Kaiju.KaijuHostileTo(w, 0);
                    if (d2 < 100) Add(foe ? "near10foe" : "near10own", Dt);
                    if (d2 < 25 && foe) Add("near5foe", Dt);
                }
                if (up && k.TelegraphIn <= 0 && k.SlamCd <= 0) Add("readyS", Dt);
                for (; head < w.EventHead; head++)
                {
                    SimEvent e = w.Events[head % World.EventCapacity];
                    if (e.Type == SimEventType.KaijuTelegraph)
                    {
                        Add("starts");
                        double off = Far(k.X - hillX, k.Z - hillZ), best = 0;
                        int here = 0, near = 0, onHill = 0;
                        Add("hillDist", off);
                        if (off <= 8.5) Add("atHill");
                        for (int i = 0; i < n; i++)
                        {
                            start[i] = inside[i] = false;
                            if (DemoHooks.Benched(w, i) || !Target(w, i)) continue;
                            double x = w.X[i] - e.X, z = w.Z[i] - e.Z, d = Far(x, z), hx = w.X[i] - hillX, hz = w.Z[i] - hillZ;
                            if (d <= 10) near++;
                            if (hx * hx + hz * hz < hillR2) onHill++;
                            if (d <= ring)
                            {
                                start[i] = inside[i] = true;
                                here++;
                                Add("inStart");
                                Add(d < 2.5 ? "startNear" : d < 4 ? "startMid" : "startRim");
                                leaving[i] = (w.Vx[i] * x + w.Vz[i] * z) / (d + 1e-9) > 2;
                                if (leaving[i]) Add("startLeaving");
                                if (i == 0) Add("meStart");
                            }
                            // how many would be in a ring put down up to 3 from the kaiju toward him
                            double ax = w.X[i] - k.X, az = w.Z[i] - k.Z, al = Math.Sqrt(ax * ax + az * az) + 1e-9, share = Math.Min(3, al) / al;
                            int there = 0;
                            for (int j = 0; j < n; j++)
                            {
                                if (!Target(w, j)) continue;
                                double bx = w.X[j] - k.X - ax * share, bz = w.Z[j] - k.Z - az * share;
                                if (bx * bx + bz * bz <= ring * ring) there++;
                            }
                            if (there > best) best = there;
                        }
                        Add("start10", near);
                        Add("onHillE", onHill);
                        Add("best3", Math.Max(best, here));
                        if (here < 2) Add("startUnder2");
                    }
                    if (e.Type == SimEventType.Hit && e.Cause == DamageCause.KaijuSlam)
                    {
                        bool red = w.Actors[e.A].Team != w.Actors[0].Team;
                        double x = w.X[e.A] - w.X[0], z = w.Z[e.A] - w.Z[0];
                        hit[e.A] = true;
                        Add(e.A == 0 ? "hitMe" : "hitE");
                        if (e.A == 0) Add("dmgMe", e.Value);
                        Add("dmgAll", e.Value);
                        Add(red ? "hitRed" : "hitBlue");
                        if (w.Actors[0].Alive && e.A != 0 && x * x + z * z < 144) Add(red ? "seenRed" : "seenBlue");
                    }
                    if (e.Type == SimEventType.Death)
                    {
                        if (e.Cause == DamageCause.KaijuSlam) { Add("koStomp"); if (e.A == 0) Add("koStompMe"); }
                        if (e.Cause == DamageCause.KaijuMelee) { Add("koClaw"); if (e.A == 0) Add("koClawMe"); }
                        if (e.Cause == DamageCause.Fall) Add(e.A != 0 ? "thrownE" : thrown ? "thrownMe" : "leapMe");
                        Add("ko");
                        if (e.A == 0) Add("koMe");
                    }
                    if (e.Type == SimEventType.KaijuSlam)
                    {
                        double sx = w.X[0] - e.X, sz = w.Z[0] - e.Z;
                        Add("stomps");
                        if (Kaiju.KaijuHostileTo(w, 0)) Add("stompsFoe");
                        if (w.Actors[0].Alive && sx * sx + sz * sz < 144) Add("stompsSeen");
                        if (e.B > 0) Add("stompsHit");
                        for (int i = 0; i < n; i++)
                        {
                            if (!inside[i]) continue;
                            Actor a = w.Actors[i];
                            string what = hit[i] ? "hit" : !a.Alive ? "down" : Far(w.X[i] - e.X, w.Z[i] - e.Z) > ring ? "walked" : a.AirLen > 0 ? "jumped" : a.SpawnProtect > 0 ? "safe" : "other";
                            if (i == 0) { Add("meIn"); Add("me_" + what); }
                            Add((start[i] ? "s_" : "l_") + what);   // in the ring at the start, or came in later
                            if (start[i] && leaving[i]) Add("lv_" + what);
                        }
                        Array.Clear(hit, 0, n);
                        Array.Clear(inside, 0, n);
                        Array.Clear(start, 0, n);
                    }
                    if (e.Type == SimEventType.KaijuMeleeWindup)
                    {
                        clawAt = e.A;
                        clawOn = true;
                        clawHits = 0;
                        Add(e.A < 0 ? "clawWall" : e.A == 0 ? "clawAtMe" : "clawAtE");
                    }
                    if (e.Type == SimEventType.Hit && e.Cause == DamageCause.KaijuMelee)
                    {
                        clawHits++;
                        Add(e.A == 0 ? "clawMe" : "clawE");
                        if (e.A == clawAt) Add("clawAimed");
                        if (e.A == 0) Add("clawDmgMe", e.Value);
                    }
                }
                if (up && k.TelegraphIn > 0)
                    for (int i = 0; i < n; i++)
                    {
                        if (inside[i] || !Target(w, i)) continue;
                        double x = w.X[i] - k.TelegraphX, z = w.Z[i] - k.TelegraphZ;
                        if (x * x + z * z <= ring * ring) inside[i] = true;
                    }
                if (clawOn && k.MeleeWindupIn <= 0)
                {
                    clawOn = false;
                    if (clawAt >= 0)
                    {
                        Actor a = w.Actors[clawAt];
                        Add(clawHits > 0 ? "clawLanded" : "clawMissed");
                        if (clawHits == 0) Add(!a.Alive ? "cm_down" : k.KoIn > 0 ? "cm_kaijudown" : !Kaiju.InClawCone(w, clawAt) ? "cm_left" : a.AirLen > 0 ? "cm_air" : "cm_other");
                    }
                }
                double lead = w.Match.HillSeconds.Azure - w.Match.HillSeconds.Crimson, left = 480 - w.Match.Time;
                if (w.Match.Hatched && !hatched)
                {
                    hatched = true;
                    whose = k.State == KaijuState.Azure ? 1 : k.State == KaijuState.Crimson ? -1 : 0;
                    atHatch = lead;
                }
                if (left <= 60 && left > 60 - Dt * 1.01) atOne = lead;
            }
            double end = w.Match.HillSeconds.Azure - w.Match.HillSeconds.Crimson;
            bool won = w.Match.Winner.ToString() == w.Actors[0].Team.ToString();
            Console.WriteLine("K," + seed + "," + cls + "," + whose + "," + F(atHatch) + "," + F(atOne) + "," + F(end) + "," + (won ? "1" : "0"));
            var line = new List<string>();
            foreach (KeyValuePair<string, double> kv in _sum) line.Add(kv.Key + "=" + F(kv.Value));
            Console.WriteLine("S," + string.Join(",", line));
        }
    }
}
