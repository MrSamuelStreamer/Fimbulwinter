using System;
using System.Collections.Generic;
using System.Linq;
using MSSFP.PawnPortability.Defs;
using MSSFP.PawnPortability.Export;
using RimWorld;
using UnityEngine;
using Verse;
using Portability = MSSFP.PawnPortability.PawnPortability;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// The end of a cycle: snapshot the Cyclic pawns, tell the player, roll credits,
    /// then load the origin save.
    /// </summary>
    public static class RagnarokFlow
    {
        public static bool ShouldTakeOver(out GameComponent_Ragnarok comp)
        {
            comp = GameComponent_Ragnarok.Instance;
            return RagnarokMod.Settings.enabled && comp != null && comp.IsOrigin;
        }

        public static void Begin(GameComponent_Ragnarok comp)
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            ScreenFader.SetColor(Color.clear);

            List<Pawn> cyclic = FindCyclicPawns();
            Find.WindowStack.Add(new Dialog_RagnarokSelection(cyclic, extra => PickItems(comp, cyclic, extra)));
        }

        /// <summary>After the one extra: the item stacks earned by earlier cycles, if any.</summary>
        private static void PickItems(GameComponent_Ragnarok comp, List<Pawn> cyclic, Thing extra)
        {
            int slots = CarriedItems.SlotsFor(comp);
            if (slots > 0)
                Find.WindowStack.Add(new Dialog_RagnarokItems(slots, extra, items => Finish(comp, cyclic, extra, items)));
            else
                Finish(comp, cyclic, extra, new List<Thing>());
        }

        /// <summary>After the picks: an extra colonist travels as a pawn entry, anything else as an extra.</summary>
        private static void Finish(GameComponent_Ragnarok comp, List<Pawn> cyclic, Thing extra, List<Thing> items)
        {
            List<Pawn> pawns = new List<Pawn>(cyclic);
            CarryOverExtra thingExtra = null;
            // Vehicles are Pawns too, so test for them first: they travel as an extra, not a snapshot.
            bool isVehicle = extra != null && RagnarokVehicleHooks.Available && RagnarokVehicleHooks.IsVehicle(extra);
            if (!isVehicle && extra is Pawn extraPawn)
            {
                // Granted before the snapshot, so the colonist arrives Cyclical and stays in the loop.
                if (RagnarokMod.Settings.grantCyclicToExtra && extraPawn.story?.traits?.HasTrait(MSSVDefOf.MSSV_Cyclic) == false)
                    extraPawn.story.traits.GainTrait(new Trait(MSSVDefOf.MSSV_Cyclic));
                pawns.Add(extraPawn);
            }
            else if (extra != null)
            {
                thingExtra = CarryOverExtra.FromThing(extra);
            }

            List<CarryOverExtra> carried = CarriedItems.Capture(items);
            List<string> alsoCarried = new List<string>();
            if (thingExtra != null) alsoCarried.Add(thingExtra.label);
            alsoCarried.AddRange(CarriedItems.Labels(carried));

            int cycle = comp.lastAppliedCycle + 1;
            List<string> failed = WriteCarryOver(comp, cycle, pawns, thingExtra, carried, out List<string> saved);
            ShowImpactDialog(saved, alsoCarried, failed);
        }

        public static List<Pawn> FindCyclicPawns() =>
            PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction
                .Where(p => p.RaceProps.Humanlike && p.story?.traits?.HasTrait(MSSVDefOf.MSSV_Cyclic) == true)
                .ToList();

        /// <summary>Writes this cycle's carry-over. Returns the names that failed to export.</summary>
        private static List<string> WriteCarryOver(GameComponent_Ragnarok comp, int cycle,
            List<Pawn> pawns, CarryOverExtra extra, List<CarryOverExtra> carried, out List<string> saved)
        {
            saved = new List<string>();
            List<string> failed = new List<string>();
            CarryOverStore.Reset();
            ResearchCarry.Write();
            GeneratorCarry.Write();
            NemesisCarry.Write(cycle);

            CarryOverManifest manifest = new CarryOverManifest
            {
                cycle = cycle,
                originId = comp.originId,
                createdUtc = DateTime.UtcNow.ToString("o"),
                extra = extra,
                carried = carried,
            };

            foreach (Pawn pawn in pawns)
            {
                string file = $"pawn_{pawn.ThingID}.xml";
                ExportMetadata metadata = new ExportMetadata
                {
                    DefName = $"MSSV_Carry_{pawn.ThingID}",
                    OriginSeries = "Fimbulwinter",
                    NarrativeNotes = $"Ragnarok cycle {cycle}",
                };

                if (Portability.Export(pawn, CarryOverStore.PathFor(file), PawnTemplateMode.Snapshot, metadata))
                {
                    PsycastCarry.Write(pawn, file);
                    manifest.pawns.Add(new CarryOverPawn
                    {
                        thingId = pawn.ThingID,
                        name = pawn.Name?.ToStringFull ?? pawn.LabelShort,
                        file = file,
                        ideoName = pawn.Ideo?.name,
                    });
                    saved.Add(pawn.LabelShort);
                }
                else
                {
                    failed.Add(pawn.LabelShort);
                }
            }

            manifest.dead = comp.DeadCyclicStillDead(manifest.pawns);
            CarryOverStore.Write(manifest);
            return failed;
        }

        private static void ShowImpactDialog(List<string> saved, List<string> alsoCarried, List<string> failed)
        {
            string savedText = saved.Count > 0
                ? saved.ToLineList("  - ")
                : "MSSV_Ragnarok_NoneSaved".Translate().ToString();
            string extraText = alsoCarried.Count > 0
                ? alsoCarried.ToCommaList()
                : "MSSV_Ragnarok_Nothing".Translate().ToString();
            string text = "MSSV_Ragnarok_Impact".Translate(Find.World.info.name, savedText, extraText);
            if (failed.Count > 0)
                text += "MSSV_Ragnarok_SomeFailed".Translate(failed.ToCommaList());

            DiaNode node = new DiaNode(text);
            node.options.Add(new DiaOption("MSSV_Ragnarok_Continue".Translate())
            {
                action = RollCredits,
                resolveTree = true,
            });

            Dialog_NodeTree dialog = new Dialog_NodeTree(node, true, false, null)
            {
                screenFillColor = Color.white,
                silenceAmbientSound = true,
                closeOnAccept = false,
                closeOnCancel = false,
            };
            Find.WindowStack.Add(dialog);
        }

        private static void RollCredits()
        {
            Find.WindowStack.Add(new Screen_RagnarokCredits("MSSV_Ragnarok_CreditsIntro".Translate())
            {
                wonGame = false,
                exitToMainMenu = false,
            });
        }

        /// <summary>Called when the credits close.</summary>
        public static void LoadOrigin()
        {
            if (OriginSave.TryLoad(out string reason)) return;

            Find.WindowStack.Add(new Dialog_MessageBox(
                "MSSV_Ragnarok_LoadFailed".Translate(reason),
                "OK".Translate(),
                GenScene.GoToMainMenu));
        }
    }
}
