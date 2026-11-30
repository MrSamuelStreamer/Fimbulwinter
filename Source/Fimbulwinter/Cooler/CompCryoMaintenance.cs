using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Fimbulwinter
{
    public class CompProperties_CryoMaintenance : CompProperties
    {
        // Full maintenance interval in ticks (180000 = 3 in-game days)
        public int ticksBetweenMaintenance = 180000;
        // Threshold fraction below which colonists automatically maintain the cooler (0.25 = 18 hours before breach)
        public float autoMaintainThreshold = 0.25f;
        // Work ticks required to complete maintenance
        public int maintainWorkTicks = 360;

        public CompProperties_CryoMaintenance()
        {
            compClass = typeof(CompCryoMaintenance);
        }
    }

    public class CompCryoMaintenance : ThingComp
    {
        private int ticksUntilBreach;
        private bool runawayTriggered;
        private bool forceMaintainNow;

        public CompProperties_CryoMaintenance Props => (CompProperties_CryoMaintenance)props;

        public int TicksUntilBreach => ticksUntilBreach;

        public float StabilityPercent => Mathf.Clamp01((float)ticksUntilBreach / Mathf.Max(1, Props.ticksBetweenMaintenance));

        public bool IsRunaway => ticksUntilBreach <= 0;

        public bool NeedsMaintenance => IsRunaway || forceMaintainNow || StabilityPercent <= Props.autoMaintainThreshold;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!respawningAfterLoad)
            {
                ticksUntilBreach = Props.ticksBetweenMaintenance;
                runawayTriggered = false;
                forceMaintainNow = false;
            }
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            AdvanceMaintenance(250);
        }

        public override void CompTick()
        {
            base.CompTick();
            AdvanceMaintenance(1);
        }

        private void AdvanceMaintenance(int delta)
        {
            if (!parent.Spawned || parent.Map == null)
            {
                return;
            }

            if (ticksUntilBreach > 0)
            {
                ticksUntilBreach = Mathf.Max(0, ticksUntilBreach - delta);
            }

            if (ticksUntilBreach <= 0)
            {
                if (!runawayTriggered)
                {
                    runawayTriggered = true;
                    Find.LetterStack.ReceiveLetter(
                        "MSSV_LetterLabel_CryoCoolerRunaway".Translate(),
                        "MSSV_Letter_CryoCoolerRunaway".Translate(parent.LabelCap),
                        LetterDefOf.ThreatBig,
                        parent);
                }
                EnsureIceStormCondition();
            }
        }

        public void CheckRunawayVisuals()
        {
            if (IsRunaway && parent.Spawned && parent.Map != null)
            {
                FleckMaker.ThrowSmoke(parent.DrawPos + new Vector3(0f, 0f, 0.35f), parent.Map, 1.8f);
                FleckMaker.ThrowAirPuffUp(parent.DrawPos, parent.Map);
                EnsureIceStormCondition();
            }
        }

        private void EnsureIceStormCondition()
        {
            Map map = parent.Map;
            if (map == null || MSSVDefOf.MSSV_CryoCoreIceStorm == null)
            {
                return;
            }

            GameCondition existing = map.gameConditionManager.GetActiveCondition(MSSVDefOf.MSSV_CryoCoreIceStorm);
            if (existing == null)
            {
                GameCondition cond = GameConditionMaker.MakeConditionPermanent(MSSVDefOf.MSSV_CryoCoreIceStorm);
                cond.conditionCauser = parent;
                map.gameConditionManager.RegisterCondition(cond);
            }
            else if (existing.conditionCauser == null || existing.conditionCauser.Destroyed)
            {
                existing.conditionCauser = parent;
            }
        }

        public void PerformMaintenance(Pawn worker)
        {
            bool wasRunaway = IsRunaway;
            ticksUntilBreach = Props.ticksBetweenMaintenance;
            runawayTriggered = false;
            forceMaintainNow = false;

            if (parent.Spawned && parent.Map != null)
            {
                MoteMaker.ThrowText(parent.DrawPos, parent.Map, "MSSV_Mote_CryoMaintained".Translate(), new Color(0.6f, 0.95f, 1f), 3f);
                if (wasRunaway)
                {
                    Messages.Message(
                        "MSSV_Msg_CryoCoolerStabilized".Translate(worker?.LabelShort ?? parent.LabelShort),
                        parent,
                        MessageTypeDefOf.PositiveEvent);
                }
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
            {
                yield return g;
            }

            if (parent.Faction == Faction.OfPlayer)
            {
                Command_Toggle maintainNow = new Command_Toggle
                {
                    defaultLabel = "MSSV_Gizmo_RequestMaintenance".Translate(),
                    defaultDesc = "MSSV_Gizmo_RequestMaintenanceDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("UI/Designators/Repair"),
                    isActive = () => forceMaintainNow,
                    toggleAction = () => forceMaintainNow = !forceMaintainNow
                };
                yield return maintainNow;

                if (DebugSettings.ShowDevGizmos)
                {
                    yield return new Command_Action
                    {
                        defaultLabel = "DEV: Trigger cryo breach",
                        action = delegate
                        {
                            ticksUntilBreach = 0;
                            AdvanceMaintenance(1);
                        }
                    };
                }
            }
        }

        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            if (selPawn == null || !selPawn.IsColonistPlayerControlled || parent.Faction != Faction.OfPlayer)
            {
                yield break;
            }

            if (!selPawn.CanReach(parent, PathEndMode.Touch, Danger.Deadly))
            {
                yield return new FloatMenuOption("MSSV_Float_MaintainCryoCooler".Translate() + " (" + "NoPath".Translate() + ")", null);
                yield break;
            }

            if (!selPawn.CanReserve(parent))
            {
                yield return new FloatMenuOption("MSSV_Float_MaintainCryoCooler".Translate() + " (" + "Reserved".Translate() + ")", null);
                yield break;
            }

            yield return new FloatMenuOption("MSSV_Float_MaintainCryoCooler".Translate(), delegate
            {
                Job job = JobMaker.MakeJob(MSSVDefOf.MSSV_Job_MaintainCryoCooler, parent);
                selPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            });
        }

        public override string CompInspectStringExtra()
        {
            if (IsRunaway)
            {
                return "MSSV_CryoInspect_Runaway".Translate().Colorize(ColorLibrary.RedReadable);
            }

            string stabilityStr = "MSSV_CryoInspect_Stability".Translate(
                StabilityPercent.ToStringPercent("F0"),
                ticksUntilBreach.ToStringTicksToPeriod());

            if (NeedsMaintenance)
            {
                return stabilityStr + "\n" + "MSSV_CryoInspect_DueForMaintenance".Translate().Colorize(ColorLibrary.Yellow);
            }
            return stabilityStr;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref ticksUntilBreach, "ticksUntilBreach", 180000);
            Scribe_Values.Look(ref runawayTriggered, "runawayTriggered", false);
            Scribe_Values.Look(ref forceMaintainNow, "forceMaintainNow", false);
        }
    }
}
