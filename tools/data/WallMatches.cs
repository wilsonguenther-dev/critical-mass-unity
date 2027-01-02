// What a wall does to a match: one match per seed, class, seat and arm, one line of numbers each. Run by walls.sh.
//   out matches seed0 first step seats arms classes enemies
// seats: bot, new, mid, good (a person's late hands on the computer's plan, the same as in SecondHalfMatches.cs).
//        +stack   a Builder's hands press once more on the wall just built, when an enemy is within 9 steps of it
//        +walls   and they put a wall between him and an enemy 3 to 8 steps away, every 8 seconds at most
// arms:  words joined by '+': off | on (DemoConfig.TallWalls), foe (the enemy's Farmer is a Builder: the demo fields none), Name=number a field of that block or of BuildConfig
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;

public static class WallMatches
{
    public static int Main(string[] a)
    {
        int n = int.Parse(a[1]), seed0 = int.Parse(a[2]), first = int.Parse(a[3]), step = int.Parse(a[4]), job = 0;
        using (var o = new StreamWriter(Path.Combine(a[0], "part-" + first + ".tsv")) { NewLine = "\n" })
            for (int k = 0; k < n; k++)
                foreach (string cls in a[7].Split(','))
                    foreach (string seat in a[5].Split(','))
                    {
                        if (job++ % step != first) continue;
                        foreach (string arm in a[6].Split(',')) Play(o, seed0 + k, (ClassId)Enum.Parse(typeof(ClassId), cls), a[8], seat, arm);
                    }
        return 0;
    }

    static InputFrame[] _late;
    static int _stackAt, _stackX, _stackZ, _wallNext;

    static InputFrame Hands(World w, string seat)
    {
        string who = seat.Split('+')[0];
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
        if (seat.EndsWith("+walls") && w.Tick >= _wallNext && w.Actors[0].Alive && w.Actors[0].Cls == ClassId.Builder)
        {
            int e = -1;
            double best = 64;
            for (int j = 1; j < w.ActorCount; j++)
            {
                double dx = w.X[j] - w.X[0], dz = w.Z[j] - w.Z[0], d2 = dx * dx + dz * dz;
                if (w.Actors[j].Alive && !DemoHooks.Benched(w, j) && w.Actors[j].Team != w.Actors[0].Team && d2 > 9 && d2 < best) { best = d2; e = j; }
            }
            if (e >= 0)
            {
                double k = 2.2 / Math.Sqrt(best), x = w.X[0] + (w.X[e] - w.X[0]) * k, z = w.Z[0] + (w.Z[e] - w.Z[0]) * k;
                if (BuilderWalls.Refusal(w, 0, x, z) == 0) { f.AimX = x; f.AimZ = z; f.Terraform = true; f.Attack = false; _wallNext = w.Tick + 240; return f; }
            }
        }
        if (seat.Contains("+") && w.Tick == _stackAt)
        {
            bool near = false;
            for (int j = 1; j < w.ActorCount; j++)
                near |= w.Actors[j].Alive && w.Actors[j].Team != w.Actors[0].Team && Math.Abs(w.X[j] - _stackX) + Math.Abs(w.Z[j] - _stackZ) < 9;
            if (near) { f.AimX = _stackX + 0.5; f.AimZ = _stackZ + 0.5; f.Terraform = true; f.Attack = false; }
        }
        return f;
    }

