// What the last-act setting does to a match: the same seeds with it off and on, one line of numbers a match. Run by last-act.sh.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

public static class LastActMatches
{
    static readonly ClassId[] Classes = { ClassId.Warrior, ClassId.Farmer, ClassId.Builder, ClassId.Demolitions, ClassId.Miner, ClassId.Healer };

    public static int Main(string[] a)   // out matches seed0 first step
    {
        int n = int.Parse(a[1]), seed0 = int.Parse(a[2]), first = int.Parse(a[3]), step = int.Parse(a[4]);
        using (var o = new StreamWriter(Path.Combine(a[0], "part-" + first + ".tsv")) { NewLine = "\n" })
            for (int k = first; k < n; k += step)
                foreach (string enemy in a[6].Split(','))
                    foreach (string rule in a[5].Split(',')) Play(o, seed0 + k, Classes[k % Classes.Length], enemy, rule);
        return 0;
    }

    /// rule: off | SECONDS:LEAST:INSIDE
    static void Play(StreamWriter o, int seed, ClassId cls, string enemy, string rule)
    {
        GameConfig c = GameConfig.CreateDefault();
        DemoRules.ApplySandbox(c);
        if (enemy == "Balanced") c.Depth.Demo.Bots.Play(BotMix.Balanced);   // the demo as it starts: Easy ones that play better while the player's side leads
        if (rule != "off")
        {
            string[] p = rule.Split(':');
            c.Depth.Demo.LastAct.On = true;
            c.Depth.Demo.LastAct.Seconds = D(p[0]);
            c.Depth.Demo.LastAct.LeastDown = D(p[1]);
            c.Depth.Demo.LastAct.Inside = p[2] == "1";
        }
        World w = World.CreateWorld(new WorldOptions { Seed = seed, TeamSize = DemoRules.TeamSize(c), HumanTeam = TeamId.Azure, HumanClass = cls, Config = c, BotDifficulty = enemy == "Normal" ? BotDifficulty.Normal : BotDifficulty.Easy, Pace = 1 });
        InputFrame scratch = SimInput.EmptyInput();
        int lead = 0, turns = 0, lateTurns = 0, head = 0, koA = 0, koC = 0, byKaiju = 0, kaijuKos = 0, lateKaijuKos = 0, lateUps = 0;
        double a60 = -1, c60 = 0, upLate = 0, hitsLate = 0;
        string side60 = "", down60 = "";
        int most = (int)((c.MatchSeconds + 5) * c.SimHz);
        for (int t = 0; t < most && w.Match.Phase != MatchPhase.Ended; t++)
        {
            MatchTick.Advance(w, null, scratch);
            double left = c.MatchSeconds - w.Match.Time;
            bool late = left <= 60;
            if (late && a60 < 0) { a60 = w.Match.HillSeconds.Azure; c60 = w.Match.HillSeconds.Crimson; side60 = w.Kaiju.State.ToString(); down60 = w.Kaiju.KoIn > 0 ? "down" : "up"; }
            if (late && w.Match.Hatched && w.Kaiju.KoIn <= 0) upLate += 1.0 / c.SimHz;
            int now = Math.Sign(Math.Round(w.Match.HillSeconds.Azure - w.Match.HillSeconds.Crimson, 6));
            if (now != 0) { if (lead != 0 && now != lead) { turns++; if (late) lateTurns++; } lead = now; }
            for (; head < w.EventHead; head++)
            {
                SimEvent e = w.Events[head % w.Events.Length];
                if (e.Type == SimEventType.KaijuKO) { kaijuKos++; if (late) lateKaijuKos++; }
                else if (e.Type == SimEventType.KaijuRecover && late) lateUps++;
                else if (e.Type == SimEventType.Hit && late) hitsLate++;
                else if (e.Type == SimEventType.Death && late)
                {
                    if (w.Actors[e.A].Team == TeamId.Azure) koA++; else koC++;
                    if (e.Cause.ToString().StartsWith("Kaiju")) byKaiju++;
                }
            }
        }
        o.WriteLine(string.Join("\t", new[] { seed.ToString(), enemy.ToString(), rule, w.Match.Winner.ToString(), F(w.Match.HillSeconds.Azure), F(w.Match.HillSeconds.Crimson), F(a60), F(c60), side60, down60,
            turns.ToString(), lateTurns.ToString(), koA.ToString(), koC.ToString(), byKaiju.ToString(), kaijuKos.ToString(), lateKaijuKos.ToString(), lateUps.ToString(), F(upLate), F(hitsLate), w.Kaiju.State.ToString() }));
        o.Flush();
    }

    static double D(string s) => double.Parse(s, CultureInfo.InvariantCulture);
    static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
}
