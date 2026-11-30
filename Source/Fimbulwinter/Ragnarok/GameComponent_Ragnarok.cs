using System;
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

        public GameComponent_Ragnarok(Game game)
        {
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
        }
    }
}
