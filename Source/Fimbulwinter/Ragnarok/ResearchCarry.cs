using System;
using System.IO;
using System.Xml.Linq;
using RimWorld;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// The colony's research, carried into the next cycle: finished projects, partial progress,
    /// applied techprints and the current project. Stored beside the manifest, written before it.
    /// Applying only ever raises research, so the origin save never loses what it already has.
    /// </summary>
    public static class ResearchCarry
    {
        private const string FileName = "research.xml";

        public static void Write()
        {
            try
            {
                ResearchManager research = Find.ResearchManager;
                XElement root = new XElement("research",
                    new XAttribute("current", research.GetProject()?.defName ?? ""));

                foreach (ResearchProjectDef proj in DefDatabase<ResearchProjectDef>.AllDefsListForReading)
                {
                    bool finished = proj.IsFinished;
                    float progress = proj.ProgressReal;
                    int techprints = research.GetTechprints(proj);
                    if (!finished && progress <= 0f && techprints <= 0) continue;

                    root.Add(new XElement("project",
                        new XAttribute("def", proj.defName),
                        new XAttribute("finished", finished),
                        new XAttribute("progress", progress),
                        new XAttribute("techprints", techprints)));
                }

                new XDocument(root).Save(CarryOverStore.PathFor(FileName));
            }
            catch (Exception ex)
            {
                Log.Error($"[Fimbulwinter] Could not save research for the carry-over: {ex}");
            }
        }

        /// <summary>
        /// Applies the carried research. Returns how many projects it finished or raised,
        /// or -1 if this carry-over has no research file (made by a version without research carry-over).
        /// </summary>
        public static int Apply()
        {
            string path = CarryOverStore.PathFor(FileName);
            if (!File.Exists(path))
            {
                Log.Warning($"[Fimbulwinter] The carry-over has no {FileName}: it was made by a version without research carry-over. Research is not restored.");
                return -1;
            }

            try
            {
                XElement root = XDocument.Load(path).Root;
                ResearchManager research = Find.ResearchManager;
                int finishedCount = 0;
                int raisedCount = 0;

                foreach (XElement e in root.Elements("project"))
                {
                    ResearchProjectDef proj = DefDatabase<ResearchProjectDef>.GetNamedSilentFail((string)e.Attribute("def"));
                    if (proj == null) continue;

                    int techprints = (int?)e.Attribute("techprints") ?? 0;
                    int missingPrints = Math.Min(techprints, proj.TechprintCount) - research.GetTechprints(proj);
                    if (missingPrints > 0) research.AddTechprints(proj, missingPrints);

                    if ((bool?)e.Attribute("finished") == true)
                    {
                        if (proj.IsFinished) continue;
                        research.FinishProject(proj, doCompletionDialog: false, researcher: null, doCompletionLetter: false);
                        finishedCount++;
                    }
                    else if (RaiseProgress(research, proj, (float?)e.Attribute("progress") ?? 0f))
                    {
                        raisedCount++;
                    }
                }

                ResearchProjectDef current = DefDatabase<ResearchProjectDef>.GetNamedSilentFail((string)root.Attribute("current") ?? "");
                if (current != null && !current.IsFinished && current.CanStartNow)
                    research.SetCurrentProject(current);

                Log.Message($"[Fimbulwinter] Carried research applied: {finishedCount} projects finished, {raisedCount} raised.");
                return finishedCount + raisedCount;
            }
            catch (Exception ex)
            {
                Log.Error($"[Fimbulwinter] Could not apply carried research from {path}: {ex}");
                return -1;
            }
        }

        /// <summary>
        /// Raises partial progress to the carried amount, never above it, so it never finishes a project.
        /// Returns true if it raised anything.
        /// </summary>
        private static bool RaiseProgress(ResearchManager research, ResearchProjectDef proj, float carried)
        {
            float missing = carried - proj.ProgressReal;
            if (missing <= 0f || proj.IsFinished) return false;

            if (proj.baseCost > 0f)
            {
                research.AddProgress(proj, missing);
                return true;
            }
            if (ModsConfig.AnomalyActive && proj.knowledgeCost > 0f)
            {
                research.ApplyKnowledge(proj, missing, out float _);
                return true;
            }
            return false;
        }
    }
}
