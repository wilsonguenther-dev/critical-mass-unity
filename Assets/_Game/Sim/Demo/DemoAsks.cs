// Demo tools: everything a line on the sandbox match screen can ask of a player, and how the match shows that he has done it. Pure
// sim, so that the no-Unity tests can play each of them through (GoalsDoableTests); the words are in Runtime, and DemoAskWordsTests holds
// every line against this list. A new line needs its ask here, and an ask that nobody can finish in the demo's rules fails there.
using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Core
{
    /// <summary>One thing a line asks for. None = the line only tells him something.</summary>
    public enum DemoAsk
    {
        None,

        // everybody
        StandOnTheHill, PushThemOff, FeedTheEgg, FeedCrystals, PickItUp, DropTheLoad, KeepAway, KnockItDown, HandOver, KnockThePillar,

        // the goal of each class (the Farmer's is FeedTheEgg)
        KnockOutOnTheHill, OpenTheHillWall, HitWithTnt, BuildAWall, HealAFriend,

        // the rest of the first jobs, and the Builder's own wall
        WalkToTheBridge, Dig, PutBack, ThrowTnt, BlowAHole, StackIt, StayWithAFriend, BreakMyWall,
    }

    /// <summary>What he presses for it. Walk = only his feet.</summary>
    public enum AskButton { Walk, Attack, DigPlace, Interact, Throw }

    /// <summary>What holding the button does where he stands now; the prompt names the button for it (DemoHudView.ApplyPrompt).</summary>
    public enum HandJob { None, FeedBiomass, FeedCrystals, PickUpBiomass, PickUpCrystals }

    /// <summary>Where the screen names the button of an ask: in the line itself, in the prompt under the fighter once he is there, or
    /// beside the picture of his weapon, which is always on. Feet = no button.</summary>
    public enum KeyPlace { Feet, Line, Prompt, Weapon }

    public static class DemoAsks
    {
        /// <summary>No load is of use any more: the egg has hatched, or it will hatch wild whatever anybody brings.</summary>
        public static bool NothingEats(World w) => w.Match.Hatched || w.Match.BerserkLocked;

        /// <summary>He holds the button at a bulb or a crystal that is of no use any more. The rules let him; the screen says so while he does it.</summary>
        public static bool DigsForNothing(World w, int me) => NothingEats(w) && w.Actors[me].Alive && w.Actors[me].GatherNodeId >= 0;

        /// <summary>The one rule for the prompt and for the player in the tests who presses only what the screen names. The egg comes before
        /// everything else he could do there.</summary>
        public static HandJob AtHand(World w, int me)
        {
            Actor a = w.Actors[me];
            if (w.Match.Hatched || !a.Alive) return HandJob.None;
            if (DemoHooks.FeedsHere(w, me))
            {
                if (a.Carry == CarryKind.Corruption) return HandJob.FeedCrystals;
                if (!w.Match.BerserkLocked) return HandJob.FeedBiomass;   // a wild one is nobody's: then the line says how to put it down
            }
            int node = NothingEats(w) ? -1 : SimResources.GatherNode(w, me);
            return node < 0 ? HandJob.None : w.Nodes[node].Kind == NodeKind.Corruption ? HandJob.PickUpCrystals : HandJob.PickUpBiomass;
        }

        public static KeyPlace KeyOf(DemoAsk a)
        {
            switch (a)
            {
                case DemoAsk.FeedTheEgg:
                case DemoAsk.FeedCrystals:
                case DemoAsk.HandOver: return KeyPlace.Prompt;
                case DemoAsk.PushThemOff:
                case DemoAsk.KnockItDown:
                case DemoAsk.KnockThePillar:
                case DemoAsk.BreakMyWall: return KeyPlace.Weapon;
                default: return ButtonOf(a) == AskButton.Walk ? KeyPlace.Feet : KeyPlace.Line;
            }
        }

        /// <summary>The goal of a class in the demo's rules. The hut and its levels are off there, so a Miner cannot bank ore; the cracked walls
        /// round the hill are real, his blows open them, and every one is a new way in for his team.</summary>
        public static DemoAsk OfClass(ClassId c)
        {
            switch (c)
            {
                case ClassId.Warrior: return DemoAsk.KnockOutOnTheHill;
                case ClassId.Farmer: return DemoAsk.FeedTheEgg;
                case ClassId.Miner: return DemoAsk.OpenTheHillWall;
                case ClassId.Demolitions: return DemoAsk.HitWithTnt;
                case ClassId.Builder: return DemoAsk.BuildAWall;
                case ClassId.Healer: return DemoAsk.HealAFriend;
                default: throw new ArgumentOutOfRangeException(nameof(c), c, "a class without a goal");
            }
        }

        /// <summary>What a step of the guide asks for. A step that is not in this list is a mistake, not a step that asks for nothing.</summary>
        public static DemoAsk OfStep(GuideStep s)
        {
            switch (s)
            {
                case GuideStep.Crown:
                case GuideStep.Ring:
                case GuideStep.Follow:
                case GuideStep.Stand: return DemoAsk.StandOnTheHill;
                case GuideStep.Bush:
                case GuideStep.Gather:
                case GuideStep.Throw:
                case GuideStep.Feed: return DemoAsk.FeedTheEgg;
                case GuideStep.Pillar: return DemoAsk.KnockThePillar;
                case GuideStep.Bridge: return DemoAsk.WalkToTheBridge;
                case GuideStep.Dig: return DemoAsk.Dig;
                case GuideStep.PutBack: return DemoAsk.PutBack;
                case GuideStep.ThrowTnt: return DemoAsk.ThrowTnt;
                case GuideStep.LandTnt:
                case GuideStep.ThrowAgain: return DemoAsk.BlowAHole;
                case GuideStep.Wall: return DemoAsk.BuildAWall;
                case GuideStep.Stack: return DemoAsk.StackIt;
                case GuideStep.BreakOwn: return DemoAsk.BreakMyWall;
                case GuideStep.Friends: return DemoAsk.StayWithAFriend;
                case GuideStep.Heal: return DemoAsk.HealAFriend;
                case GuideStep.None:
                case GuideStep.Quiet:
                case GuideStep.Who:
                case GuideStep.Scores:
                case GuideStep.Crater:
                case GuideStep.Walls:
                case GuideStep.KeepUp:
                case GuideStep.HillWins:
                case GuideStep.EggNews:
                case GuideStep.Hatch: return DemoAsk.None;   // what follows from the hatch is an ask of its own
                default: throw new ArgumentOutOfRangeException(nameof(s), s, "say what this step asks for");
            }
        }

        public static AskButton ButtonOf(DemoAsk a)
        {
            switch (a)
            {
                case DemoAsk.PushThemOff:
                case DemoAsk.KnockItDown:
                case DemoAsk.KnockThePillar:
                case DemoAsk.KnockOutOnTheHill:
                case DemoAsk.OpenTheHillWall:
                case DemoAsk.HealAFriend:
                case DemoAsk.BreakMyWall: return AskButton.Attack;
                case DemoAsk.FeedTheEgg:
                case DemoAsk.FeedCrystals:
                case DemoAsk.HandOver: return AskButton.Interact;
                case DemoAsk.DropTheLoad: return AskButton.Throw;
                case DemoAsk.HitWithTnt:
                case DemoAsk.BuildAWall:
                case DemoAsk.Dig:
                case DemoAsk.PutBack:
                case DemoAsk.ThrowTnt:
                case DemoAsk.BlowAHole:
                case DemoAsk.StackIt: return AskButton.DigPlace;
                default: return AskButton.Walk;
            }
        }

        /// <summary>Can it be done in this match now? Nobody is told to open a wall when none is left.</summary>
        public static bool CanDo(DemoAsk a, World w)
        {
            if (a == DemoAsk.FeedTheEgg || a == DemoAsk.FeedCrystals || a == DemoAsk.HandOver) return !w.Match.Hatched && w.Kaiju.State == KaijuState.Egg;
            if (a != DemoAsk.OpenTheHillWall) return true;
            for (int i = 0; i < w.Map.Cells.Length; i++) if (HillWall(w, i)) return true;
            return false;
        }

        /// <summary>The ring wall stands this far outside the hill, u. The egg's yard has cracked walls too, and those are not "by the hill".</summary>
        public const double ByTheHill = 7;

        /// <summary>Is square i a cracked wall by the hill that still stands?</summary>
        public static bool HillWall(World w, int i)
        {
            byte c = w.Map.Cells[i];
            if (c != Cell.BreakableIntact && c != Cell.BreakableCracked) return false;
            double dx = i % w.Map.Width + 0.5 - w.Map.Hill.X, dz = i / w.Map.Width + 0.5 - w.Map.Hill.Z, r = w.Config.Hill.Radius + ByTheHill;
            return dx * dx + dz * dz <= r * r;
        }

        /// <summary>Does one stand so near to fighter me?</summary>
        public static bool HillWallNear(World w, int me, double near)
        {
            int x0 = Math.Max(0, (int)(w.X[me] - near)), x1 = Math.Min(w.Map.Width - 1, (int)(w.X[me] + near)), z0 = Math.Max(0, (int)(w.Z[me] - near)), z1 = Math.Min(w.Map.Height - 1, (int)(w.Z[me] + near));
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    double dx = x + 0.5 - w.X[me], dz = z + 0.5 - w.Z[me];
                    if (dx * dx + dz * dz <= near * near && HillWall(w, z * w.Map.Width + x)) return true;
                }
            return false;
        }

        /// <summary>Is fighter i a friend of me who could use a heal?</summary>
        public static bool HurtFriend(World w, int me, int i) =>
            i != me && w.Actors[i].Alive && w.Actors[i].Team == w.Actors[me].Team && !DemoHooks.Benched(w, i) && w.Actors[i].Hp < w.Actors[i].MaxHp - 1;

        /// <summary>Is there something to do it with at this moment? A line that stays until it is done goes by this: a bulb that has something, a
        /// friend who is hurt.</summary>
        public static bool Now(DemoAsk a, World w, int me)
        {
            if (!CanDo(a, w)) return false;
            if (a == DemoAsk.FeedTheEgg) return BulbLeft(w);
            if (a != DemoAsk.HealAFriend) return true;
            for (int i = 0; i < w.ActorCount; i++) if (HurtFriend(w, me, i)) return true;
            return false;
        }

        /// <summary>Has any bulb on the map something to pick up?</summary>
        public static bool BulbLeft(World w)
        {
            foreach (ResourceNode n in w.Nodes) if (n.Kind == NodeKind.Biomass && n.Charges > 0) return true;
            return false;
        }

        /// <summary>True when event e shows fighter me doing it. The asks that are done with the feet alone have no event: false.</summary>
        public static bool Did(DemoAsk a, SimEvent e, World w, int me)
        {
            if (e == null || w == null || me < 0) return false;
            switch (a)
            {
                case DemoAsk.KnockOutOnTheHill:
                    if (e.Type != SimEventType.Death || e.B != me || e.A == me) return false;
                    double dx = e.X - w.Map.Hill.X, dz = e.Z - w.Map.Hill.Z, r = w.Config.Hill.Radius;
                    return dx * dx + dz * dz < r * r;
                case DemoAsk.FeedTheEgg: return e.Type == SimEventType.DeliverBiomass && e.A == me && e.Value > 0;
                case DemoAsk.FeedCrystals: return e.Type == SimEventType.DeliverCorruption && e.A == me && e.Value > 0;
                case DemoAsk.KnockItDown: return e.Type == SimEventType.KaijuKO;   // it takes more than one: whose blow was the last does not matter
                case DemoAsk.HandOver: return e.Type == SimEventType.Handoff && e.A == me && e.Value > 0;
                case DemoAsk.KnockThePillar: return e.Type == SimEventType.Topple && e.A == me && e.Value == Topple.Ramp;
                case DemoAsk.OpenTheHillWall: return e.Type == SimEventType.WallBreak && e.A == me && e.Value == Cell.BreakableDestroyed;
                case DemoAsk.HitWithTnt: return e.Type == SimEventType.Explosion && e.A == me && e.Value >= 1;
                case DemoAsk.ThrowTnt: return e.Type == SimEventType.TntThrown && e.A == me;
                case DemoAsk.BuildAWall: return e.Type == SimEventType.WallBuilt && e.A == me && e.B >= 0 && e.Value > 0;
                case DemoAsk.HealAFriend: return e.Type == SimEventType.HealLanded && e.B == me && e.A != me && e.Value > 0;
                case DemoAsk.Dig:
                case DemoAsk.BlowAHole: return e.Type == SimEventType.Terraform && e.A == me && e.Value == Terraform.Dug;
                case DemoAsk.PutBack:
                case DemoAsk.StackIt: return e.Type == SimEventType.Terraform && e.A == me && e.Value == Terraform.Placed;
                default: return false;
            }
        }
    }
}
