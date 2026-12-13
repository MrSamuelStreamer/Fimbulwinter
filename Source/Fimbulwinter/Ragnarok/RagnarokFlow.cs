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
            Find.WindowStack.Add(new Dialog_RagnarokSelection(comp, cyclic,
                extras => PickItems(comp, cyclic, extras)));
        }

        /// <summary>After the extras: the item stacks earned by earlier cycles, if any.</summary>
        private static void PickItems(GameComponent_Ragnarok comp, List<Pawn> cyclic, HashSet<Thing> extras)
        {
            int slots = CarriedItems.SlotsFor(comp);
            if (slots > 0)
                Find.WindowStack.Add(new Dialog_RagnarokItems(slots, null,
                    items => Finish(comp, cyclic, extras, items)));
            else
                Finish(comp, cyclic, extras, new List<Thing>());
        }

        /// <summary>
        /// After every pick: route each extra into its right bucket.
        /// Vehicles first (they are Pawns in the engine), then animals (own codec), then
        /// humanlikes (MSSFP snapshot), then non-pawn things (building/item codec).
        /// </summary>
        private static void Finish(GameComponent_Ragnarok comp, List<Pawn> cyclic,
            HashSet<Thing> extras, List<Thing> items)
        {
            List<Pawn> pawns = new List<Pawn>(cyclic);
            List<CarryOverExtra> thingExtras = new List<CarryOverExtra>();
            List<Pawn> animalExtras = new List<Pawn>();
            List<string> alsoCarried = new List<string>();

            foreach (Thing extra in extras ?? new HashSet<Thing>())
            {
                if (extra == null) continue;
                bool isVehicle = RagnarokVehicleHooks.Available && RagnarokVehicleHooks.IsVehicle(extra);
                if (isVehicle)
                {
                    CarryOverExtra v = CarryOverExtra.FromThing(extra);
                    thingExtras.Add(v);
                    alsoCarried.Add(v.label);
                    continue;
                }
                if (extra is Pawn pawn)
                {
                    if (pawn.RaceProps.Animal)
                    {
                        animalExtras.Add(pawn);
                        alsoCarried.Add(pawn.LabelShort);
                        continue;
                    }
                    // Humanlike: granted the Cyclical trait before the snapshot so it sticks in later cycles.
                    if (RagnarokMod.Settings.grantCyclicToExtra
                        && pawn.RaceProps.Humanlike
                        && pawn.story?.traits?.HasTrait(MSSVDefOf.MSSV_Cyclic) == false)
                        pawn.story.traits.GainTrait(new Trait(MSSVDefOf.MSSV_Cyclic));
                    pawns.Add(pawn);
                    continue;
                }
                CarryOverExtra thingExtra = CarryOverExtra.FromThing(extra);
                thingExtras.Add(thingExtra);
                alsoCarried.Add(thingExtra.label);
            }

            List<CarriedAnimal> capturedAnimals = AnimalCarry.Capture(animalExtras);
            List<CarryOverExtra> carried = CarriedItems.Capture(items);
            alsoCarried.AddRange(CarriedItems.Labels(carried));

            int cycle = comp.lastAppliedCycle + 1;
            List<string> failed = WriteCarryOver(comp, cycle, pawns, thingExtras, capturedAnimals, carried,
                out List<string> saved);
            ShowImpactDialog(saved, alsoCarried, failed);
        }

        public static List<Pawn> FindCyclicPawns() =>
            PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction
                .Where(p => p.RaceProps.Humanlike && p.story?.traits?.HasTrait(MSSVDefOf.MSSV_Cyclic) == true)
                .ToList();

        /// <summary>Writes this cycle's carry-over. Returns the names that failed to export.</summary>
        private static List<string> WriteCarryOver(GameComponent_Ragnarok comp, int cycle,
            List<Pawn> pawns, List<CarryOverExtra> extras, List<CarriedAnimal> animals,
            List<CarryOverExtra> carried, out List<string> saved)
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
                extras = extras ?? new List<CarryOverExtra>(),
                animals = animals ?? new List<CarriedAnimal>(),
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
