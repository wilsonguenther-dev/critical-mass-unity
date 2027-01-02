// A person in the player's seat of a headless match. Two things make it one: his hands are late, miss blows and skip dodges, by skill; and his
// side does not count him. In the game the computer fighters share out the work among themselves, whatever the player does; a bot in his seat
// would be given a job, and a Farmer would take the egg from the friend who feeds it. He does not pick up food by walking over it.
// On Balanced a newcomer, a middling and a strong player win about 67, 75 and 87 of 100 matches (release 3c78fd31).
using System;
using CriticalMass.Sim;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

public sealed class Person
{
    public static readonly string[] Names = { "newcomer", "middling", "strong" };

    readonly int _late;
    readonly bool _new, _strong;
    readonly double _misses, _ability, _jumps;
    readonly InputFrame[] _seen = new InputFrame[32];
    readonly InputFrame _scratch = SimInput.EmptyInput();
    bool _safe, _slips;

    public Person(string name)
    {
        int k = Array.IndexOf(Names, name);
        if (k < 0) throw new ArgumentException("a player is one of: bot, " + string.Join(", ", Names));
        _new = k == 0;
        _strong = k == 2;
        _late = k == 0 ? 10 : k == 1 ? 6 : 3;             // ticks of 1/30 s
        _misses = k == 0 ? 0.5 : k == 1 ? 0.25 : 0;
        _ability = k == 0 ? 0.15 : k == 1 ? 0.5 : 1;
        _jumps = k == 0 ? 0.1 : k == 1 ? 0.5 : 1;
        for (int i = 0; i < _seen.Length; i++) _seen[i] = Nothing();
    }

    static InputFrame Nothing()
    {
        InputFrame f = SimInput.EmptyInput();
        f.AimX = f.AimZ = double.NaN;
        return f;
    }

    /// <summary>One step of the match, in the order of MatchTick.Advance.</summary>
    public void Step(World w)
    {
        BotsState st = BotBrain.GetBotsState(w);
        Actor me = w.Actors[0];
        st.HumanDrivenTick = w.Tick;
        st.Role[0] = (byte)(Feeds(w) ? BotsState.RoleKaiju : BotsState.RoleHill);
        st.RoleSince[0] = w.Match.Time;
        InputFrame f = Hands(w);

        DemoHooks.BeginTick(w);
        BotReflex.BeginFills(w);
        SimInput.ApplyInput(w, 0, f);
        st.HumanDrivenTick = -10;
        BotBrain.BotsThink(w, SimStep.Dt(w.Config));
        me.MeatPickup = false;
        st.HumanDrivenTick = w.Tick;
        st.Job[0] = 0;
        st.HillSquad[0] = 0;
        st.Supply[0] = 0;
        st.Corrupt[0] = 0;
        st.Rally[0] = 0;
        int period = BotSkill.ThinkPeriod(w, 0, st.ThinkPeriod);
        if (me.Alive && (w.Tick % period == 0 || me.AiState == AiState.None)) BotFsm.ThinkBot(w, st, 0);
        for (int id = 1; id < w.ActorCount; id++)
        {
            BotBrain.FillBotInput(w, id, _scratch);
            DemoHooks.BotFrame(w, id, _scratch);
            SimInput.ApplyInput(w, id, _scratch);
        }
        st.HumanDrivenTick = -10;
        BotReflex.EndFills(w);
        SimStep.Step(w);
    }

    /// <summary>A Farmer does what his goal line says: the egg until the hatch, unless the other side cannot catch up there or runs away with the hill.</summary>
    bool Feeds(World w)
    {
        if (w.Actors[0].Cls != ClassId.Farmer || w.Match.Hatched) return false;
        bool az = w.Actors[0].Team == TeamId.Azure;
        double egg = w.Match.Allegiance.Azure - w.Match.Allegiance.Crimson, hill = w.Match.HillSeconds.Azure - w.Match.HillSeconds.Crimson, left = w.Config.HatchSeconds - w.Match.Time;
        if (!az) { egg = -egg; hill = -hill; }
        _safe = egg >= 100 + left - (_safe ? 30 : 0);
        _slips = -hill >= (_slips ? 20 : 30);
        return !_safe && !_slips && left > 15;
    }

    InputFrame Hands(World w)
    {
        InputFrame now = SimInput.EmptyInput();
        BotBrain.FillBotInput(w, 0, now);
        _seen[w.Tick & 31] = now;
        InputFrame o = Copy(_seen[(w.Tick - _late) & 31]);
        if (_new)
        {
            InputFrame eye = _seen[(w.Tick - 2) & 31];   // where he walks he sees at once
            o.MoveX = eye.MoveX;
            o.MoveZ = eye.MoveZ;
        }
        if (BotSkill.Roll(w, 0, 901, w.Tick / 10) < _misses) o.Attack = false;
        if (BotSkill.Roll(w, 0, 902, w.Tick / 10) >= _ability) o.Ability = false;
        if (!_strong)
        {
            o.Dodge = false;
            if (BotSkill.Roll(w, 0, 903, w.Tick / 15) >= _jumps) o.Jump = false;
        }
        if (_new && w.Tick % 240 < 45) o.MoveX = o.MoveZ = 0;   // he stops and reads
        return o;
    }

    static InputFrame Copy(InputFrame f)
    {
        InputFrame o = Nothing();
        foreach (System.Reflection.FieldInfo i in typeof(InputFrame).GetFields()) if (!i.IsStatic) i.SetValue(o, i.GetValue(f));
        return o;
    }
}
