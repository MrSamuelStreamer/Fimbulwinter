using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// One animal carried across a cycle. PawnTemplate (MSSFP) is humanlike-only: an
    /// animal round-tripped through it loses kind, name, training and bond, so animals
    /// take their own codec here.
    /// Captures: kindDef, name, gender, biological + chronological age, trained
    /// skills with learned steps, bond target by original ThingID, and hediffs
    /// (severity + body-part index). Does not capture: appearance (fur pattern),
    /// mood, inventory.
    /// </summary>
    public class CarriedAnimal
    {
        private const string Element = "animal";

        public string thingId;
        public string kindDefName;
        public string name;
        public Gender gender;
        public long biologicalAgeTicks;
        public long chronologicalAgeTicks;

        /// <summary>Owner match key: original ThingID of the humanlike pawn that was bonded to this animal.</summary>
        public string bondedToThingId;

        public List<TrainingEntry> training = new List<TrainingEntry>();
        public List<HediffEntry> hediffs = new List<HediffEntry>();

        public class TrainingEntry
        {
            public string defName;
            public int steps;
            public bool learned;
        }

        public class HediffEntry
        {
            public string defName;
            public float severity;
            /// <summary>Body-part index into RaceProps.body.AllParts; -1 for whole-body hediffs.</summary>
            public int partIndex;
        }

        public static CarriedAnimal Capture(Pawn animal)
        {
            CarriedAnimal c = new CarriedAnimal
            {
                thingId = animal.ThingID,
                kindDefName = animal.kindDef.defName,
                name = animal.Name?.ToStringFull,
                gender = animal.gender,
                biologicalAgeTicks = animal.ageTracker.AgeBiologicalTicks,
                chronologicalAgeTicks = animal.ageTracker.AgeChronologicalTicks,
            };

            Pawn_RelationsTracker rels = animal.relations;
            if (rels != null)
            {
                DirectPawnRelation bond = rels.DirectRelations
                    .FirstOrDefault(r => r.def == PawnRelationDefOf.Bond);
                if (bond?.otherPawn != null)
                    c.bondedToThingId = bond.otherPawn.ThingID;
            }

            if (animal.training != null)
            {
                foreach (TrainableDef td in DefDatabase<TrainableDef>.AllDefs)
                {
                    int steps = AnimalCarry.TrainingSteps(animal.training, td);
                    bool learned = animal.training.HasLearned(td);
                    if (steps > 0 || learned)
                        c.training.Add(new TrainingEntry { defName = td.defName, steps = steps, learned = learned });
                }
            }

            if (animal.health?.hediffSet != null)
            {
                List<BodyPartRecord> parts = animal.RaceProps.body.AllParts;
                foreach (Hediff h in animal.health.hediffSet.hediffs)
                {
                    if (h.def == null) continue;
                    c.hediffs.Add(new HediffEntry
                    {
                        defName = h.def.defName,
                        severity = h.Severity,
                        partIndex = h.Part == null ? -1 : parts.IndexOf(h.Part),
                    });
                }
            }

            return c;
        }

        public XElement ToXml()
        {
            XElement e = new XElement(Element,
                new XAttribute("thingId", thingId ?? ""),
                new XAttribute("kindDef", kindDefName ?? ""),
                new XAttribute("name", name ?? ""),
                new XAttribute("gender", gender),
                new XAttribute("bioAge", biologicalAgeTicks),
                new XAttribute("chronoAge", chronologicalAgeTicks));
            if (!bondedToThingId.NullOrEmpty())
                e.SetAttributeValue("bondedTo", bondedToThingId);
            if (training.Count > 0)
                e.Add(new XElement("training", training.Select(t =>
                    new XElement("t",
                        new XAttribute("def", t.defName),
                        new XAttribute("steps", t.steps),
                        new XAttribute("learned", t.learned)))));
            if (hediffs.Count > 0)
                e.Add(new XElement("hediffs", hediffs.Select(h =>
                    new XElement("h",
                        new XAttribute("def", h.defName),
                        new XAttribute("sev", h.severity.ToString("R")),
                        new XAttribute("part", h.partIndex)))));
            return e;
        }

        public static CarriedAnimal FromXml(XElement e)
        {
            if (e == null) return null;
            CarriedAnimal c = new CarriedAnimal
            {
                thingId = (string)e.Attribute("thingId"),
                kindDefName = (string)e.Attribute("kindDef"),
                name = (string)e.Attribute("name"),
                gender = Enum.TryParse((string)e.Attribute("gender"), out Gender g) ? g : Gender.None,
                biologicalAgeTicks = (long?)e.Attribute("bioAge") ?? 0,
                chronologicalAgeTicks = (long?)e.Attribute("chronoAge") ?? 0,
                bondedToThingId = (string)e.Attribute("bondedTo"),
            };
            XElement trainEl = e.Element("training");
            if (trainEl != null)
                c.training = trainEl.Elements("t").Select(t => new TrainingEntry
                {
                    defName = (string)t.Attribute("def"),
                    steps = (int?)t.Attribute("steps") ?? 0,
                    learned = (bool?)t.Attribute("learned") ?? false,
                }).ToList();
            XElement hedEl = e.Element("hediffs");
            if (hedEl != null)
                c.hediffs = hedEl.Elements("h").Select(h => new HediffEntry
                {
                    defName = (string)h.Attribute("def"),
                    severity = (float?)h.Attribute("sev") ?? 0f,
                    partIndex = (int?)h.Attribute("part") ?? -1,
                }).ToList();
            return c;
        }
    }

    /// <summary>
    /// Captures and restores carried animals. Restore spawns a fresh animal of the stored
    /// kind, then overlays name, age, training and hediffs. Bond is rewired in a second
    /// pass once humanlikes have arrived (see RewireBonds).
    /// </summary>
    public static class AnimalCarry
    {
        /// <summary>
        /// Pawn_TrainingTracker.GetSteps is internal; AccessTools lets us read it without
        /// a runtime binding error on game updates that re-rank its visibility.
        /// </summary>
        private static readonly AccessTools.FieldRef<Pawn_TrainingTracker, DefMap<TrainableDef, int>>
            StepsRef = AccessTools.FieldRefAccess<Pawn_TrainingTracker, DefMap<TrainableDef, int>>("steps");

        internal static int TrainingSteps(Pawn_TrainingTracker tracker, TrainableDef td)
        {
            try { return StepsRef(tracker)[td]; }
            catch { return 0; }
        }

        public static List<CarriedAnimal> Capture(IEnumerable<Pawn> animals) =>
            animals.Where(p => p?.RaceProps?.Animal == true).Select(CarriedAnimal.Capture).ToList();

        public static XElement ToXml(List<CarriedAnimal> animals) =>
            animals.NullOrEmpty() ? null : new XElement("animals", animals.Select(a => a.ToXml()));

        public static List<CarriedAnimal> FromXml(XElement root) =>
            root?.Element("animals")?.Elements("animal").Select(CarriedAnimal.FromXml).Where(a => a != null).ToList()
            ?? new List<CarriedAnimal>();

        public static IEnumerable<string> Labels(List<CarriedAnimal> animals) =>
            animals.Select(a => a.name.NullOrEmpty() ? a.kindDefName : a.name);

        /// <summary>
        /// Rebuilds each animal and adds it to <paramref name="arriving"/>. Ones that cannot
        /// be rebuilt go to <paramref name="failed"/>. Bonds are deferred: call
        /// <see cref="RewireBonds"/> once humanlike applier is done so bond targets exist.
        /// </summary>
        public static void Restore(List<CarriedAnimal> animals, List<Thing> arriving, List<string> failed,
            Dictionary<string, Pawn> createdAnimalsByOldId)
        {
            if (animals.NullOrEmpty()) return;
            foreach (CarriedAnimal entry in animals)
            {
                Pawn pawn = Spawn(entry);
                if (pawn == null)
                {
                    failed.Add(entry.name.NullOrEmpty() ? entry.kindDefName : entry.name);
                    continue;
                }
                arriving.Add(pawn);
                if (!entry.thingId.NullOrEmpty())
                    createdAnimalsByOldId[entry.thingId] = pawn;
            }
        }

        /// <summary>
        /// Second-pass bond restore: for each carried animal whose owner is in the new
        /// world (by original ThingID), add the Bond relation both ways.
        /// </summary>
        public static void RewireBonds(List<CarriedAnimal> animals, Dictionary<string, Pawn> createdAnimalsByOldId)
        {
            if (animals.NullOrEmpty()) return;
            Dictionary<string, Pawn> humansByOldId = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive
                .Concat(Find.WorldPawns.AllPawnsAlive)
                .Where(p => p.RaceProps.Humanlike)
                .GroupBy(p => p.ThingID)
                .ToDictionary(g => g.Key, g => g.First());

            foreach (CarriedAnimal entry in animals)
            {
                if (entry.bondedToThingId.NullOrEmpty()) continue;
                if (!createdAnimalsByOldId.TryGetValue(entry.thingId, out Pawn animal)) continue;
                if (!humansByOldId.TryGetValue(entry.bondedToThingId, out Pawn human)) continue;
                if (animal.relations.DirectRelationExists(PawnRelationDefOf.Bond, human)) continue;
                animal.relations.AddDirectRelation(PawnRelationDefOf.Bond, human);
            }
        }

        private static Pawn Spawn(CarriedAnimal entry)
        {
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(entry.kindDefName);
            if (kind == null)
            {
                Log.Warning($"[Fimbulwinter] Carried animal kind '{entry.kindDefName}' no longer exists; skipped.");
                return null;
            }

            try
            {
                Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                    kind, Faction.OfPlayer,
                    fixedGender: entry.gender == Gender.None ? (Gender?)null : entry.gender,
                    fixedBiologicalAge: entry.biologicalAgeTicks > 0
                        ? entry.biologicalAgeTicks / 3600000f
                        : -1f,
                    fixedChronologicalAge: entry.chronologicalAgeTicks > 0
                        ? entry.chronologicalAgeTicks / 3600000f
                        : -1f,
                    forceGenerateNewPawn: true,
                    allowDead: false,
                    allowDowned: false,
                    canGeneratePawnRelations: false));

                if (!entry.name.NullOrEmpty())
                    pawn.Name = new NameSingle(entry.name);

                ApplyTraining(pawn, entry);
                ApplyHediffs(pawn, entry);
                return pawn;
            }
            catch (Exception ex)
            {
                Log.Error($"[Fimbulwinter] Could not restore animal {entry.name ?? entry.kindDefName}: {ex}");
                return null;
            }
        }

        private static void ApplyTraining(Pawn pawn, CarriedAnimal entry)
        {
            if (pawn.training == null || entry.training.Count == 0) return;
            foreach (CarriedAnimal.TrainingEntry t in entry.training)
            {
                TrainableDef def = DefDatabase<TrainableDef>.GetNamedSilentFail(t.defName);
                if (def == null) continue;
                for (int i = 0; i < t.steps; i++)
                    pawn.training.Train(def, null, complete: t.learned && i == t.steps - 1);
            }
        }

        private static void ApplyHediffs(Pawn pawn, CarriedAnimal entry)
        {
            if (pawn.health == null || entry.hediffs.Count == 0) return;
            List<BodyPartRecord> parts = pawn.RaceProps.body.AllParts;
            foreach (CarriedAnimal.HediffEntry h in entry.hediffs)
            {
                HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(h.defName);
                if (def == null) continue;
                BodyPartRecord part = h.partIndex >= 0 && h.partIndex < parts.Count ? parts[h.partIndex] : null;
                try
                {
                    Hediff hediff = HediffMaker.MakeHediff(def, pawn, part);
                    hediff.Severity = h.severity;
                    pawn.health.AddHediff(hediff);
                }
                catch (Exception ex)
                {
                    Log.Warning($"[Fimbulwinter] Could not restore hediff {h.defName} on {entry.name}: {ex.Message}");
                }
            }
        }
    }
}
