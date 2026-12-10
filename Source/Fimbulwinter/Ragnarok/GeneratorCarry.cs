using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// What the colony learned in Vanilla Quests Expanded - The Generator. VQE keeps it in two places:
    /// a hediff on each pawn who studied an ARC, which the pawn snapshot already carries, and
    /// game-wide flags on its game component, which gate the ARC in the Architect menu and its upgrades.
    /// This carries the flags. Applying only ever raises them, so the origin save never loses any.
    /// Found by reflection, so the mod still runs without VQE.
    /// </summary>
    public static class GeneratorCarry
    {
        private const string FileName = "generator.xml";

        private static readonly Type ComponentType =
            GenTypes.GetTypeInAnyAssembly("VanillaQuestsExpandedTheGenerator.Genetron_GameComponent");

        private const string TerminalFlag = "terminalStudied";
        private const string AnyFlag = "anyGenetronStudied";
        private const string GeothermalFlag = "geothermalGenetronStudied";
        private const string NuclearFlag = "nuclearGenetronStudied";
        private static readonly string[] Flags = { TerminalFlag, AnyFlag, GeothermalFlag, NuclearFlag };

        /// <summary>Each study hediff, with the game flags a pawn who has it proves.</summary>
        private static readonly (string hediff, string[] flags)[] HediffFlags =
        {
            ("VQE_StudiedAncientGenetron", new[] { TerminalFlag, AnyFlag }),
            ("VQE_StudiedAncientGeothermalGenetron", new[] { AnyFlag, GeothermalFlag }),
            ("VQE_StudiedAncientNuclearGenetron", new[] { AnyFlag, NuclearFlag }),
        };

        private static GameComponent Component =>
            ComponentType == null ? null : Current.Game?.components?.FirstOrDefault(c => c.GetType() == ComponentType);

        /// <summary>Saves the game-wide study flags. Does nothing without VQE The Generator.</summary>
        public static void Write()
        {
            GameComponent comp = Component;
            if (comp == null) return;
            try
            {
                XElement root = new XElement("generator");
                foreach (string flag in Flags)
                {
                    bool? value = Read(comp, flag);
                    if (value.HasValue) root.Add(new XAttribute(flag, value.Value));
                }
                new XDocument(root).Save(CarryOverStore.PathFor(FileName));
            }
            catch (Exception ex)
            {
                Log.Error($"[Fimbulwinter] Could not save VQE Generator study for the carry-over: {ex}");
            }
        }

        /// <summary>
        /// Raises the study flags from the carried file, then from the study hediffs of the given pawns
        /// and the free colonists, which also covers carry-overs made before this file existed.
        /// </summary>
        public static void Apply(IEnumerable<Pawn> carried)
        {
            GameComponent comp = Component;
            if (comp == null) return;
            try
            {
                HashSet<string> raised = new HashSet<string>();
                string path = CarryOverStore.PathFor(FileName);
                if (File.Exists(path))
                {
                    XElement root = XDocument.Load(path).Root;
                    foreach (string flag in Flags)
                        if ((bool?)root.Attribute(flag) == true && Raise(comp, flag)) raised.Add(flag);
                }
                raised.UnionWith(RaiseFromPawns(comp, carried));

                if (raised.Count > 0)
                    Log.Message($"[Fimbulwinter] Carried VQE Generator study applied: {string.Join(", ", raised)}.");
            }
            catch (Exception ex)
            {
                Log.Error($"[Fimbulwinter] Could not apply carried VQE Generator study: {ex}");
            }
        }

        /// <summary>
        /// Raises the flags the free colonists' study hediffs prove. Returns how many it raised,
        /// or -1 without VQE The Generator.
        /// </summary>
        public static int SyncFromColonists()
        {
            GameComponent comp = Component;
            if (comp == null) return -1;
            return RaiseFromPawns(comp, Enumerable.Empty<Pawn>()).Count;
        }

        private static HashSet<string> RaiseFromPawns(GameComponent comp, IEnumerable<Pawn> carried)
        {
            List<Pawn> pawns = carried
                .Concat(PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists)
                .Where(p => p?.health?.hediffSet != null)
                .Distinct()
                .ToList();

            HashSet<string> raised = new HashSet<string>();
            foreach ((string hediffName, string[] flags) in HediffFlags)
            {
                HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(hediffName);
                if (def == null || !pawns.Any(p => p.health.hediffSet.HasHediff(def))) continue;
                foreach (string flag in flags)
                    if (Raise(comp, flag)) raised.Add(flag);
            }
            return raised;
        }

        private static bool? Read(GameComponent comp, string flag) =>
            Field(flag)?.GetValue(comp) as bool?;

        /// <summary>Sets a flag that is false. Returns true if it changed it.</summary>
        private static bool Raise(GameComponent comp, string flag)
        {
            FieldInfo field = Field(flag);
            if (field == null || (bool)field.GetValue(comp)) return false;
            field.SetValue(comp, true);
            return true;
        }

        private static FieldInfo Field(string flag)
        {
            FieldInfo field = AccessTools.Field(ComponentType, flag);
            if (field == null || field.FieldType != typeof(bool))
            {
                Log.WarningOnce($"[Fimbulwinter] VQE Generator has no bool field {flag}; that study flag is not carried.",
                    ("MSSV_GeneratorCarry_" + flag).GetHashCode());
                return null;
            }
            return field;
        }
    }
}
