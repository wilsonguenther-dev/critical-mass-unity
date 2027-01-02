using System;
using CriticalMass.Runtime.Flow;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Runtime.Hud.Player
{
    /// <summary>
    /// The true reason, in a few plain words, why a wall, a hole, a throw or a pick-up did not happen. ActionTags has a word for each code; but one
    /// code can stand for several places (the Builder on the hill read "too close to a base", and no base was near), so this looks at the World
    /// where he tried it. Capitals like the other tags; the demo's line writes them as a sentence. Pure, only reads.
    /// </summary>
    public static class WhyNot
    {
        static readonly string[] Places =
        {
            "CAN'T BUILD HERE", "TOO CLOSE TO A BASE", "TOO CLOSE TO THE EGG", "NOT ON THE HILL", "TOO CLOSE TO THE HILL", "TOO CLOSE TO A BULB", "TOO CLOSE TO THE CRYSTALS", "TOO CLOSE TO A SPRING",
        };
        static readonly string[] PlacesSmall = Array.ConvertAll(Places, s => s.ToLowerInvariant());

        public static string Place(KeepOut k) => Places[(int)k];
        /// <summary>The same for the prompt, which writes small.</summary>
        public static string PlaceSmall(KeepOut k) => PlacesSmall[(int)k];

        public const string StepBack = "STEP BACK, YOU'RE IN THE WAY", Wait = "WAIT A MOMENT", NoGroundThere = "NO GROUND THERE", NotOnABridge = "NOT ON A BRIDGE", SomethingThere = "SOMETHING STANDS THERE",
            NoGroundInReach = "NO GROUND IN REACH", LoadFull = "YOU CAN'T CARRY MORE GROUND", NoBlock = "NO BLOCK TO PLACE: DIG ONE FIRST", NoHole = "NO HOLE THERE TO FILL", NotGround = "ONLY GROUND CAN BE DUG", ClosesTheWay = "THAT WOULD CLOSE THE WAY",
            SomeoneThere = "SOMEONE IS STANDING THERE", HoldsBiomass = "FIRST TAKE YOUR BIOMASS TO THE EGG", HoldsCrystals = "FIRST TAKE YOUR CRYSTALS TO THE EGG", NothingLeft = "NOTHING LEFT HERE",
            NotForHim = "YOUR CLASS CAN'T TAKE DARK CRYSTALS", HandsFull = "YOU CAN'T CARRY MORE", NoButton = "YOUR CLASS HAS NOTHING ON THIS BUTTON", AtTheEgg = "THIS ONLY WORKS AT THE EGG", BringBiomass = "FIRST PICK UP BIOMASS FOR THE EGG",
            NothingToClean = "NOTHING TO CLEAN NOW", GettingUp = "YOU'RE GETTING UP", JustHit = "YOU'VE JUST BEEN HIT", KaijuHit = "THE KAIJU JUST HIT YOU", SwingFirst = "FINISH YOUR SWING FIRST", NothingEats = "NOTHING EATS THIS NOW";
        /// <summary>The throw button with crystals in hand (a sentence already: it is the prompt's).</summary>
        public const string CrystalsStay = "Dark crystals can't be thrown", NothingToThrow = "Nothing to throw yet";

        /// <summary>A refused wall or block: code of BuilderWalls, tried at (x, z).</summary>
        public static string Wall(World w, int me, int code, double x, double z, out int reason)
        {
            string plain = ActionTags.WallRefusal(code, out reason);
            if (code == BuilderWalls.RefusedLock || code == BuilderWalls.RefusedRate) { reason = PlayerReasons.RefusedCooldown; return Wait; }
            if (code == BuilderWalls.RefusedRoute) return ClosesTheWay;
            if (!BuilderWalls.RefusingCell(w, me, x, z, code, out int cx, out int cz, out KeepOut place)) return plain;
            switch (code)
            {
                case BuilderWalls.RefusedKeepOut: return Place(place);
                case BuilderWalls.RefusedGround: return Under(w, cx, cz);
                case BuilderWalls.RefusedOccupied:
                case TerrainHeight.RefusedSomeone: return DemoHooks.OwnBodyInTheWay(w, me, cx, cz) ? StepBack : SomeoneThere;
                default: return plain;
            }
        }

        static string Under(World w, int cx, int cz)
        {
            byte t = w.Map.Cells[cz * w.Map.Width + cx];
            return t == Cell.Void || t == Cell.Water ? NoGroundThere : t == Cell.Bridge ? NotOnABridge : SomethingThere;
        }

        /// <summary>A refused dig or a refused putting back: code of Terraform; cell -1 = it never got as far as a square.</summary>
        public static string Dig(World w, int me, int code, int cell, out int reason)
        {
            reason = PlayerReasons.RefusedBlockedPlace;
            bool puts = Terraform.ModeOf(w, me) == TerraformMode.Place;
            switch (code)
            {
                case Terraform.RefusedOutside: reason = PlayerReasons.RefusedOutOfRange; return NoGroundInReach;
                case Terraform.RefusedRate: reason = PlayerReasons.RefusedCooldown; return Wait;
                case Terraform.RefusedRoute: return ClosesTheWay;
                case Terraform.RefusedTarget:
                    if (cell >= 0) return puts ? NoHole : NotGround;
                    if (puts && w.Terraform.Carried[me] == 0) { reason = PlayerReasons.RefusedNoTarget; return NoBlock; }
                    reason = PlayerReasons.RefusedCarryFull;
                    return LoadFull;
                case Terraform.RefusedOccupied:
                    if (cell < 0) return SomeoneThere;
                    KeepOut k = puts ? KeepOuts.ForAPiece(w, cell % w.Map.Width, cell / w.Map.Width, w.Config.Depth.Build.HillKeepout, true) : KeepOuts.ForAHole(w, cell % w.Map.Width, cell / w.Map.Width);
                    return k == KeepOut.None ? SomeoneThere : Place(k);
                default: return TerrainHeight.Word(code, w.Config) ?? ActionTags.RefusalWords(PlayerReasons.ButtonDigPlace, PlayerReasons.RefusedBlockedPlace, ClassId.Miner, 0);
            }
        }

        /// <summary>A button that did nothing (ActionRefused), or null where the plain word of its code is already true.</summary>
        public static string Press(World w, int me, int button, int why)
        {
            Actor a = w.Actors[me];
            bool dig = button == PlayerReasons.ButtonDigPlace;
            switch (why)
            {
                case PlayerReasons.RefusedCooldown: return ReadyIn(a.Cls == ClassId.Demolitions && dig ? "TNT READY" : "READY", Seconds(w, a, me, button));
                case PlayerReasons.RefusedStaggered: return a.StandUp > 0 ? GettingUp : a.HitStunTicks > 0 || a.KVx != 0 || a.KVz != 0 ? HitBy(w, a) : button == PlayerReasons.ButtonDodge && a.SwingPending ? SwingFirst : Wait;
                case PlayerReasons.RefusedNotYourClass: return dig ? NoButton : null;
                case PlayerReasons.RefusedOutOfRange: return dig && a.Cls == ClassId.Healer ? AtTheEgg : null;
                case PlayerReasons.RefusedCarryFull: return HandsFull;
                case PlayerReasons.RefusedNoTarget:
                    if (dig && a.Cls == ClassId.Healer) return NothingToClean;
                    return button == PlayerReasons.ButtonInteract ? PickUp(w, me) : null;
                default: return null;
            }
        }

        static readonly string[] HitByClass = Array.ConvertAll(KillWords.ClassUpper, s => "THE ENEMY " + s + " JUST HIT YOU");

        /// <summary>He is still reeling from a blow: whose? Somebody read "Staggered" with nobody beside him and asked by what.</summary>
        static string HitBy(World w, Actor a)
        {
            if (a.LastCause == DamageCause.KaijuMelee || a.LastCause == DamageCause.KaijuSlam) return KaijuHit;
            int by = a.LastAttacker;
            return by >= 0 && by < w.ActorCount && w.Actors[by].Team != a.Team ? HitByClass[(int)w.Actors[by].Cls] : JustHit;
        }

        /// <summary>He pressed before he was there: how far past the reach it is still one step, and how far it is worth a word.</summary>
        public const double AStep = 1.3, InSight = 4;
        static readonly string[] Step = { "ONE STEP CLOSER TO THE EGG", "ONE STEP CLOSER TO THE BULB", "ONE STEP CLOSER TO THE CRYSTALS" }, Closer = { "CLOSER TO THE EGG", "CLOSER TO THE BULB", "CLOSER TO THE CRYSTALS" };

        /// <summary>The nearest thing a little too far off that would take his load or give him something, or null. What he carries goes before what he could pick up.</summary>
        static string TooFar(World w, int me)
        {
            if (DemoAsks.NothingEats(w)) return null;
            Actor a = w.Actors[me];
            int what = -1;
            double gap = InSight;
            if (a.CarryAmount > 0 && Roles.MayDeliver(w, a, a.Carry)) Nearer(w, me, w.Map.Shrine.X, w.Map.Shrine.Z, w.Config.KaijuFeed.ShrineInteractRange, 0, ref what, ref gap);
            if (what < 0)
                foreach (ResourceNode n in w.Nodes)
                    if (SimResources.NodeTakes(w, a, n)) Nearer(w, me, n.X, n.Z, w.Config.Resources.NodeInteractRange + Collide.ActorRadius(w, me), n.Kind == NodeKind.Corruption ? 2 : 1, ref what, ref gap);
            return what < 0 ? null : (gap <= AStep ? Step : Closer)[what];
        }

        static void Nearer(World w, int me, double x, double z, double reach, int kind, ref int what, ref double gap)
        {
            double dx = x - w.X[me], dz = z - w.Z[me], g = Math.Sqrt(dx * dx + dz * dz) - reach;
            if (g > gap) return;
            gap = g;
            what = kind;
        }

        /// <summary>Why the bulb or the crystal beside him gives him nothing, or that he is not there yet; null when there is none.</summary>
        public static string PickUp(World w, int me)
        {
            ResourceNode n = KeepOuts.NodeThatGivesNothing(w, me);
            if (n == null) return EmptyAtTheEgg(w, me) ? BringBiomass : TooFar(w, me);
            if (DemoAsks.NothingEats(w)) return NothingEats;   // there is no egg to take anything to
            Actor a = w.Actors[me];
            bool crystal = n.Kind == NodeKind.Corruption;
            if (crystal && !Roles.MayCorrupt(w, a.Cls)) return NotForHim;
            if (n.Charges <= 0) return NothingLeft;
            if (a.CarryAmount > 0 && a.Carry == CarryKind.Biomass && crystal) return HoldsBiomass;
            if (a.CarryAmount > 0 && a.Carry == CarryKind.Corruption && !crystal) return HoldsCrystals;
            return HandsFull;
        }

        static bool EmptyAtTheEgg(World w, int me)
        {
            double dx = w.Map.Shrine.X - w.X[me], dz = w.Map.Shrine.Z - w.Z[me], r = w.Config.KaijuFeed.ShrineInteractRange;
            return w.Actors[me].CarryAmount <= 0 && dx * dx + dz * dz <= r * r && !DemoAsks.NothingEats(w);
        }

        static double Seconds(World w, Actor a, int me, int button)
        {
            double s = button == PlayerReasons.ButtonAttack ? a.AttackCd : button == PlayerReasons.ButtonAbility ? a.AbilityCd : 0;
            if (button == PlayerReasons.ButtonDigPlace && a.Cls == ClassId.Demolitions) s = (w.Demolitions.TntReadyTick[me] - w.Tick) / (double)w.Config.SimHz;
            if (button == PlayerReasons.ButtonDigPlace && a.Cls == ClassId.Healer) s = (w.Healer.PurifyReadyTick[me] - w.Tick) / (double)w.Config.SimHz;
            return MatchSpeed.ToReal(s);
        }

        static string ReadyIn(string what, double seconds)
        {
            int n = (int)Math.Ceiling(seconds);
            return n <= 0 ? Wait : what + " IN " + n.ToString(System.Globalization.CultureInfo.InvariantCulture) + " s";
        }
    }
}
