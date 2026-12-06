using System.Collections.Generic;
using System.Linq;
using MSSFP.PawnPortability.Defs;
using RimWorld;
using Verse;
using Portability = MSSFP.PawnPortability.PawnPortability;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// Applies a pending carry-over to the clean origin save: Cyclic pawns already in
    /// the origin are overlaid in place, any others arrive by drop pod.
    /// </summary>
    public static class CarryOverApplier
    {
        public static void TryApplyPending(GameComponent_Ragnarok comp, bool force)
        {
            if (comp == null || (!force && !RagnarokMod.Settings.enabled)) return;

            CarryOverManifest manifest = CarryOverStore.Read();
            if (manifest == null || (!force && !ShouldApply(comp, manifest))) return;

            Map map = Find.AnyPlayerHomeMap;
            if (map == null)
            {
                Log.Warning("[Fimbulwinter] Carry-over pending, but there is no player home map to apply it to.");
                return;
            }

            ResearchCarry.Apply();

            List<string> remembered = new List<string>();
            List<Thing> arriving = new List<Thing>();
            List<string> failed = new List<string>();
            foreach (CarryOverPawn entry in manifest.pawns)
                ApplyPawn(entry, remembered, arriving, failed);

            List<Thing> landed = new List<Thing>();
            if (manifest.extra?.kind == CarryOverExtraKind.Vehicle)
                RestoreVehicle(manifest.extra, map, landed, failed);
            else if (manifest.extra != null)
            {
                List<Thing> things = manifest.extra.Restore();
                if (things.Count > 0) arriving.AddRange(things);
                else failed.Add(manifest.extra.label);
            }
            CarriedItems.Restore(manifest.carried, arriving, failed);

            if (arriving.Count > 0)
                DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, arriving, forbid: false);

            List<string> lost = KillTheDead(manifest.dead);

            comp.lastAppliedCycle = manifest.cycle;
            SendLetter(manifest.cycle, remembered, arriving.Concat(landed).ToList(), lost, failed);
        }

        /// <summary>
        /// A Cyclical colonist who died stays dead: their origin copy dies too, leaving a body.
        /// Matched by ThingID only, never by name, so the wrong pawn is never killed.
        /// </summary>
        private static List<string> KillTheDead(List<CarryOverPawn> dead)
        {
            List<string> lost = new List<string>();
            if (dead.NullOrEmpty()) return lost;

            Dictionary<string, Pawn> alive = PawnsFinder.AllMapsWorldAndTemporary_Alive
                .GroupBy(p => p.ThingID)
                .ToDictionary(g => g.Key, g => g.First());
            foreach (CarryOverPawn entry in dead)
            {
                if (!alive.TryGetValue(entry.thingId, out Pawn pawn)) continue;
                pawn.Kill(null);
                lost.Add(entry.name);
            }
            return lost;
        }

        /// <summary>Vehicles are too big for drop pods: the compat assembly spawns them directly.</summary>
        private static void RestoreVehicle(CarryOverExtra extra, Map map, List<Thing> landed, List<string> failed)
        {
            if (!RagnarokVehicleHooks.Available || extra.payload == null)
            {
                Log.Warning($"[Fimbulwinter] Carry-over vehicle {extra.label} skipped: Vehicle Framework is not active.");
                failed.Add(extra.label);
                return;
            }

            Thing vehicle = RagnarokVehicleHooks.Restore(extra.payload, map);
            if (vehicle != null) landed.Add(vehicle);
            else failed.Add(extra.label);
        }

        private static bool ShouldApply(GameComponent_Ragnarok comp, CarryOverManifest manifest)
        {
            // Another game's carry-over, or one this save line already has.
            if (!comp.IsOrigin || manifest.originId != comp.originId) return false;
            if (manifest.cycle <= comp.lastAppliedCycle) return false;

            // Same game, but a later save (an autosave mid-cycle): applying would time-warp it.
            if (!comp.IsPristineOrigin)
            {
                Messages.Message("MSSV_Ragnarok_NotPristine".Translate(manifest.cycle),
                    MessageTypeDefOf.CautionInput, false);
                return false;
            }

            return true;
        }

        private static void ApplyPawn(CarryOverPawn entry, List<string> remembered,
            List<Thing> arriving, List<string> failed)
        {
            PawnTemplateDef def = Portability.LoadFromFile(CarryOverStore.PathFor(entry.file));
            if (def == null)
            {
                failed.Add(entry.name);
                return;
            }

            // Inventory never carries over: the origin save's inventory stays.
            def.inventory = null;
            if (RagnarokMod.Settings.stripGear)
            {
                def.equipment = null;
                def.apparel = null;
            }

            Pawn existing = FindPawn(entry);
            if (existing != null)
            {
                if (Portability.ApplyTo(existing, def))
                {
                    PsycastCarry.Restore(existing, entry.file);
                    remembered.Add(existing.LabelShort);
                    GiveRagnarokMemory(existing);
                }
                else
                {
                    failed.Add(entry.name);
                }
                return;
            }

            Pawn created = Portability.Create(def, Faction.OfPlayer);
            if (created != null)
            {
                PsycastCarry.Restore(created, entry.file);
                arriving.Add(created);
                GiveRagnarokMemory(created);
            }
            else
            {
                failed.Add(entry.name);
            }
        }

        /// <summary>Added after the snapshot's own memories, which ApplyTo restores first.</summary>
        private static void GiveRagnarokMemory(Pawn pawn)
        {
            pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(MSSVDefOf.MSSV_RemembersRagnarok);
        }

        /// <summary>
        /// The origin and its descendants share ThingIDs, so the ID is the match key.
        /// Name is only a fallback, for player pawns, when the ID is not found.
        /// </summary>
        private static Pawn FindPawn(CarryOverPawn entry)
        {
            List<Pawn> candidates = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive
                .Concat(Find.WorldPawns.AllPawnsAlive)
                .Where(p => p.RaceProps.Humanlike)
                .ToList();

            return candidates.FirstOrDefault(p => p.ThingID == entry.thingId)
                   ?? candidates.FirstOrDefault(p => p.Faction == Faction.OfPlayer
                                                     && p.Name?.ToStringFull == entry.name);
        }

        private static void SendLetter(int cycle, List<string> remembered, List<Thing> arriving,
            List<string> lost, List<string> failed)
        {
            string none = "MSSV_Ragnarok_NoneSaved".Translate();
            string rememberedText = remembered.Count > 0 ? remembered.ToCommaList() : none;
            string arrivingText = arriving.Count > 0 ? arriving.Select(t => t.LabelShort).ToCommaList() : none;

            string text = "MSSV_Ragnarok_LetterText".Translate(rememberedText, arrivingText);
            if (lost.Count > 0)
                text += "MSSV_Ragnarok_LetterLost".Translate(lost.ToCommaList());
            if (failed.Count > 0)
                text += "MSSV_Ragnarok_LetterFailed".Translate(failed.ToCommaList());

            Find.LetterStack.ReceiveLetter("MSSV_Ragnarok_LetterLabel".Translate(cycle), text,
                failed.Count > 0 ? LetterDefOf.NegativeEvent : LetterDefOf.PositiveEvent);
        }
    }
}
