using System;
using System.Collections;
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
    /// The psycasts a kept pawn chose, with Vanilla Psycasts Expanded. VPE keeps them outside
    /// the pawn snapshot: the learned psycasts in the Vanilla Expanded Framework ability comp,
    /// and the points, paths, foci and psysets on its psycast hediff. The snapshot only restores the
    /// psylink level, so this stores the rest beside it and puts it back after the snapshot.
    /// Found by reflection, so the mod still runs without VPE.
    /// </summary>
    public static class PsycastCarry
    {
        private static readonly Type CompType = GenTypes.GetTypeInAnyAssembly("VEF.Abilities.CompAbilities");
        private static readonly Type HediffType = GenTypes.GetTypeInAnyAssembly("VanillaPsycastsExpanded.Hediff_PsycastAbilities");
        private static readonly Type PsycastExtensionType = GenTypes.GetTypeInAnyAssembly("VanillaPsycastsExpanded.AbilityExtension_Psycast");

        private static readonly string[] ValueFields = { "experience", "points", "statPoints", "maxLevelFromTitles" };
        private static readonly string[] DefListFields = { "unlockedPaths", "previousUnlockedPaths", "unlockedMeditationFoci" };
        private static readonly string[] TickListFields = { "abilitiesToTick", "abilitiesToTickInterval" };

        private static bool Available => CompType != null && HediffType != null && PsycastExtensionType != null;

        private static string FileFor(string pawnFile) => Path.ChangeExtension(pawnFile, ".psycasts.xml");

        /// <summary>Saves the pawn's psycasts beside its snapshot file. Does nothing without VPE.</summary>
        public static void Write(Pawn pawn, string pawnFile)
        {
            if (!Available) return;
            try
            {
                XElement root = Capture(pawn);
                root?.Save(CarryOverStore.PathFor(FileFor(pawnFile)));
            }
            catch (Exception ex)
            {
                Log.Error($"[Fimbulwinter] Could not save psycasts of {pawn.LabelShort} for the carry-over: {ex}");
            }
        }

        /// <summary>Puts the carried psycasts back, after the snapshot is applied.</summary>
        public static void Restore(Pawn pawn, string pawnFile)
        {
            string path = CarryOverStore.PathFor(FileFor(pawnFile));
            if (!Available || !File.Exists(path)) return;
            try
            {
                XElement root = XDocument.Load(path).Root;
                RestoreHediff(pawn, root);
                RestoreAbilities(pawn, root);
                // Psysets name abilities, so they go back only once the abilities are back.
                RestorePsysets(pawn, root);
            }
            catch (Exception ex)
            {
                Log.Error($"[Fimbulwinter] Could not restore carried psycasts of {pawn.LabelShort}: {ex}");
            }
        }

        private static XElement Capture(Pawn pawn)
        {
            Hediff_Level hediff = FindHediff(pawn);
            ThingComp comp = FindComp(pawn);
            if (hediff == null && comp == null) return null;

            XElement root = new XElement("psycasts");
            if (hediff != null)
            {
                root.Add(new XAttribute("level", hediff.level));
                foreach (string name in ValueFields)
                {
                    object value = AccessTools.Field(HediffType, name)?.GetValue(hediff);
                    if (value != null) root.Add(new XAttribute(name, value));
                }
                foreach (string name in DefListFields)
                {
                    if (AccessTools.Field(HediffType, name)?.GetValue(hediff) is IEnumerable defs)
                        root.Add(new XElement(name, defs.OfType<Def>().Select(d => new XElement("li", d.defName))));
                }
                XElement psysets = CapturePsysets(hediff);
                if (psysets != null) root.Add(psysets);
            }
            if (comp != null)
                root.Add(new XElement("abilities", LearnedPsycasts(comp).Select(a => new XElement("li", AbilityDefOf(a).defName))));
            return root;
        }

        private static void RestoreHediff(Pawn pawn, XElement root)
        {
            if (root.Attribute("level") == null) return;
            Hediff_Level hediff = FindHediff(pawn);
            if (hediff == null)
            {
                Log.Warning($"[Fimbulwinter] {pawn.LabelShort} has no psycast hediff after the carry-over; psycast points not restored.");
                return;
            }

            // Level first: VPE's level change also moves points, which are then set exactly below.
            hediff.SetLevelTo((int)root.Attribute("level"));
            foreach (string name in ValueFields)
            {
                FieldInfo field = AccessTools.Field(HediffType, name);
                XAttribute attr = root.Attribute(name);
                if (field != null && attr != null)
                    field.SetValue(hediff, Convert.ChangeType(attr.Value, field.FieldType, System.Globalization.CultureInfo.InvariantCulture));
            }
            foreach (string name in DefListFields)
                RestoreDefList(hediff, name, root.Element(name));

            // VPE links its hediff to the psylink on add; re-adding the snapshot's hediffs can skip that.
            FieldInfo psylink = AccessTools.Field(HediffType, "psylink");
            if (psylink != null && psylink.GetValue(hediff) == null)
                psylink.SetValue(hediff, pawn.health.hediffSet.hediffs.OfType<Hediff_Psylink>().FirstOrDefault());

            AccessTools.Method(HediffType, "RecacheCurStage")?.Invoke(hediff, null);
            MeditationFocusTypeAvailabilityCache.ClearFor(pawn);
        }

        private static void RestoreDefList(Hediff_Level hediff, string name, XElement element)
        {
            if (element == null || !(AccessTools.Field(HediffType, name)?.GetValue(hediff) is IList list)) return;

            Type defType = list.GetType().GetGenericArguments().FirstOrDefault();
            if (defType == null) return;
            list.Clear();
            foreach (XElement li in element.Elements("li"))
            {
                Def def = GenDefDatabase.GetDefSilentFail(defType, li.Value);
                if (def != null) list.Add(def);
            }
        }

        /// <summary>The learned psycasts become exactly the carried ones. Other abilities are left alone.</summary>
        private static void RestoreAbilities(Pawn pawn, XElement root)
        {
            XElement element = root.Element("abilities");
            ThingComp comp = FindComp(pawn);
            if (element == null || comp == null) return;

            HashSet<string> carried = new HashSet<string>(element.Elements("li").Select(li => li.Value));
            if (AccessTools.Field(CompType, "learnedAbilities")?.GetValue(comp) is IList learned)
            {
                foreach (object ability in LearnedPsycasts(comp).Where(a => !carried.Contains(AbilityDefOf(a).defName)).ToList())
                {
                    learned.Remove(ability);
                    foreach (string name in TickListFields)
                        (AccessTools.Field(CompType, name)?.GetValue(comp) as IList)?.Remove(ability);
                }
            }

            MethodInfo give = AccessTools.Method(CompType, "GiveAbility");
            Type abilityDefType = give?.GetParameters().FirstOrDefault()?.ParameterType;
            if (abilityDefType == null) return;
            foreach (string defName in carried)
            {
                Def def = GenDefDatabase.GetDefSilentFail(abilityDefType, defName);
                if (def != null) give.Invoke(comp, new object[] { def });
            }
        }

        /// <summary>
        /// The psysets: named groups of abilities that choose which psycasts show on the command bar,
        /// and the selected one. VPE treats an index equal to the set count as "All".
        /// </summary>
        private static XElement CapturePsysets(Hediff_Level hediff)
        {
            if (!(AccessTools.Field(HediffType, "psysets")?.GetValue(hediff) is IEnumerable sets)) return null;

            XElement element = new XElement("psysets");
            object index = AccessTools.Field(HediffType, "psysetIndex")?.GetValue(hediff);
            if (index != null) element.Add(new XAttribute("index", index));
            foreach (object set in sets)
            {
                if (set == null) continue;
                string name = AccessTools.Field(set.GetType(), "Name")?.GetValue(set) as string;
                IEnumerable abilities = AccessTools.Field(set.GetType(), "Abilities")?.GetValue(set) as IEnumerable;
                XElement setElement = new XElement("set", new XAttribute("name", name ?? string.Empty));
                if (abilities != null)
                    setElement.Add(abilities.OfType<Def>().Select(d => new XElement("li", d.defName)));
                element.Add(setElement);
            }
            return element;
        }

        /// <summary>
        /// Rebuilds the psysets. An ability the pawn no longer has is dropped from its set; the set itself
        /// stays, because the player named it.
        /// </summary>
        private static void RestorePsysets(Pawn pawn, XElement root)
        {
            XElement element = root.Element("psysets");
            Hediff_Level hediff = FindHediff(pawn);
            ThingComp comp = FindComp(pawn);
            FieldInfo setsField = AccessTools.Field(HediffType, "psysets");
            if (element == null || hediff == null || setsField == null || !(setsField.GetValue(hediff) is IList sets)) return;

            Type setType = sets.GetType().GetGenericArguments().FirstOrDefault();
            FieldInfo nameField = setType == null ? null : AccessTools.Field(setType, "Name");
            FieldInfo abilitiesField = setType == null ? null : AccessTools.Field(setType, "Abilities");
            if (nameField == null || abilitiesField == null) return;

            HashSet<string> owned = new HashSet<string>(OwnedAbilities(comp).Select(a => AbilityDefOf(a)?.defName).Where(n => n != null));
            sets.Clear();
            foreach (XElement setElement in element.Elements("set"))
            {
                object set = Activator.CreateInstance(setType);
                nameField.SetValue(set, (string)setElement.Attribute("name"));
                object abilities = abilitiesField.GetValue(set);
                Type abilityDefType = abilities?.GetType().GetGenericArguments().FirstOrDefault();
                MethodInfo add = abilities?.GetType().GetMethod("Add");
                if (abilityDefType != null && add != null)
                {
                    foreach (XElement li in setElement.Elements("li"))
                    {
                        if (!owned.Contains(li.Value)) continue;
                        Def def = GenDefDatabase.GetDefSilentFail(abilityDefType, li.Value);
                        if (def != null) add.Invoke(abilities, new object[] { def });
                    }
                }
                sets.Add(set);
            }

            FieldInfo indexField = AccessTools.Field(HediffType, "psysetIndex");
            int index = (int?)element.Attribute("index") ?? sets.Count;
            indexField?.SetValue(hediff, Math.Max(0, Math.Min(index, sets.Count)));
        }

        private static IEnumerable<object> OwnedAbilities(ThingComp comp)
        {
            if (comp == null || !(AccessTools.Property(CompType, "LearnedAbilities")?.GetValue(comp) is IEnumerable learned))
                return Enumerable.Empty<object>();
            return learned.Cast<object>().ToList();
        }

        private static Hediff_Level FindHediff(Pawn pawn) =>
            pawn.health?.hediffSet?.hediffs.FirstOrDefault(h => HediffType.IsInstanceOfType(h)) as Hediff_Level;

        private static ThingComp FindComp(Pawn pawn) =>
            pawn.AllComps?.FirstOrDefault(c => CompType.IsInstanceOfType(c));

        private static IEnumerable<object> LearnedPsycasts(ThingComp comp) =>
            OwnedAbilities(comp).Where(a => IsPsycast(AbilityDefOf(a))).ToList();

        private static Def AbilityDefOf(object ability) =>
            AccessTools.Field(ability.GetType(), "def")?.GetValue(ability) as Def;

        private static bool IsPsycast(Def def) =>
            def?.modExtensions?.Any(e => PsycastExtensionType.IsInstanceOfType(e)) == true;
    }
}
