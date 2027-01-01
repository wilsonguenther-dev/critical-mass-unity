namespace CriticalMass.Sim
{
    /// <summary>
    /// Version of the simulation: what a replay header stores and what two online games must share. Pure C#: this
    /// assembly has no UnityEngine reference.
    /// <para>b15-rejoin: the number now follows the rules instead of sitting at 1. RulesDigest is the fingerprint of a fixed
    /// set of reference matches (SimVersionTests); when a change to the sim moves it, that test fails and says to bump
    /// Schema and paste the printed digest. A replay from another Schema is refused with "This replay is from a different
    /// game version" instead of playing to its first fingerprint mismatch; a room refuses a joiner whose Schema or
    /// RulesDigest differs, in plain words.</para>
    /// </summary>
    public static class SimVersion
    {
        /// <summary>History: 1 = the browser port through batch 14 (never bumped); 2 = b15-rejoin full-state fingerprint;
        /// 3 = b15 terrain height (MapDef.Lift is sim state; older replays are "from a different game version");
        /// 4 = batch 15 wave two (combat feel, bot brain, comeback + hut choices: new hashed sim state and rules);
        /// 5 = b15 fix round; 6 = batch 16 combined (physics feel + Kaiju push state, duel order + CANCEL input
        /// (InputFrame.Cancel and new CombatFeelState arrays are hashed), mechanics fixes: one schema for the combined rules);
        /// 8 = bodies apart: the push after a lunge takes back up to the whole lunge, a forward return looks for bodies.</summary>
        public const int Schema = 8;

        /// <summary>The reference-match digest this Schema was pinned for (printed by SimVersionTests).</summary>
        public const ulong RulesDigest = 0x1D89EDBA10173106UL;   // schema 8: bodies apart (the push after a lunge may take back the whole lunge; a forward return looks for bodies); was 0x2969407BCF1C2CCE (schema 7): player-experience combine 2026-11-22, FINAL value (schema 7 was first set to 0x5431653DBED26DCD at 11:02 and never shipped; the owner added defence and movement scope at 11:07, so the pin was set again at the final combine: dodge report and punish window, shield no stagger, Demolitions pry bar on walls, human-facing limits only where a human seat is in the exchange). The ONE Full pin change of the wave against batch 16: swing tracking, bots with human limits, wounded rule, input buffer, class repairs and never-silent events, Miner tap-to-full, duel tuning, skill-earned critical strikes ON x1.25; printed by the no-Unity sim run on the combined tree, data/combine/repin-before.txt); was 0x821488BB2FBDE4DF (schema 6): batch 16 combined (schema 6: physics + duels + mechanics merged, chat outside the sim, plus the combine fixes: bridge-mouth rounding for the steered actor, flat hill cap 10, two extra feeders): printed by sim run 44955919924 at 95b1190b; the merge alone printed 0x05B7303AD27647CA (sim run 44953083481 at 2272ad84). Builders' schema 6 pins (superseded): physics 0x4024C8D689B75551 (sim run 44932803420 at e3d847ea), duels 0x44C1675A017E94E1 (sim run 44925935233 at 80a08aef), mechanics 0x677B2CA156EA17AD (sim run 44937275234); was 0x597B21BFA247E913 (schema 5). b15 fix round (schema 5: Miner bot route steering, Kaiju squeeze ignores ladders): printed by sim run 44880553461 at a7433909; was 0xC3FD3B160874096B (schema 4, sim run 44856207208)
    }
}
