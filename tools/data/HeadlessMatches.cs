// Headless matches with a match record each. Compiled and run without the Editor by tools/data/run-matches.sh.
// The demo match is built as the game's own PLAY builds it (Runtime/Flow/PlayModes: Sandbox), and a bot plays the player's fighter.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Diagnostics;

public static class HeadlessMatches
{
    sealed class ToFile : IPlayerSeatLogSink, IDisposable
    {
        readonly StreamWriter _w;
        public ToFile(string path) { _w = new StreamWriter(path, false, new UTF8Encoding(false)) { NewLine = "\n" }; }
        public void WriteLine(string line) => _w.WriteLine(line);
        public void Dispose() => _w.Dispose();
    }

    static readonly ClassId[] Classes = { ClassId.Warrior, ClassId.Farmer, ClassId.Builder, ClassId.Demolitions, ClassId.Miner, ClassId.Healer };

    public static int Main(string[] args)
    {
        var o = new Dictionary<string, string> { { "--seeds", "1" }, { "--seed0", "7001" }, { "--step", "1" }, { "--first", "0" }, { "--class", "all" }, { "--rules", "demo" }, { "--build", "" } };
        for (int i = 0; i + 1 < args.Length; i += 2) o[args[i]] = args[i + 1];
        if (args.Length % 2 != 0 || !o.ContainsKey("--out")) { Console.Error.WriteLine("usage: run-matches.sh [--matches N] [--seed0 N] [--class all|Warrior|...] [--rules demo|normal] --out DIR"); return 64; }
        int n = Int(o["--seeds"]), seed0 = Int(o["--seed0"]), step = Int(o["--step"]);
        for (int k = Int(o["--first"]); k < n; k += step)
        {
            ClassId cls = o["--class"] == "all" ? Classes[k % Classes.Length] : (ClassId)Enum.Parse(typeof(ClassId), o["--class"], true);
            World w = Make(seed0 + k, cls, o["--rules"] == "demo");
            string file = Path.Combine(o["--out"], "match-" + (seed0 + k).ToString(CultureInfo.InvariantCulture) + "-" + cls + ".tsv");
            using (var sink = new ToFile(file + ".part"))
            {
                var r = new MatchRecord(sink) { Source = "headless", Build = o["--build"], Player = 0, Checks = new MatchChecks() };
                r.Begin(w);
                InputFrame scratch = SimInput.EmptyInput();
                int most = (int)((w.Config.MatchSeconds + 5) * w.Config.SimHz);
                for (int t = 0; t < most && w.Match.Phase != MatchPhase.Ended; t++)
                {
                    MatchTick.Advance(w, null, scratch);
                    r.Observe(w);
                }
                r.Finish();
            }
            if (File.Exists(file)) File.Delete(file);
            File.Move(file + ".part", file);   // a half-written record never looks like a whole one
            Console.WriteLine("seed " + (seed0 + k) + " " + cls + ": " + w.Match.Winner + " " + w.Match.HillSeconds.Azure.ToString("0", CultureInfo.InvariantCulture) + " to " + w.Match.HillSeconds.Crimson.ToString("0", CultureInfo.InvariantCulture));
        }
        return 0;
    }

    static int Int(string s) => int.Parse(s, CultureInfo.InvariantCulture);

    static World Make(int seed, ClassId cls, bool demo)
    {
        GameConfig c = GameConfig.CreateDefault();
        if (demo) DemoRules.ApplySandbox(c);
        else c.ApplyRules(RulesProfile.Full);
        return World.CreateWorld(new WorldOptions
        {
            Seed = seed, TeamSize = demo ? DemoRules.TeamSize(c) : 16, HumanTeam = TeamId.Azure, HumanClass = cls, Config = c,
            BotDifficulty = demo ? BotDifficulty.Easy : BotDifficulty.Normal, Pace = 1,
        });
    }
}
