using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// Per-save Ragnarök state. It lives in the origin save and in every save that
    /// descends from it, so the origin and its descendants share one originId.
    /// </summary>
    public class GameComponent_Ragnarok : GameComponent
    {
        /// <summary>
        /// A save counts as the clean origin only this close to the tick it was marked at
        /// (2500 ticks = 1 in-game hour). Autosaves of a running cycle come much later:
        /// vanilla autosaves at most once a day (60000 ticks).
        /// </summary>
        public const int OriginTickTolerance = 2500;

        public string originId;
        public int originTicks = -1;
        public int lastAppliedCycle;

        /// <summary>
        /// Cyclical player colonists who died this run, by ThingID (value: name). Recorded at
        /// the moment of death, because a cremated body can vanish from the world entirely.
        /// </summary>
        private Dictionary<string, string> deadCyclic = new Dictionary<string, string>();

        public GameComponent_Ragnarok(Game game)
        {
        }

        public void RecordCyclicDeath(Pawn pawn) =>
            deadCyclic[pawn.ThingID] = pawn.Name?.ToStringFull ?? pawn.LabelShort;

        /// <summary>
        /// Rimesis nemeses who died this run, by thingIDNumber (value: NemesisCarry's identity entry).
        /// Rimesis drops a dead nemesis's pawn reference on save, so its identity is kept here.
        /// </summary>
        private Dictionary<int, string> deadNemeses = new Dictionary<int, string>();

        public void RecordNemesisDeath(int thingIdNumber, string entry) => deadNemeses[thingIdNumber] = entry;

        public IReadOnlyDictionary<int, string> DeadNemeses => deadNemeses;

        /// <summary>
        /// The recorded deaths that still stand: not resurrected since, and not being carried
        /// over (a carried pawn is alive by definition).
        /// </summary>
        public List<CarryOverPawn> DeadCyclicStillDead(List<CarryOverPawn> carried)
        {
            HashSet<string> alive = new HashSet<string>(
                PawnsFinder.AllMapsWorldAndTemporary_Alive.Select(p => p.ThingID));
            HashSet<string> carriedIds = new HashSet<string>(carried.Select(c => c.thingId));

            return deadCyclic
                .Where(kv => !alive.Contains(kv.Key) && !carriedIds.Contains(kv.Key))
                .Select(kv => new CarryOverPawn { thingId = kv.Key, name = kv.Value })
                .ToList();
        }

        public static GameComponent_Ragnarok Instance => Current.Game?.GetComponent<GameComponent_Ragnarok>();

        public bool IsOrigin => !originId.NullOrEmpty();

        public bool IsPristineOrigin =>
            IsOrigin && Find.TickManager.TicksGame <= originTicks + OriginTickTolerance;

        /// <summary>
        /// Marks the running game as a new origin. Pauses so the player can save it
        /// straight away, inside the tick tolerance.
        /// </summary>
        public void MarkAsOrigin()
        {
            originId = Guid.NewGuid().ToString("N");
            originTicks = Find.TickManager.TicksGame;
            lastAppliedCycle = 0;
            deadCyclic.Clear();
            deadNemeses.Clear();
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            Messages.Message("MSSV_Ragnarok_OriginMarked".Translate(), MessageTypeDefOf.PositiveEvent, false);
        }

        public override void LoadedGame()
        {
            base.LoadedGame();
            LongEventHandler.ExecuteWhenFinished(() => CarryOverApplier.TryApplyPending(this, force: false));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref originId, "originId");
            Scribe_Values.Look(ref originTicks, "originTicks", -1);
            Scribe_Values.Look(ref lastAppliedCycle, "lastAppliedCycle", 0);
            Scribe_Collections.Look(ref deadCyclic, "deadCyclic", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && deadCyclic == null)
                deadCyclic = new Dictionary<string, string>();
            Scribe_Collections.Look(ref deadNemeses, "deadNemeses", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && deadNemeses == null)
                deadNemeses = new Dictionary<int, string>();
        }
    }
}
