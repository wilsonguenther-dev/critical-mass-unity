// What the kaiju is worth, and what the second-half rules change: one match per seed, seat and arm, one line of numbers each. Run by second-half.sh.
//   out matches seed0 first step seats arms enemies
// seats: bot (a computer in the player's seat), new, mid, good (a person's late hands on the computer's plan).
//         by: as new, but from the hatch on he runs at the enemy's kaiju and hits it, whatever it does
// arms:  words joined by '+'. Until the hatch every arm of a seed is the same match.
//   own | azure | crimson | none      who gets the kaiju: the egg's own choice, a side by order, or nobody (it lies still for the rest of the match)
//   harmless   it strikes and throws for nothing       nofear   the computer fighters take no notice of it
//   hunt2..hunt5   so many of the side without it go for it, instead of one or two
//   withinN    from the hatch on the enemies stay within N steps of all playing at Normal (one step: one fighter, one level)
//   calmN      they take no step for N seconds after the hatch, a fall and a getting up
//   second     DemoConfig.SecondHalf comes on after the first time the kaiju got up, so the second fall turns it wild      downN   a fall lasts N seconds
//   steady     from the hatch on the enemies play at Normal, like the player's friends, whatever the score is
//   Bots.Name=number   a field of BotsDemoConfig from the hatch on
//   fair   DemoConfig.FairClaw on
//   sense | old    DemoConfig.KaijuSense on or off      rule   DemoConfig.SecondHalf on      Name=number   a field of either block that is on
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

public static class SecondHalfMatches
{
    static readonly ClassId[] Classes = { ClassId.Warrior, ClassId.Farmer, ClassId.Builder, ClassId.Demolitions, ClassId.Miner, ClassId.Healer };

    public static int Main(string[] a)
    {
        int n = int.Parse(a[1]), seed0 = int.Parse(a[2]), first = int.Parse(a[3]), step = int.Parse(a[4]), job = 0;
        using (var o = new StreamWriter(Path.Combine(a[0], "part-" + first + ".tsv")) { NewLine = "\n" })
            for (int k = 0; k < n; k++)
                foreach (string enemies in a[7].Split(','))
                    foreach (string seat in a[5].Split(','))
                        foreach (string arm in a[6].Split(','))
                            if (job++ % step == first) Play(o, seed0 + k, Classes[k % Classes.Length], enemies, seat, arm);
        return 0;
    }

    static InputFrame[] _late;

    /// A person's hands on the computer's plan: eyes and thumbs are late, some presses never come, he stands and looks round now and then.
    static InputFrame Hands(World w, string who)
    {
        bool by = who == "by";
        if (by) who = "new";
        int lag = who == "new" ? 10 : who == "mid" ? 6 : 3;
        double miss = who == "new" ? 0.5 : who == "mid" ? 0.25 : 0, skill = who == "new" ? 0.15 : who == "mid" ? 0.5 : 1;
        if (_late == null)
        {
            _late = new InputFrame[32];
            for (int i = 0; i < 32; i++) { _late[i] = SimInput.EmptyInput(); _late[i].AimX = _late[i].AimZ = double.NaN; }
        }
        InputFrame now = SimInput.EmptyInput();
        BotBrain.FillBotInput(w, 0, now);
        _late[w.Tick & 31] = now;
        InputFrame src = _late[(w.Tick - lag) & 31], f = SimInput.EmptyInput();
        f.CopyFrom(src);
        if (who == "new") { f.MoveX = _late[(w.Tick - 2) & 31].MoveX; f.MoveZ = _late[(w.Tick - 2) & 31].MoveZ; }
        if (BotSkill.Roll(w, 0, 901, w.Tick / 10) < miss) f.Attack = false;
        if (BotSkill.Roll(w, 0, 902, w.Tick / 10) >= skill) f.Ability = false;
        if (who != "good")
        {
            f.Dodge = false;
            if (BotSkill.Roll(w, 0, 903, w.Tick / 15) >= (who == "mid" ? 0.5 : 0.1)) f.Jump = false;
        }
        if (who == "new" && w.Tick % 240 < 45) f.MoveX = f.MoveZ = 0;
        if (by && w.Match.Hatched && w.Kaiju.KoIn <= 0 && Kaiju.KaijuHostileTo(w, 0))
        {
            double far = Math.Max(1e-3, Away(w, 0));
            f.AimX = w.Kaiju.X; f.AimZ = w.Kaiju.Z;
            f.MoveX = far > 2.5 ? (w.Kaiju.X - w.X[0]) / far : 0;
            f.MoveZ = far > 2.5 ? (w.Kaiju.Z - w.Z[0]) / far : 0;
            f.Attack = far < 3.5 && w.Tick % 12 < 2;
        }
        return f;
    }