    static void Play(StreamWriter o, int seed, ClassId cls, string enemies, string seat, string arm)
    {
        GameConfig c = GameConfig.CreateDefault();
        DemoRules.ApplySandbox(c);
        c.Depth.Demo.Bots.Play((BotMix)Enum.Parse(typeof(BotMix), enemies));
        foreach (string p in arm.Split('+'))
        {
            if (p == "off" || p == "foe") continue;
            if (p == "on") { c.Depth.Demo.TallWalls.On = true; continue; }
            string[] kv = p.Split('=');
            object block = typeof(TallWallsDemoConfig).GetField(kv[0]) != null ? (object)c.Depth.Demo.TallWalls : c.Depth.Build;
            System.Reflection.FieldInfo f = block.GetType().GetField(kv[0]) ?? throw new Exception(kv[0]);
            f.SetValue(block, Convert.ChangeType(kv[1], f.FieldType, CultureInfo.InvariantCulture));
        }
        World w = World.CreateWorld(new WorldOptions { Seed = seed, TeamSize = DemoRules.TeamSize(c), HumanTeam = TeamId.Azure, HumanClass = cls, Config = c, BotDifficulty = BotDifficulty.Easy });
        _late = null;
        _stackAt = -1;
        _wallNext = 0;
        if (arm.Split('+').Contains("foe"))
            for (int i = 0; i < w.ActorCount; i++)
                if (w.Actors[i].Team == TeamId.Crimson && w.Actors[i].Cls == ClassId.Farmer && !DemoHooks.Benched(w, i)) { w.Actors[i].Cls = ClassId.Builder; w.Actors[i].MaxHp = w.Actors[i].Hp = c.Class(ClassId.Builder).MaxHp; }
        InputFrame scratch = SimInput.EmptyInput();
        int n = w.ActorCount, head = 0, hz = (int)c.SimHz;
        // walls: by the player, his side's computers, the other side; raised the same; broken by blows, gone by time
        var built = new int[3]; var raised = new int[3]; int blown = 0, aged = 0;
        // held: an enemy of a wall pushes at it and does not get on; meet: how often that began; 0 = at a short one, 1 = at a tall one
        var held = new double[2]; var meet = new int[2]; var worst = new double[2]; var run = new int[n]; var gap = new int[n]; var kind = new int[n];
        // own: a friend of the wall's builder pushes at it; stuck: wants to walk, and 3 s later is not 1 step away, no fight, no stun
        double own = 0; var ownBy = new double[4]; int stuck = 0, stuckAtWall = 0, stuckMe = 0;
        // across: an enemy within 2.5 steps of a wall, on the side it was not built from: how long until it is on the other side, or gone
        var at = new int[n]; var from = new int[n]; var side = new double[n]; var across = new int[2]; var acrossTime = new double[2]; var away = new int[2]; var held3 = new int[2];
        int fools = 0, shut = 0;
        var px = new double[n]; var pz = new double[n]; var since = new int[n]; var counted = new bool[n]; var hits = new int[n];
        int kosA = 0, kosC = 0, mine = 0, falls = 0;
        var kindOf = new Dictionary<int, byte>();
        for (int t = 0; t < (int)((c.MatchSeconds + 5) * c.SimHz) && w.Match.Phase != MatchPhase.Ended; t++)
        {
            MatchTick.Advance(w, seat == "bot" ? null : Hands(w, seat), scratch);
            for (; head < w.EventHead; head++)
            {
                SimEvent e = w.Events[head % World.EventCapacity];
                if (e.Type == SimEventType.WallBuilt && e.Value > 0)
                {
                    built[Side(w, e.A)]++;
                    if (e.A == 0) { _stackAt = w.Tick + 22; _stackX = (int)e.X; _stackZ = (int)e.Z; }
                }
                else if (e.Type == SimEventType.Terraform && (int)e.Value == Terraform.Placed && w.Actors[e.A].Cls == ClassId.Builder) raised[Side(w, e.A)]++;
                else if (e.Type == SimEventType.BarricadeBroken) { if ((int)e.Value == Barricades.BarricadeDestroyed) blown++; else aged++; }
                else if (e.Type == SimEventType.Death) { if (w.Actors[e.A].Team == TeamId.Azure) kosA++; else kosC++; if (e.A == 0) falls++; if (e.B == 0) mine++; }
                else if (e.Type == SimEventType.StructureHit && e.A >= 0) hits[e.A] = w.Tick;
            }
            for (int i = 0; i < n; i++)
            {
                Actor a = w.Actors[i];
                InputFrame f = w.Inputs[i];
                double ml = Math.Sqrt(f.MoveX * f.MoveX + f.MoveZ * f.MoveZ);
                bool free = a.Alive && !DemoHooks.Benched(w, i) && a.HitStunTicks <= 0 && a.StandUp <= 0;
                int wall = -1;
                if (free && ml > 0.3)
                    for (int q = 1; q <= 3 && wall < 0; q++)
                    {
                        int cx = (int)Math.Floor(w.X[i] + f.MoveX / ml * q * 0.35), cz = (int)Math.Floor(w.Z[i] + f.MoveZ / ml * q * 0.35);
                        if (!MapGrid.InBounds(w.Map, cx, cz)) break;
                        byte b = w.Map.Cells[cz * w.Map.Width + cx];
                        if (b == Cell.LowWall || b == Cell.Barricade) wall = cz * w.Map.Width + cx;
                        else if (!MapGrid.IsWalkableType(b)) break;
                    }
                if (wall >= 0)
                {
                    int tall = w.Map.Cells[wall] == Cell.Barricade ? 1 : 0;
                    bool his = false;
                    foreach (Barricade b in w.Barricades) if (b.Active && b.Cz * w.Map.Width + b.Cx == wall) { his = b.Team == a.Team; break; }
                    if (his) { own += 1.0 / hz; ownBy[tall + (i == 0 ? 2 : 0)] += 1.0 / hz; }
                    else
                    {
                        if (run[i] == 0) meet[tall]++;
                        run[i]++;
                        gap[i] = 0;
                        held[tall] += 1.0 / hz;
                        worst[tall] = Math.Max(worst[tall], run[i] / (double)hz);
                        if (run[i] % (3 * hz) == 0 && w.Tick - hits[i] > 2 * hz) fools++;   // 3 s at a wall and no blow at it
                    }
                }
                else if (run[i] > 0 && ++gap[i] > hz / 2) run[i] = gap[i] = 0;
                // across
                if (a.Alive && !DemoHooks.Benched(w, i))
                {
                    if (at[i] == 0)
                        foreach (Barricade b in w.Barricades)
                        {
                            if (!b.Active || b.Team == a.Team || b.Owner >= n || w.Actors[b.Owner].Cls != ClassId.Builder) continue;
                            double ex = w.X[i] - b.Cx - 0.5, ez = w.Z[i] - b.Cz - 0.5;
                            if (ex * ex + ez * ez > 4 || !Line(w, b, out bool alongX)) continue;
                            double s = alongX ? ez : ex, mineSide = alongX ? w.Z[b.Owner] - b.Cz - 0.5 : w.X[b.Owner] - b.Cx - 0.5;
                            if (s * mineSide >= 0) continue;
                            at[i] = (b.Cz * w.Map.Width + b.Cx) * 2 + (alongX ? 1 : 0); from[i] = w.Tick; side[i] = s; kind[i] = w.Map.Cells[b.Cz * w.Map.Width + b.Cx] == Cell.Barricade ? 1 : 0;
                            break;
                        }
                    else
                    {
                        int cell = at[i] >> 1;
                        double ex = w.X[i] - cell % w.Map.Width - 0.5, ez = w.Z[i] - cell / w.Map.Width - 0.5, s = (at[i] & 1) == 1 ? ez : ex;
                        if (w.Map.Cells[cell] == Cell.Barricade) kind[i] = 1;
                        if (s * side[i] < 0 && Math.Abs(s) > 0.5) { if (w.Tick - from[i] >= 3 * hz) held3[kind[i]]++; across[kind[i]]++; acrossTime[kind[i]] += (w.Tick - from[i]) / (double)hz; at[i] = 0; }
                        else if (ex * ex + ez * ez > 25) { if (w.Tick - from[i] >= 3 * hz) held3[kind[i]]++; away[kind[i]]++; at[i] = 0; }
                    }
                }
                else at[i] = 0;
                // stuck
                double dx = w.X[i] - px[i], dz = w.Z[i] - pz[i];
                if (!free || ml < 0.3 || f.Attack || a.SwingPending || dx * dx + dz * dz > 1) { px[i] = w.X[i]; pz[i] = w.Z[i]; since[i] = w.Tick; counted[i] = false; }
                else if (!counted[i] && w.Tick - since[i] > 3 * hz)
                {
                    counted[i] = true;
                    stuck++;
                    bool near = false;
                    foreach (Barricade b in w.Barricades) near |= b.Active && Math.Abs(b.Cx + 0.5 - w.X[i]) < 2 && Math.Abs(b.Cz + 0.5 - w.Z[i]) < 2;
                    if (near) stuckAtWall++;
                    if (near && i == 0) stuckMe++;
                    if (near && Environment.GetEnvironmentVariable("WALLS_SAY") != null) Console.WriteLine($"{seed} {arm} t{w.Tick} {i} {a.Cls} {a.Team} {a.AiState} at {w.X[i]:0.0},{w.Z[i]:0.0} wants {f.MoveX:0.0},{f.MoveZ:0.0} {Around(w, i)}");
                }
                if (w.Tick % (hz * 5) == i && a.Alive && !DemoHooks.Benched(w, i) && arm.Contains("on") && MapGrid.IsWalkable(w.Map, (int)Math.Floor(w.X[i]), (int)Math.Floor(w.Z[i])) && !DemoHooks.ReachesHill(w, w.X[i], w.Z[i])) shut++;
            }
        }
        var row = new List<string> { seed.ToString(), cls.ToString(), enemies, seat, arm, w.Match.Winner.ToString(), F(w.Match.HillSeconds.Azure), F(w.Match.HillSeconds.Crimson), mine.ToString(), falls.ToString(), kosC.ToString(), kosA.ToString() };
        for (int s = 0; s < 3; s++) { row.Add(built[s].ToString()); row.Add(raised[s].ToString()); }
        row.AddRange(new[] { blown.ToString(), aged.ToString(), F(held[0]), meet[0].ToString(), F(worst[0]), F(held[1]), meet[1].ToString(), F(worst[1]), F(ownBy[0]), F(ownBy[1]), F(ownBy[2]), F(ownBy[3]), across[0].ToString(), F(acrossTime[0]), away[0].ToString(), across[1].ToString(), F(acrossTime[1]), away[1].ToString(), held3[0].ToString(), held3[1].ToString(), stuckMe.ToString(), stuck.ToString(), stuckAtWall.ToString(), fools.ToString(), shut.ToString() });
        o.WriteLine(string.Join("\t", row));
        o.Flush();
    }

