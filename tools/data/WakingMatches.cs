// What the waking rule does to a match: the same seeds with it off and on, one line of numbers a match. Run by waking.sh.
using System;
using System.Globalization;
using System.IO;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

public static class WakingMatches
{
    static readonly ClassId[] Classes = { ClassId.Warrior, ClassId.Farmer, ClassId.Builder, ClassId.Demolitions, ClassId.Miner, ClassId.Healer };
    // The picture (HatchStory, GrowingUp): he arrives, the light begins, how long all of it lasts, how long the picture waits for a blow.
    const double Arrives = 5.2, Light = 6.7, Lasts = 9.65, Patience = 3, LandedAt = 1.15;

    public static int Main(string[] a)   // out matches seed0 first step rules enemies
    {
        int n = int.Parse(a[1]), seed0 = int.Parse(a[2]), first = int.Parse(a[3]), step = int.Parse(a[4]);
        using (var o = new StreamWriter(Path.Combine(a[0], "part-" + first + ".tsv")) { NewLine = "\n" })
            for (int k = first; k < n; k += step)
                foreach (string enemy in a[6].Split(','))
                    foreach (string rule in a[5].Split(',')) Play(o, seed0 + k, Classes[k % Classes.Length], enemy, rule);
        return 0;
    }

    static void Play(StreamWriter o, int seed, ClassId cls, string enemy, string rule)
    {
        GameConfig c = GameConfig.CreateDefault();
        DemoRules.ApplySandbox(c);
        c.Depth.Demo.Bots.Play(BotMix.Balanced);
        if (rule != "off") { c.Depth.Demo.Waking.On = true; }
        World w = World.CreateWorld(new WorldOptions { Seed = seed, TeamSize = DemoRules.TeamSize(c), HumanTeam = TeamId.Azure, HumanClass = cls, Config = c, BotDifficulty = enemy == "Normal" ? BotDifficulty.Normal : BotDifficulty.Easy, Pace = 1 });
        InputFrame scratch = SimInput.EmptyInput();
        int lead = 0, turns = 0, turnsAfter = 0, head = 0, kaijuHits = 0, kaijuKills = 0, kaijuKos = 0, kosWaking = 0, blowsCalm = 0;
        double since = -1, hurt12 = 0, hurtAll = 0, busyUntil = 0, grows = -1, hpAtHatch = 0, firstBlow = -1, leadAtHatch = 0;
        bool earlyBlow = false, earlyHit = false, growBlow = false, growKo = false;
        string side = "";
        int most = (int)((c.MatchSeconds + 5) * c.SimHz);
        for (int t = 0; t < most && w.Match.Phase != MatchPhase.Ended; t++)
        {
            MatchTick.Advance(w, null, scratch);
            Kaiju k = w.Kaiju;
            if (w.Match.Hatched)
            {
                if (since < 0) { since = 0; side = k.State.ToString(); hpAtHatch = k.MaxHp; leadAtHatch = w.Match.HillSeconds.Azure - w.Match.HillSeconds.Crimson; }
                else since += 1.0 / c.SimHz;
                bool blow = k.TelegraphIn > 0 || k.MeleeWindupIn > 0, down = k.KoIn > 0;
                if (blow) { busyUntil = since + 0.6; if (firstBlow < 0) firstBlow = since; }
                if (down) busyUntil = since + 1.0;
                if (since < Arrives) { earlyBlow |= k.TelegraphIn > 0 && k.TelegraphIn <= 0.45 || k.MeleeWindupIn > 0 && k.MeleeWindupIn <= 0.45 * c.SimHz; earlyHit |= down || since > LandedAt && k.Hp < k.MaxHp; }
                if (since < 5 || since >= Light && since < Light + Lasts) { if (blow) blowsCalm++; }
                if (grows >= 0 && down && since < grows + 1.3) { growKo = true; grows = -1; }
                if (rule != "off") { double g = w.Demo.Waking.GrowsFrom; if (g >= 0 && grows < 0) grows = since; }
                else if (grows < 0 && !down && since >= Light && (since >= busyUntil || since >= Light + Patience && !blow)) grows = since;
                if (grows >= 0 && since < grows + Lasts) { growBlow |= blow; growKo |= down; }
            }
            int now = Math.Sign(Math.Round(w.Match.HillSeconds.Azure - w.Match.HillSeconds.Crimson, 6));
            if (now != 0) { if (lead != 0 && now != lead) { turns++; if (since >= 0) turnsAfter++; } lead = now; }
            for (; head < w.EventHead; head++)
            {
                SimEvent e = w.Events[head % w.Events.Length];
                bool his = e.Cause.ToString().StartsWith("Kaiju");
                if (e.Type == SimEventType.KaijuKO) { kaijuKos++; if (since < 12) kosWaking++; }
                else if (e.Type == SimEventType.KaijuDamaged) { hurtAll += e.Value; if (since < 12) hurt12 += e.Value; }
                else if (e.Type == SimEventType.Hit && his) kaijuHits++;
                else if (e.Type == SimEventType.Death && his) kaijuKills++;
            }
        }
        o.WriteLine(string.Join("\t", new[] { seed.ToString(), enemy, rule, w.Match.Winner.ToString(), F(w.Match.HillSeconds.Azure), F(w.Match.HillSeconds.Crimson), side, F(leadAtHatch), turns.ToString(), turnsAfter.ToString(),
            kaijuHits.ToString(), kaijuKills.ToString(), kaijuKos.ToString(), kosWaking.ToString(), F(hurt12), F(hurtAll), F(hpAtHatch), F(firstBlow), B(earlyBlow), B(earlyHit), B(growBlow), B(growKo), blowsCalm.ToString(), F(grows) }));
        o.Flush();
    }

    static string B(bool v) => v ? "1" : "0";
    static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
}