    static void Play(StreamWriter o, int seed, ClassId cls, string enemies, string seat, string arm)
    {
        var words = new HashSet<string>(arm.Split('+'));
        GameConfig c = GameConfig.CreateDefault();
        DemoRules.ApplySandbox(c);
        c.Depth.Demo.Bots.Play((BotMix)Enum.Parse(typeof(BotMix), enemies));
        if (words.Contains("sense") || words.Contains("old")) Rule(c, "KaijuSense", words.Contains("sense"), arm);
        if (words.Contains("rule")) Rule(c, "SecondHalf", true, arm);
        if (words.Contains("fair")) Rule(c, "FairClaw", true, "");
        World w = World.CreateWorld(new WorldOptions { Seed = seed, TeamSize = DemoRules.TeamSize(c), HumanTeam = TeamId.Azure, HumanClass = cls, Config = c, BotDifficulty = BotDifficulty.Easy });
        _late = null;
        InputFrame scratch = SimInput.EmptyInput();
        bool person = seat != "bot", done = false;
        string chosen = "";
        double a240 = 0, c240 = 0, fedA = 0, fedC = 0, up = 0;
        var near = new double[2]; var nearFalls = new int[2]; var blows = new int[2]; var again = new int[2];   // within NearIt of the enemy's kaiju: the player, everybody
        var sinceStun = new int[64]; for (int i = 0; i < 64; i++) sinceStun[i] = int.MaxValue;
        int head = 0, lead = 0, turns = 0, kaijuKos = 0, firstKo = -1, hitsOnKaiju = 0;
        var kos = new int[2]; var byKaiju = new int[2]; var down = new double[2]; var onHill = new double[2]; var kite = new double[2]; var kiteHill = new double[2]; double held = 0, firstFall = 0, calmFrom = -1; bool fell = false; bool calmDown = false; double off = 0, wasA = 0, wasC = 0; var phase = new double[2, 10];   // [stands, lies]: points, bodies on the hill, bodies alive, bodies at the lying kaiju off the hill, for each side; seconds; enemies' level
        int most = (int)((c.MatchSeconds + 5) * c.SimHz);
        for (int t = 0; t < most && w.Match.Phase != MatchPhase.Ended; t++)
        {
            MatchTick.Advance(w, person ? Hands(w, seat) : null, scratch);
            if (w.Match.Hatched && !done)
            {
                done = true;
                chosen = w.Kaiju.State.ToString();
                fedA = w.Match.Allegiance.Azure; fedC = w.Match.Allegiance.Crimson;
                a240 = w.Match.HillSeconds.Azure; c240 = w.Match.HillSeconds.Crimson;
                if (words.Contains("azure")) w.Kaiju.State = KaijuState.Azure;
                if (words.Contains("crimson")) w.Kaiju.State = KaijuState.Crimson;
                if (words.Contains("none")) { w.Kaiju.State = KaijuState.Neutral; w.Kaiju.KoIn = 1e9; }
                if (words.Contains("harmless")) { c.Kaiju.MeleeDamage = c.Kaiju.SlamDamage = 0.001; c.Physics.KaijuClawKnock = c.Physics.SlamKnockCentre = c.Physics.SlamKnockEdge = 0; w.Dur.KaijuStun = w.Dur.SlamStun = 0; }
                if (words.Contains("nofear")) c.Depth.BotBrain.KiteSquad = -99;
                for (int all = 2; all <= 5; all++) if (words.Contains("hunt" + all)) { c.Depth.BotBrain.KiteSquad = all; c.Depth.Demo.Bots.KaijuFighters = all; }
                foreach (string p in words.Where(x => x.StartsWith("Bots.")))
                {
                    string[] kv = p.Substring(5).Split('=');
                    System.Reflection.FieldInfo f = typeof(BotsDemoConfig).GetField(kv[0]);
                    f.SetValue(c.Depth.Demo.Bots, Convert.ChangeType(kv[1], f.FieldType, CultureInfo.InvariantCulture));
                }
                foreach (string p in words.Where(x => x.StartsWith("down"))) c.Kaiju.KoSeconds = double.Parse(p.Substring(4), CultureInfo.InvariantCulture);
                foreach (string p in words.Where(x => x.StartsWith("within"))) c.Depth.Demo.Bots.FollowMost = 5 + int.Parse(p.Substring(6));
                if (words.Contains("steady")) { c.Depth.Demo.Bots.FollowMost = 0; w.Opts.BotDifficulty = BotDifficulty.Normal; }
                head = w.EventHead;
            }
            if (!done) { head = w.EventHead; wasA = w.Match.HillSeconds.Azure; wasC = w.Match.HillSeconds.Crimson; continue; }
            foreach (string p in words.Where(x => x.StartsWith("calm") || x.StartsWith("within")))
            {
                BotsDemoState bs = w.Demo.Bots;
                int n = int.Parse(p.Substring(p.StartsWith("calm") ? 4 : 6), CultureInfo.InvariantCulture);
                if (p.StartsWith("within")) bs.Level = Math.Max(5 - n, Math.Min(5 + n, bs.Level));
                else
                {
                    if (calmFrom < 0 || w.Kaiju.KoIn > 0 != calmDown) { calmFrom = w.Match.Time; calmDown = w.Kaiju.KoIn > 0; }
                    if (w.Match.Time - calmFrom < n) bs.LevelTick = w.Tick;   // no new step
                }
            }
            if (w.Kaiju.KoIn > 0 && !fell) { fell = true; firstFall = w.Match.Time; }
            if (words.Contains("second") && fell && w.Kaiju.KoIn <= 0 && !c.Depth.Demo.SecondHalf.On) Rule(c, "SecondHalf", true, arm);   // the first time it gets up as it was
            double dt = 1.0 / c.SimHz;
            if (w.Kaiju.KoIn <= 0 && (w.Kaiju.State == KaijuState.Azure || w.Kaiju.State == KaijuState.Crimson)) held += dt;
            if (w.Kaiju.KoIn <= 0) { up += dt; off += dt * Math.Sqrt((w.Kaiju.X - w.Map.Hill.X) * (w.Kaiju.X - w.Map.Hill.X) + (w.Kaiju.Z - w.Map.Hill.Z) * (w.Kaiju.Z - w.Map.Hill.Z)); }
            int now = Math.Sign(Math.Round(w.Match.HillSeconds.Azure - w.Match.HillSeconds.Crimson, 6));
            if (now != 0) { if (lead != 0 && now != lead) turns++; lead = now; }
            for (int i = 0; i < w.ActorCount; i++)
            {
                if (w.Actors[i].HitStunTicks <= 0 && sinceStun[i] < int.MaxValue) sinceStun[i]++;
                if (!w.Actors[i].Alive) { sinceStun[i] = int.MaxValue; continue; }
                if (w.Kaiju.KoIn > 0 || DemoHooks.Benched(w, i) || !Kaiju.KaijuHostileTo(w, i) || Away(w, i) > NearIt) continue;
                near[1] += dt;
                if (i == 0) near[0] += dt;
            }
            BotsState st = BotBrain.GetBotsState(w);
            int lies = w.Kaiju.KoIn > 0 ? 1 : 0;
            phase[lies, 0] += w.Match.HillSeconds.Azure - wasA;
            phase[lies, 1] += w.Match.HillSeconds.Crimson - wasC;
            wasA = w.Match.HillSeconds.Azure; wasC = w.Match.HillSeconds.Crimson;
            phase[lies, 8] += dt;
            for (int i = 0; i < w.ActorCount; i++)
            {
                if (DemoHooks.Benched(w, i)) continue;
                int s = w.Actors[i].Team == TeamId.Azure ? 0 : 1;
                if (!w.Actors[i].Alive) { down[s] += dt; continue; }
                phase[lies, 4 + s] += dt;
                double dx = w.X[i] - w.Map.Hill.X, dz = w.Z[i] - w.Map.Hill.Z, d2 = dx * dx + dz * dz;
                if (d2 < c.Hill.Radius * c.Hill.Radius) { onHill[s] += dt; phase[lies, 2 + s] += dt; }
                else if ((w.X[i] - w.Kaiju.X) * (w.X[i] - w.Kaiju.X) + (w.Z[i] - w.Kaiju.Z) * (w.Z[i] - w.Kaiju.Z) < 36) phase[lies, 6 + s] += dt;
                if (s == 1) phase[lies, 9] += dt * (BotSkill.Of(w, i) == BotDifficulty.Hard ? 2 : BotSkill.Of(w, i) == BotDifficulty.Normal ? 1 : 0) / 5;
                if (st.Role[i] != BotsState.RoleFightKaiju) continue;
                kite[s] += dt;
                if (d2 < c.Hill.Radius * c.Hill.Radius) kiteHill[s] += dt;
            }
            for (; head < w.EventHead; head++)
            {
                SimEvent e = w.Events[head % w.Events.Length];
                if (e.Type == SimEventType.KaijuKO) { kaijuKos++; if (firstKo < 0) firstKo = (int)w.Match.Time; }
                else if (e.Type == SimEventType.KaijuDamaged) hitsOnKaiju++;
                else if (e.Type == SimEventType.Hit && e.Cause.ToString().StartsWith("Kaiju"))
                {
                    bool early = sinceStun[e.A] < (int)Math.Round(0.6 * c.SimHz * w.Dur.Pace);
                    for (int s = e.A == 0 ? 0 : 1; s < 2; s++) { blows[s]++; if (early) again[s]++; }
                    if (w.Actors[e.A].HitStunTicks > 0) sinceStun[e.A] = 0;
                }
                else if (e.Type == SimEventType.Death)
                {
                    if (w.Kaiju.KoIn <= 0 && Kaiju.KaijuHostileTo(w, e.A) && Away(w, e.A) <= NearIt) { nearFalls[1]++; if (e.A == 0) nearFalls[0]++; }
                    int s = w.Actors[e.A].Team == TeamId.Azure ? 0 : 1;
                    kos[s]++;
                    if (e.Cause.ToString().StartsWith("Kaiju")) byKaiju[s]++;
                }
            }
        }
        var row = new List<string> { seed.ToString(), cls.ToString(), enemies, seat, arm, chosen, F(fedA), F(fedC), F(a240), F(c240), F(w.Match.HillSeconds.Azure), F(w.Match.HillSeconds.Crimson), w.Match.Winner.ToString(), F(w.Match.Time),
            turns.ToString(), F(up), kaijuKos.ToString(), firstKo.ToString(), hitsOnKaiju.ToString(), w.Kaiju.State.ToString() };
        for (int s = 0; s < 2; s++) row.AddRange(new[] { kos[s].ToString(), byKaiju[s].ToString(), F(down[s]), F(onHill[s]), F(kite[s]) });
        row.AddRange(new[] { F(kiteHill[0]), F(kiteHill[1]), F(up > 0 ? off / up : 0) });
        foreach (double v in phase) row.Add(F(v));
        row.Add(F(held));
        row.Add(F(firstFall));
        for (int s = 0; s < 2; s++) row.AddRange(new[] { F(near[s]), nearFalls[s].ToString(), blows[s].ToString(), again[s].ToString() });
        o.WriteLine(string.Join("\t", row));
        o.Flush();
    }