    /// The squares round him, a row of z at a time: . open, l low, t tall, L and T his own side's, # the rest.
    static string Around(World w, int i)
    {
        var b = new System.Text.StringBuilder();
        for (int z = (int)w.Z[i] - 3; z <= (int)w.Z[i] + 3; z++)
        {
            b.Append(" /");
            for (int x = (int)w.X[i] - 3; x <= (int)w.X[i] + 3; x++)
            {
                byte c = w.Map.Cells[z * w.Map.Width + x];
                bool own = DemoHooks.HopsTall(w, i, x, z);
                b.Append(c == Cell.LowWall ? 'l' : c == Cell.Barricade ? own ? 'T' : 't' : w.Map.Lift[z * w.Map.Width + x] > 0 ? (char)('0' + w.Map.Lift[z * w.Map.Width + x]) : MapGrid.IsWalkableType(c) ? '.' : '#');
            }
        }
        return b.ToString();
    }

    /// Does the wall this square belongs to run along x?
    static bool Line(World w, Barricade b, out bool alongX)
    {
        alongX = false;
        foreach (Barricade o in w.Barricades)
            if (o.Active && o != b && o.Owner == b.Owner && Math.Abs(o.Cx - b.Cx) + Math.Abs(o.Cz - b.Cz) == 1) { alongX = o.Cz == b.Cz; return true; }
        return false;
    }

    static int Side(World w, int i) => i == 0 ? 0 : w.Actors[i].Team == TeamId.Azure ? 1 : 2;
    static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
}
