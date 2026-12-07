using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using HarmonyLib;
using MSSFP.PawnPortability.Defs;
using MSSFP.PawnPortability.Export;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Portability = MSSFP.PawnPortability.PawnPortability;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// Rimesis nemeses, carried into the next cycle. Each nemesis is stored as its Rimesis record
    /// plus, while alive, an exact snapshot of its pawn. After the origin loads:
    /// a nemesis whose pawn is still there is promoted if needed, then updated from the carried state;
    /// a living nemesis whose pawn is gone is rebuilt as a world pawn of its faction;
    /// a nemesis that was dead at Ragnarök stays dead, unless its pawn is back, which then carries a Death Echo.
    /// Rimesis is found by reflection, so this does nothing when it is not loaded.
    /// </summary>
    public static class NemesisCarry
    {
        private const string FileName = "nemeses.xml";
        private const int MaxEcho = 3;

        private static readonly Type ComponentType = GenTypes.GetTypeInAnyAssembly("Rimesis.RimesisWorldComponent");
        private static readonly Type RecordType = GenTypes.GetTypeInAnyAssembly("Rimesis.RimesisRecord");

        /// <summary>Old-world state that must not cross the reset: lifecycle flags, raid state, ids and absolute ticks.</summary>
        private static readonly HashSet<string> SkipFields = new HashSet<string>
        {
            "pawn", "faction", "vengefulTargetPawn", "events",
            "permanentlyDead", "retiredFromRimesis", "reconstructing", "captured", "recruited",
            "soldIntoSlavery", "soldIntoSlaveryTo", "needsRecovery", "ghoulifiedByPlayer", "sharedWithNemesis",
            "hasDefected", "pendingFactionDefection", "submittedToBrightLord", "bloodlustActivatedThisRaid",
            "cockyDebuffActive", "cockyDebuffArmed", "lostParts", "pendingProstheticPartIndices",
        };

        private static readonly string[] SkipPrefixes = { "currentRaid", "pending", "scout", "settlementDefense", "currentObjective" };
        private static readonly string[] SkipSuffixes = { "Tick", "Id", "Ids", "ThisRaid", "InCluster", "Destination" };

        private static bool Available => ComponentType != null && RecordType != null;

        private static bool Enabled => Available && RagnarokMod.Settings.carryNemeses;

        // ---------------------------------------------------------------- capture

        /// <summary>Saves every nemesis into the carry-over folder. Called before the manifest is written.</summary>
        public static void Write(int cycle)
        {
            if (!Enabled) return;
            try
            {
                XElement root = new XElement("nemeses");
                List<object> records = Records().ToList();
                foreach (object record in records)
                {
                    XElement entry = CaptureRecord(record, cycle);
                    if (entry != null) root.Add(entry);
                }
                AddLoggedDeaths(root, records);
                new XDocument(root).Save(CarryOverStore.PathFor(FileName));
            }
            catch (Exception ex)
            {
                Log.Error($"[Fimbulwinter] Could not save Rimesis nemeses for the carry-over: {ex}");
            }
        }

        /// <summary>Called on every death: remembers a nemesis's identity, which Rimesis forgets on save.</summary>
        public static void NoteDeath(Pawn pawn)
        {
            if (!Enabled || pawn.RaceProps?.Humanlike != true) return;
            try
            {
                object component = Component();
                if (component == null || AccessTools.Method(ComponentType, "Get")?.Invoke(component, new object[] { pawn }) == null) return;
                XElement entry = new XElement("nemesis",
                    new XAttribute("thingIdNumber", pawn.thingIDNumber),
                    new XAttribute("name", pawn.Name?.ToStringFull ?? pawn.LabelShort),
                    new XAttribute("label", pawn.LabelShortCap),
                    new XAttribute("kind", pawn.kindDef?.defName ?? ""),
                    new XAttribute("factionId", pawn.Faction?.loadID ?? -1),
                    new XAttribute("echo", EchoSeverity(pawn)));
                GameComponent_Ragnarok.Instance?.RecordNemesisDeath(pawn.thingIDNumber, entry.ToString(SaveOptions.DisableFormatting));
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[Fimbulwinter] Could not note the death of nemesis {pawn.LabelShort}: {ex}", 0x4d5356);
            }
        }

        /// <summary>
        /// Nemeses that died this run but whose record no longer points at their pawn. A nemesis
        /// already captured (alive again, or dead with its pawn still known) is not added twice.
        /// </summary>
        private static void AddLoggedDeaths(XElement root, List<object> records)
        {
            IReadOnlyDictionary<int, string> deaths = GameComponent_Ragnarok.Instance?.DeadNemeses;
            if (deaths == null) return;

            HashSet<int> captured = new HashSet<int>(root.Elements("nemesis").Select(e => (int)e.Attribute("thingIdNumber")));
            foreach (KeyValuePair<int, string> death in deaths)
            {
                if (captured.Contains(death.Key)) continue;
                XElement entry = XElement.Parse(death.Value);
                string label = (string)entry.Attribute("label");
                object record = records.FirstOrDefault(r => Get<Pawn>(r, "pawn") == null && Get<string>(r, "archivedName") == label);
                if (record != null && (Get<bool>(record, "retiredFromRimesis") || Get<bool>(record, "recruited"))) continue;

                entry.Add(new XAttribute("dead", true));
                if (record != null)
                {
                    entry.Add(CaptureFields(record, "record"));
                    entry.Add(new XElement("events", EventsOf(record).Select(e => CaptureFields(e, "event"))));
                }
                root.Add(entry);
            }
        }

        private static XElement CaptureRecord(object record, int cycle)
        {
            Pawn pawn = Get<Pawn>(record, "pawn");
            if (pawn == null || Get<bool>(record, "retiredFromRimesis") || Get<bool>(record, "recruited")) return null;

            bool dead = Get<bool>(record, "permanentlyDead") || pawn.Dead || pawn.Destroyed || pawn.Discarded;
            Faction faction = Get<Faction>(record, "faction") ?? pawn.Faction;
            XElement entry = new XElement("nemesis",
                new XAttribute("thingIdNumber", pawn.thingIDNumber),
                new XAttribute("name", pawn.Name?.ToStringFull ?? pawn.LabelShort),
                new XAttribute("kind", pawn.kindDef?.defName ?? ""),
                new XAttribute("factionId", faction?.loadID ?? -1),
                new XAttribute("dead", dead),
                new XAttribute("echo", EchoSeverity(pawn)),
                CaptureFields(record, "record"),
                new XElement("events", EventsOf(record).Select(e => CaptureFields(e, "event"))));

            if (!dead)
            {
                string file = $"nemesis_{pawn.thingIDNumber}.xml";
                ExportMetadata metadata = new ExportMetadata
                {
                    DefName = $"MSSV_Nemesis_{pawn.thingIDNumber}",
                    OriginSeries = "Fimbulwinter",
                    NarrativeNotes = $"Ragnarok cycle {cycle} nemesis",
                };
                if (Portability.Export(pawn, CarryOverStore.PathFor(file), PawnTemplateMode.Snapshot, metadata))
                    entry.Add(new XAttribute("file", file));
                else
                    Log.Warning($"[Fimbulwinter] Could not snapshot nemesis {pawn.LabelShort}; only its Rimesis record is carried.");
            }
            return entry;
        }

        /// <summary>Every primitive, string, enum and string-list field, except the old-world state.</summary>
        private static XElement CaptureFields(object obj, string name)
        {
            XElement e = new XElement(name);
            foreach (FieldInfo field in CarriedFields(obj.GetType()))
            {
                object value = field.GetValue(obj);
                if (value == null) continue;
                if (value is IEnumerable list && !(value is string))
                    e.Add(new XElement(field.Name, list.Cast<object>().Select(v => new XElement("li", Convert.ToString(v, CultureInfo.InvariantCulture)))));
                else
                    e.Add(new XAttribute(field.Name, Convert.ToString(value, CultureInfo.InvariantCulture)));
            }
            return e;
        }

        private static IEnumerable<FieldInfo> CarriedFields(Type type) =>
            AccessTools.GetDeclaredFields(type)
                .Where(f => !f.IsStatic && !f.IsLiteral && !f.IsInitOnly && IsCarriedType(f.FieldType) && IsCarriedName(f.Name));

        private static bool IsCarriedType(Type t) =>
            t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(List<string>);

        private static bool IsCarriedName(string name) =>
            !SkipFields.Contains(name)
            && !SkipPrefixes.Any(name.StartsWith)
            && !SkipSuffixes.Any(name.EndsWith);

        // ---------------------------------------------------------------- apply

        /// <summary>Applies the carried nemeses, once the origin's pawns are in place.</summary>
        public static void Apply()
        {
            string path = CarryOverStore.PathFor(FileName);
            if (!Enabled || !File.Exists(path)) return;

            object component = Component();
            if (component == null)
            {
                Log.Warning("[Fimbulwinter] Carried nemeses found, but Rimesis has no world component in this game.");
                return;
            }

            List<string> returned = new List<string>();
            List<string> echoed = new List<string>();
            try
            {
                XElement root = XDocument.Load(path).Root;
                Dictionary<int, Pawn> pawns = WorldPawnsById();
                foreach (XElement entry in root.Elements("nemesis"))
                    ApplyEntry(component, entry, pawns, returned, echoed);
                AccessTools.Method(ComponentType, "RebuildRecordLookup")?.Invoke(component, null);
            }
            catch (Exception ex)
            {
                Log.Error($"[Fimbulwinter] Could not apply carried Rimesis nemeses from {path}: {ex}");
            }
            SendLetter(returned, echoed);
        }

        private static void ApplyEntry(object component, XElement entry, Dictionary<int, Pawn> pawns,
            List<string> returned, List<string> echoed)
        {
            string name = (string)entry.Attribute("name");
            try
            {
                bool dead = (bool)entry.Attribute("dead");
                Pawn pawn = FindSame(entry, pawns);
                if (pawn != null && pawn.Dead) return;

                if (pawn == null)
                {
                    // Dead stays dead: only a nemesis alive at Ragnarök is rebuilt.
                    if (dead) return;
                    pawn = Recreate(entry);
                    if (pawn == null) return;
                }

                if (dead)
                {
                    AddEcho(pawn, (float?)entry.Attribute("echo") ?? 0f);
                    echoed.Add(pawn.LabelShort);
                }

                object record = PromoteOrGet(component, pawn);
                if (record == null)
                {
                    Log.Warning($"[Fimbulwinter] Rimesis would not make {name} a nemesis; the carried state is skipped.");
                    return;
                }

                string file = (string)entry.Attribute("file");
                if (!dead && file != null) ApplySnapshot(pawn, file);
                MergeRecord(record, entry);
                if (!dead) returned.Add(pawn.LabelShort);
                AccessTools.Method(ComponentType, "EnsureWorldPawnRetention")?.Invoke(component, new object[] { pawn });
            }
            catch (Exception ex)
            {
                Log.Error($"[Fimbulwinter] Could not carry nemesis {name}: {ex}");
            }
        }

        /// <summary>
        /// Same pawn as at Ragnarök: the origin and its descendants share ThingIDs, but a later pawn's
        /// ID can be reused, so name and kind must match too.
        /// </summary>
        private static Pawn FindSame(XElement entry, Dictionary<int, Pawn> pawns)
        {
            if (!pawns.TryGetValue((int)entry.Attribute("thingIdNumber"), out Pawn pawn)) return null;
            bool sameName = (pawn.Name?.ToStringFull ?? pawn.LabelShort) == (string)entry.Attribute("name");
            bool sameKind = pawn.kindDef?.defName == (string)entry.Attribute("kind");
            return sameName && sameKind ? pawn : null;
        }

        private static Dictionary<int, Pawn> WorldPawnsById() =>
            PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead
                .Concat(Find.WorldPawns.AllPawnsAliveOrDead)
                .Where(p => p != null)
                .GroupBy(p => p.thingIDNumber)
                .ToDictionary(g => g.Key, g => g.First());

        /// <summary>Rebuilds a nemesis from its snapshot as a world pawn of its faction, or of a hostile stand-in.</summary>
        private static Pawn Recreate(XElement entry)
        {
            string name = (string)entry.Attribute("name");
            string file = (string)entry.Attribute("file");
            Faction faction = FactionFor((int?)entry.Attribute("factionId") ?? -1);
            if (file == null || faction == null)
            {
                Log.Warning($"[Fimbulwinter] Nemesis {name} not rebuilt: " + (file == null ? "no snapshot" : "no hostile faction to join") + ".");
                return null;
            }

            PawnTemplateDef def = LoadSnapshot(file);
            Pawn pawn = def == null ? null : Portability.Create(def, faction);
            if (pawn == null)
            {
                Log.Warning($"[Fimbulwinter] Nemesis {name} not rebuilt: its snapshot could not be loaded.");
                return null;
            }
            if (!pawn.IsWorldPawn()) Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.KeepForever);
            return pawn;
        }

        private static Faction FactionFor(int loadId)
        {
            Faction faction = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => f.loadID == loadId);
            if (faction != null && !faction.defeated && !faction.IsPlayer) return faction;
            return Find.FactionManager.RandomEnemyFaction(allowHidden: false, allowDefeated: false, allowNonHumanlike: false);
        }

        private static object PromoteOrGet(object component, Pawn pawn)
        {
            object record = AccessTools.Method(ComponentType, "Get")?.Invoke(component, new object[] { pawn });
            if (record != null) return record;

            MethodInfo promote = AccessTools.Method(ComponentType, "Promote");
            if (promote == null) return null;
            object[] args = promote.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray();
            args[0] = pawn;
            SetArg(promote, args, "raidContext", "Ragnarok");
            SetArg(promote, args, "sendLetter", false);
            SetArg(promote, args, "ignoreCapacityForDev", true);
            SetArg(promote, args, "allowDownedForDev", true);
            return promote.Invoke(component, args);
        }

        private static void SetArg(MethodInfo method, object[] args, string name, object value)
        {
            int i = Array.FindIndex(method.GetParameters(), p => p.Name == name);
            if (i >= 0) args[i] = value;
        }

        /// <summary>The exact body and gear from Ragnarök, without inventory.</summary>
        private static void ApplySnapshot(Pawn pawn, string file)
        {
            PawnTemplateDef def = LoadSnapshot(file);
            if (def == null || !Portability.ApplyTo(pawn, def))
                Log.Warning($"[Fimbulwinter] Could not restore the body and gear of nemesis {pawn.LabelShort}.");
        }

        private static PawnTemplateDef LoadSnapshot(string file)
        {
            PawnTemplateDef def = Portability.LoadFromFile(CarryOverStore.PathFor(file));
            if (def == null) return null;
            def.inventory = null;
            DropImpliedMissingParts(def);
            return def;
        }

        /// <summary>
        /// Parts under an added part (a bionic arm) or under a missing part are saved as missing too,
        /// but the game marks them missing by itself when the parent's hediff is added back. Adding the
        /// saved copies as well logs one error per part, so they are dropped.
        /// </summary>
        private static void DropImpliedMissingParts(PawnTemplateDef def)
        {
            BodyDef body = def.kindDef?.race?.race?.body;
            if (body == null || def.hediffs == null) return;

            HashSet<BodyPartRecord> covering = new HashSet<BodyPartRecord>(def.hediffs
                .Where(h => h.def != null && (h.def.addedPartProps != null || h.def == HediffDefOf.MissingBodyPart))
                .Select(h => PartOf(body, h))
                .Where(p => p != null));

            def.hediffs.RemoveAll(h => h.def == HediffDefOf.MissingBodyPart
                && HasAncestorIn(PartOf(body, h), covering));
        }

        private static BodyPartRecord PartOf(BodyDef body, PawnHediffEntry entry)
        {
            if (entry.bodyPart == null) return null;
            List<BodyPartRecord> parts = body.AllParts.Where(p => p.def == entry.bodyPart).ToList();
            if (parts.Count <= 1 || entry.bodyPartLabel.NullOrEmpty()) return parts.FirstOrDefault();
            return parts.FirstOrDefault(p => p.Label.EqualsIgnoreCase(entry.bodyPartLabel)) ?? parts[0];
        }

        private static bool HasAncestorIn(BodyPartRecord part, HashSet<BodyPartRecord> covering)
        {
            for (BodyPartRecord p = part?.parent; p != null; p = p.parent)
                if (covering.Contains(p)) return true;
            return false;
        }

        /// <summary>
        /// The carried record wins, except that numbers never go down and lists are joined.
        /// A nemesis carried over is always active, whatever the origin's record says.
        /// </summary>
        private static void MergeRecord(object record, XElement entry)
        {
            XElement carried = entry.Element("record");
            if (carried != null) MergeFields(record, carried);

            Set(record, "permanentlyDead", false);
            Set(record, "retiredFromRimesis", false);
            Set(record, "reconstructing", false);

            MergeEvents(record, entry.Element("events"));
        }

        private static void MergeFields(object target, XElement carried)
        {
            foreach (FieldInfo field in CarriedFields(target.GetType()))
            {
                if (field.FieldType == typeof(List<string>))
                {
                    XElement list = carried.Element(field.Name);
                    if (list == null) continue;
                    List<string> current = field.GetValue(target) as List<string> ?? new List<string>();
                    field.SetValue(target, current.Union(list.Elements("li").Select(li => li.Value)).ToList());
                    continue;
                }

                XAttribute attr = carried.Attribute(field.Name);
                if (attr == null) continue;
                object value = Parse(field.FieldType, attr.Value);
                if (value == null) continue;
                if (IsNumber(field.FieldType) && Convert.ToDouble(field.GetValue(target)) > Convert.ToDouble(value)) continue;
                field.SetValue(target, value);
            }
        }

        private static void MergeEvents(object record, XElement events)
        {
            if (events == null || !(AccessTools.Field(RecordType, "events")?.GetValue(record) is IList list)) return;
            Type eventType = list.GetType().GetGenericArguments().FirstOrDefault();
            if (eventType == null) return;

            HashSet<string> known = new HashSet<string>(list.Cast<object>().Select(e => CaptureFields(e, "event").ToString()));
            foreach (XElement carried in events.Elements("event"))
            {
                if (known.Contains(carried.ToString())) continue;
                object evt = Activator.CreateInstance(eventType, nonPublic: true);
                MergeFields(evt, carried);
                list.Add(evt);
            }
        }

        private static object Parse(Type type, string text)
        {
            try
            {
                if (type.IsEnum) return Enum.Parse(type, text);
                return Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
            }
            catch (Exception ex) when (ex is FormatException || ex is ArgumentException || ex is OverflowException)
            {
                return null;
            }
        }

        private static bool IsNumber(Type t) =>
            t == typeof(int) || t == typeof(float) || t == typeof(double) || t == typeof(long);

        // ---------------------------------------------------------------- Death Echo

        private static float EchoSeverity(Pawn pawn) =>
            pawn.health?.hediffSet?.GetFirstHediffOfDef(MSSVDefOf.MSSV_RagnarokDeathEcho)?.Severity ?? 0f;

        /// <summary>One more death than the pawn carried: +1 severity, up to the third stage.</summary>
        private static void AddEcho(Pawn pawn, float carried)
        {
            Hediff echo = pawn.health.hediffSet.GetFirstHediffOfDef(MSSVDefOf.MSSV_RagnarokDeathEcho);
            float severity = Math.Min(MaxEcho, Math.Max(carried, echo?.Severity ?? 0f) + 1f);
            if (echo == null)
            {
                echo = HediffMaker.MakeHediff(MSSVDefOf.MSSV_RagnarokDeathEcho, pawn);
                pawn.health.AddHediff(echo);
            }
            echo.Severity = severity;
        }

        // ---------------------------------------------------------------- helpers

        private static object Component() =>
            AccessTools.Property(ComponentType, "Current")?.GetValue(null);

        private static IEnumerable<object> Records()
        {
            object component = Component();
            if (component == null || !(AccessTools.Field(ComponentType, "records")?.GetValue(component) is IEnumerable records))
                return Enumerable.Empty<object>();
            return records.Cast<object>().Where(r => r != null).ToList();
        }

        private static IEnumerable<object> EventsOf(object record) =>
            (AccessTools.Field(RecordType, "events")?.GetValue(record) as IEnumerable)?.Cast<object>().Where(e => e != null)
            ?? Enumerable.Empty<object>();

        private static T Get<T>(object obj, string field) =>
            AccessTools.Field(obj.GetType(), field)?.GetValue(obj) is T value ? value : default;

        private static void Set(object obj, string field, object value) =>
            AccessTools.Field(obj.GetType(), field)?.SetValue(obj, value);

        private static void SendLetter(List<string> returned, List<string> echoed)
        {
            if (returned.Count == 0 && echoed.Count == 0) return;
            string none = "MSSV_Ragnarok_NoneSaved".Translate();
            string text = "MSSV_Ragnarok_NemesisLetterText".Translate(
                returned.Count > 0 ? returned.ToCommaList() : none,
                echoed.Count > 0 ? echoed.ToCommaList() : none);
            Find.LetterStack.ReceiveLetter("MSSV_Ragnarok_NemesisLetterLabel".Translate(), text, LetterDefOf.ThreatSmall);
        }
    }
}