    /// A switch of the demo's rules and its numbers by name, so that this program also runs on a release that has no such rule.
    static void Rule(GameConfig c, string block, bool on, string arm)
    {
        object demo = c.Depth.Demo, rule = demo.GetType().GetField(block)?.GetValue(demo) ?? throw new Exception("this release has no " + block);
        rule.GetType().GetField("On").SetValue(rule, on);
        foreach (string p in arm.Split('+').Where(x => x.Contains("=") && !x.StartsWith("Bots.")))
        {
            string[] kv = p.Split('=');
            System.Reflection.FieldInfo f = rule.GetType().GetField(kv[0]);
            if (f == null) { if (typeof(SecondHalfDemoConfig).GetField(kv[0]) == null && typeof(KaijuSenseDemoConfig).GetField(kv[0]) == null) throw new Exception(kv[0]); continue; }
            f.SetValue(rule, f.FieldType.IsEnum ? Enum.Parse(f.FieldType, kv[1]) : f.FieldType == typeof(bool) ? (object)(kv[1] == "1") : f.FieldType == typeof(int) ? int.Parse(kv[1]) : (object)double.Parse(kv[1], CultureInfo.InvariantCulture));
        }
    }

    /// The reach of its stomp and a step.
    const double NearIt = 6;
    static double Away(World w, int i) => Math.Sqrt((w.X[i] - w.Kaiju.X) * (w.X[i] - w.Kaiju.X) + (w.Z[i] - w.Kaiju.Z) * (w.Z[i] - w.Kaiju.Z));

    static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
}
