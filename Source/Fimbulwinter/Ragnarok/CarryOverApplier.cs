using System.Collections.Generic;
using System.Linq;
using MSSFP.PawnPortability.Defs;
using RimWorld;
using RimWorld.Planet;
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

            // Only pawns the origin already had can be a dead colonist's copy. Pawns made by
            // this apply draw new ThingIDs from the origin's counter, which restarts at the same
            // value every cycle, so they can reuse a dead colonist's ID by chance.
            HashSet<string> originPawnIds = new HashSet<string>(
                PawnsFinder.AllMapsWorldAndTemporary_Alive.Select(p => p.ThingID));

            int research = ResearchCarry.Apply();

            List<string> remembered = new List<string>();
            List<Thing> arriving = new List<Thing>();
            List<string> failed = new List<string>();
            List<Thing> landed = new List<Thing>();
            foreach (CarryOverPawn entry in manifest.pawns)
                ApplyPawn(entry, map, remembered, arriving, landed, failed);
            GeneratorCarry.Apply(arriving.OfType<Pawn>());

            foreach (CarryOverExtra extra in manifest.extras)
            {
                if (extra == null) continue;
                if (extra.kind == CarryOverExtraKind.Vehicle)
                {
                    RestoreVehicle(extra, map, landed, failed);
                    continue;
                }
                List<Thing> things = extra.Restore();
                if (things.Count > 0) arriving.AddRange(things);
                else failed.Add(extra.label);
            }

            // Animals spawn here then the second pass rewires bonds once every humanlike
            // from this manifest and the origin save is known to exist.
            Dictionary<string, Pawn> animalsByOldId = new Dictionary<string, Pawn>();
            AnimalCarry.Restore(manifest.animals, arriving, failed, animalsByOldId);
            AnimalCarry.RewireBonds(manifest.animals, animalsByOldId);

            CarriedItems.Restore(manifest.carried, arriving, failed);
            NemesisCarry.Apply();

            if (arriving.Count > 0)
                DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, arriving, forbid: false);

            List<string> lost = KillTheDead(manifest.dead, originPawnIds);

            comp.lastAppliedCycle = manifest.cycle;
            SendLetter(manifest.cycle, remembered, arriving.Concat(landed).ToList(), lost, failed, research);
        }

        /// <summary>
        /// A Cyclical colonist who died stays dead: their origin copy dies too, leaving a body.
        /// Matched by ThingID only, never by name, so the wrong pawn is never killed. Only pawns
        /// the origin had before this apply are matched: a pawn this apply made can share an ID.
        /// </summary>
        private static List<string> KillTheDead(List<CarryOverPawn> dead, HashSet<string> originPawnIds)
        {
            List<string> lost = new List<string>();
            if (dead.NullOrEmpty()) return lost;

            Dictionary<string, Pawn> alive = PawnsFinder.AllMapsWorldAndTemporary_Alive
                .Where(p => originPawnIds.Contains(p.ThingID))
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

        private static void ApplyPawn(CarryOverPawn entry, Map map, List<string> remembered,
            List<Thing> arriving, List<Thing> landed, List<string> failed)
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
                    if (!FreeAsColonist(existing, arriving)) remembered.Add(existing.LabelShort);
                    ApplyIdeo(existing, entry.ideoName);
                    GiveRagnarokMemory(existing);
                }
                else
                {
                    failed.Add(entry.name);
                }
                return;
            }

            Pawn held = OffWorldPawns.Find(entry.thingId);
            if (held != null)
            {
                if (BringHeldPawn(held, def, entry, map, arriving, landed)) return;
                failed.Add(entry.name);
                return;
            }

            Pawn created = Portability.Create(def, Faction.OfPlayer);
            if (created != null)
            {
                PsycastCarry.Restore(created, entry.file);
                ApplyIdeo(created, entry.ideoName);
                arriving.Add(created);
                GiveRagnarokMemory(created);
            }
            else
            {
                failed.Add(entry.name);
            }
        }

        /// <summary>
        /// A kept pawn the origin holds outside every map and outside WorldPawns (a quest's
        /// pawn waiting to appear). The same pawn is used, so the holder never makes a second
        /// copy, and is walked in near the middle of the home map.
        /// </summary>
        private static bool BringHeldPawn(Pawn pawn, PawnTemplateDef def, CarryOverPawn entry, Map map,
            List<Thing> arriving, List<Thing> landed)
        {
            if (!Portability.ApplyTo(pawn, def)) return false;
            PsycastCarry.Restore(pawn, entry.file);

            if (pawn.Faction == null) pawn.SetFaction(Faction.OfPlayer);
            else if (pawn.Faction != Faction.OfPlayer) RecruitUtility.Recruit(pawn, Faction.OfPlayer);
            ApplyIdeo(pawn, entry.ideoName);
            OffWorldPawns.Release(pawn);

            if (CellFinder.TryFindRandomCellNear(map.Center, map, 20,
                    c => c.Standable(map) && !c.Fogged(map) && map.reachability.CanReachColony(c), out IntVec3 cell))
            {
                GenSpawn.Spawn(pawn, cell, map);
                landed.Add(pawn);
            }
            else
            {
                arriving.Add(pawn);
            }
            GiveRagnarokMemory(pawn);
            return true;
        }

        /// <summary>
        /// The kept pawn's ideoligion, matched by name. One founded later in the cycle (a
        /// schism) does not exist in the origin, so the player's primary ideoligion stands in.
        /// </summary>
        private static void ApplyIdeo(Pawn pawn, string ideoName)
        {
            // No name: an older manifest, or a pawn without an ideoligion. Leave it as it is.
            if (ideoName.NullOrEmpty() || !ModsConfig.IdeologyActive || pawn.ideo == null || Find.IdeoManager == null)
                return;

            Ideo ideo = Find.IdeoManager.IdeosListForReading.FirstOrDefault(i => i.name == ideoName)
                        ?? Faction.OfPlayer.ideos?.PrimaryIdeo;
            if (ideo != null && pawn.Ideo != ideo) pawn.ideo.SetIdeo(ideo);
        }

        /// <summary>
        /// ApplyTo restores what a pawn is, not where it is or whose side it is on. A pawn
        /// recruited later in the cycle can still be in an ancient cryptosleep casket, or a
        /// world pawn, in another faction, in the origin save. Kept pawns always come back as
        /// free player colonists. Returns true when the pawn was pulled out to arrive by drop pod.
        /// </summary>
        private static bool FreeAsColonist(Pawn pawn, List<Thing> arriving)
        {
            if (pawn.Faction != Faction.OfPlayer || pawn.IsPrisoner || pawn.IsSlave)
                RecruitUtility.Recruit(pawn, Faction.OfPlayer);

            if (!NeedsReleasing(pawn)) return false;
            // A kidnapped colonist keeps the player faction; the kidnappers would otherwise convert them later.
            foreach (Faction faction in Find.FactionManager.AllFactions)
                if (faction.kidnapped?.KidnappedPawnsListForReading.Contains(pawn) == true)
                    faction.kidnapped.RemoveKidnappedPawn(pawn);
            pawn.holdingOwner?.Remove(pawn);
            if (Find.WorldPawns.Contains(pawn)) Find.WorldPawns.RemovePawn(pawn);
            arriving.Add(pawn);
            return true;
        }

        /// <summary>
        /// Spawned, caravan, carried and travelling pawns are already with the colony, and so is
        /// a pawn in a player building (their own casket or shuttle). Anything else is not.
        /// </summary>
        private static bool NeedsReleasing(Pawn pawn)
        {
            if (pawn.Spawned || pawn.IsCaravanMember() || pawn.CarriedBy != null) return false;
            if (ThingOwnerUtility.AnyParentIs<TravellingTransporters>(pawn)) return false;

            switch (pawn.ParentHolder)
            {
                case Thing holder: return holder.Faction != Faction.OfPlayer;
                case ThingComp comp: return comp.parent.Faction != Faction.OfPlayer;
                default: return Find.WorldPawns.Contains(pawn);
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
            List<string> lost, List<string> failed, int research)
        {
            string none = "MSSV_Ragnarok_NoneSaved".Translate();
            string rememberedText = remembered.Count > 0 ? remembered.ToCommaList() : none;
            string arrivingText = arriving.Count > 0 ? arriving.Select(t => t.LabelShort).ToCommaList() : none;

            string text = "MSSV_Ragnarok_LetterText".Translate(rememberedText, arrivingText);
            text += research < 0
                ? "MSSV_Ragnarok_LetterNoResearch".Translate().ToString()
                : "MSSV_Ragnarok_LetterResearch".Translate(research).ToString();
            if (lost.Count > 0)
                text += "MSSV_Ragnarok_LetterLost".Translate(lost.ToCommaList());
            if (failed.Count > 0)
                text += "MSSV_Ragnarok_LetterFailed".Translate(failed.ToCommaList());

            Find.LetterStack.ReceiveLetter("MSSV_Ragnarok_LetterLabel".Translate(cycle), text,
                failed.Count > 0 ? LetterDefOf.NegativeEvent : LetterDefOf.PositiveEvent);
        }
    }
}
