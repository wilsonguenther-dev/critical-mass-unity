using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Game
{
    /// <summary>What is true in the match now, read from the rules and not from the screen's own numbers.</summary>
    public struct GoalFacts
    {
        public ClassId Cls;
        public TeamId Team;
        public bool Alive, Egg, CrackedWall, BushLeft, PillarStands, FriendHurt, EnemyOnHill, KaijuDown;
        public CarryKind Carry;
        public int Load, Blocks;
        public double ToEgg;
        /// <summary>Metres from the edge of the hill (0 = on it), and is he on the healing spot of his base?</summary>
        public double ToHill;
        public bool OnPad;
        public KaijuState Kaiju;
        public HillState Hill;
        /// <summary>The classes of his friends who stand on the hill, a bit each; how many of the others do; is one of them near the egg with food for it?</summary>
        public int FriendsOnHill, FoesOnHill;
        public bool FoodComes;

        public static GoalFacts Of(World w, int me)
        {
            var f = new GoalFacts { Kaiju = KaijuState.Egg };
            if (me < 0 || me >= w.ActorCount) return f;
            Actor a = w.Actors[me];
            f.Cls = a.Cls;
            f.Team = a.Team;
            f.Hill = w.Match.HillState;
            f.Alive = a.Alive;
            f.Carry = a.Carry;
            f.Load = a.CarryAmount + a.CarryMeat;
            f.Blocks = w.Terraform != null && w.Terraform.Carried != null ? w.Terraform.Carried[me] : 0;
            f.Egg = !w.Match.Hatched && w.Config.HatchSeconds <= w.Config.MatchSeconds;
            f.CrackedWall = DemoAsks.CanDo(DemoAsk.OpenTheHillWall, w);
            f.Kaiju = w.Kaiju != null ? w.Kaiju.State : KaijuState.Egg;
            f.KaijuDown = w.Kaiju != null && w.Kaiju.KoIn > 0;
            f.ToEgg = Distance(w, me, w.Map.Shrine.X, w.Map.Shrine.Z) - w.Map.Shrine.SolidR;
            f.ToHill = Math.Max(0, Distance(w, me, w.Map.Hill.X, w.Map.Hill.Z) - w.Config.Hill.Radius);
            f.OnPad = HillLead.OnPad(w, me);
            foreach (ResourceNode n in w.Nodes) f.BushLeft |= n.Kind == NodeKind.Biomass && n.Charges > 0;
            for (int i = 0; w.Topple != null && w.Topple.Fallen != null && i < w.Topple.Fallen.Length; i++) f.PillarStands |= w.Topple.Fallen[i] == 0;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor o = w.Actors[i];
                if (i == me || !o.Alive || DemoHooks.Benched(w, i)) continue;
                if (CriticalMass.Sim.Core.Hill.Inside(w, i)) { if (o.Team == a.Team) f.FriendsOnHill |= 1 << (int)o.Cls; else f.FoesOnHill++; }
                f.FoodComes |= f.Egg && o.Team != a.Team && o.Carry == CarryKind.Biomass && o.CarryAmount > 0 && Distance(w, i, w.Map.Shrine.X, w.Map.Shrine.Z) <= 22;
                f.FriendHurt |= o.Team == a.Team && o.Hp < o.MaxHp - 0.5;
                f.EnemyOnHill |= o.Team != a.Team && Distance(w, i, w.Map.Hill.X, w.Map.Hill.Z) <= w.Config.Hill.Radius + 1;
            }
            return f;
        }

        static double Distance(World w, int i, double x, double z) => Math.Sqrt((w.X[i] - x) * (w.X[i] - x) + (w.Z[i] - z) * (w.Z[i] - z));
    }

    /// <summary>
    /// Does a goal line name something that cannot be done now? It goes by the words a player reads, so it also finds a line whose own
    /// conditions are wrong. A line it does not know passes: GoalCheckTests names the lines it must know.
    /// </summary>
    public static class GoalCheck
    {
        /// <summary>Why the line is impossible now, or null. Pure (tests).</summary>
        public static string Impossible(string line, in GoalFacts f)
        {
            if (string.IsNullOrEmpty(line)) return null;
            bool Says(string words) => line.IndexOf(words, StringComparison.OrdinalIgnoreCase) >= 0;
            if (!f.Alive) return "he is knocked out";
            if (Says("stand on the hill") || Says("you are on the hill")) return f.ToHill > 1.5 ? "he is not on the hill" : null;
            if (Says("point a second"))
            {
                HillState whose = Says("your team") ? (f.Team == TeamId.Azure ? HillState.Azure : HillState.Crimson) : Says("azure") ? HillState.Azure : HillState.Crimson;
                return f.Hill != whose ? "they do not hold the hill" : null;
            }
            if (line.StartsWith("Your ", StringComparison.Ordinal) && Says("holds the hill"))
            {
                if (f.Hill != (f.Team == TeamId.Azure ? HillState.Azure : HillState.Crimson) || f.FoesOnHill > 0) return "they do not hold the hill unchallenged";
                bool named = false;
                for (int c = 0; c < 6; c++) named |= (f.FriendsOnHill & (1 << c)) != 0 && Says("Your " + CriticalMass.Runtime.Hud.KillWords.ClassNames[c] + " ");
                if (!named) return "no such friend is on the hill";
                if (Says("feed the egg") && f.Load == 0 && !f.BushLeft) return "no bulb has anything left";
            }
            if (Says("carrier")) return Says(f.Team.ToString()) ? "that is his own team" : !f.FoodComes ? "nobody brings food" : null;
            if (Says("more than") && Says(f.Team.ToString())) return "that is his own team";
            if (Says("healing spot")) return !f.OnPad ? "he is not on the healing spot" : null;
            if (Says("nothing eats this")) return f.Load == 0 ? "he carries nothing" : f.Egg ? "there is an egg to feed" : null;
            if (Says("it chose") || Says("the kaiju chose"))
                return Says("nobody") ? null : Says("azure") && f.Kaiju != KaijuState.Azure || Says("crimson") && f.Kaiju != KaijuState.Crimson ? "the kaiju is not theirs" : null;
            if ((Says("egg") || Says("feed")) && !f.Egg) return "there is no egg any more";
            if (Says("crystal") && Says("egg") && (f.Carry != CarryKind.Corruption || f.Load == 0)) return "he carries no dark crystal";
            if (Says("biomass") && Says("to the egg") && (f.Carry == CarryKind.Corruption || f.Load == 0)) return "he carries no biomass";
            if (Says("here to feed")) return f.Load == 0 ? "his hands are empty" : f.ToEgg > 8 ? "he is not at the egg" : null;
            if (Says("to pick it up")) return f.Load > 0 ? "he holds it already" : !f.Egg ? "there is no egg any more" : null;
            if (Says("glowing bulb") && f.Load == 0 && !f.BushLeft) return "no bulb has anything left";
            if (Says("over the pillar") && !f.PillarStands) return "no pillar stands any more";
            if (Says("cracked wall")) return f.Cls != ClassId.Miner ? "he is not a Miner" : !f.CrackedWall ? "no cracked wall is left" : null;
            if (Says("dig it away") && f.Cls != ClassId.Miner) return "he is not a Miner";
            if (Says("put it back") || Says("puts it back")) return f.Cls != ClassId.Miner ? "he is not a Miner" : f.Blocks == 0 ? "he has no ground to put back" : null;
            if ((Says("throw TNT") || Says("with TNT")) && f.Cls != ClassId.Demolitions) return "he has no TNT";
            if ((Says("build a wall") || Says("stack it")) && f.Cls != ClassId.Builder) return "he is not a Builder";
            if (Says("hurt friend")) return f.Cls != ClassId.Healer ? "he is not a Healer" : !f.FriendHurt ? "no friend is hurt" : null;
            if (Says("off the hill") && Says("push")) return !f.EnemyOnHill ? "no enemy is on the hill" : Says(f.Team.ToString()) ? "that is his own team" : null;
            if (Says("your kaiju") && f.Kaiju != (f.Team == TeamId.Azure ? KaijuState.Azure : KaijuState.Crimson)) return "the kaiju is not his team's";
            if ((Says("wild kaiju") || Says("kaiju is wild")) && f.Kaiju != KaijuState.Berserk) return "the kaiju is not wild";
            if (Says("'s kaiju is close")) return f.KaijuDown ? "the kaiju is down" : Says("azure") != (f.Kaiju == KaijuState.Azure) ? "the kaiju is not theirs" : null;
            return null;
        }
    }
}
