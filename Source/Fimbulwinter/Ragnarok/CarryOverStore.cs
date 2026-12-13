using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using RimWorld;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    public class CarryOverPawn
    {
        public string thingId;
        public string name;
        public string file;

        /// <summary>The pawn's ideoligion by name. Null in older manifests and without Ideology.</summary>
        public string ideoName;
    }

    public class CarryOverManifest
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public int cycle;
        public string originId;
        public string createdUtc;
        public List<CarryOverPawn> pawns = new List<CarryOverPawn>();

        /// <summary>
        /// Extras the player picked beyond the automatic Cyclic pawns: items, buildings,
        /// vehicles. A pawn extra goes in <see cref="pawns"/> instead; an animal extra in
        /// <see cref="animals"/>. Was a single field in earlier builds; the reader still
        /// accepts a lone &lt;extra&gt; element.
        /// </summary>
        public List<CarryOverExtra> extras = new List<CarryOverExtra>();

        /// <summary>Animals the player picked as extras. Stored separately because the
        /// MSSFP pawn template is humanlike-only.</summary>
        public List<CarriedAnimal> animals = new List<CarriedAnimal>();

        /// <summary>Item stacks earned by earlier cycles, on top of the chosen extras.</summary>
        public List<CarryOverExtra> carried = new List<CarryOverExtra>();

        /// <summary>Cyclical colonists who died this cycle: their origin copies are killed on load.</summary>
        public List<CarryOverPawn> dead = new List<CarryOverPawn>();
    }

    /// <summary>
    /// The carry-over folder: one manifest plus one MSSFP snapshot file per pawn.
    /// The manifest is written last, so a half-written folder is never pending.
    /// It is never consumed: each save records which cycle it has applied instead.
    /// </summary>
    public static class CarryOverStore
    {
        private const string ManifestFile = "carryover.xml";

        public static string Folder =>
            Path.Combine(GenFilePaths.SaveDataFolderPath, "Fimbulwinter", "CarryOver");

        public static string PathFor(string file) => Path.Combine(Folder, file);

        /// <summary>Removes the previous cycle's files and recreates the folder.</summary>
        public static void Reset()
        {
            Clear();
            Directory.CreateDirectory(Folder);
        }

        public static void Clear()
        {
            if (Directory.Exists(Folder))
                Directory.Delete(Folder, recursive: true);
        }

        public static void ClearWithMessage()
        {
            Clear();
            Messages.Message("MSSV_Ragnarok_CarryOverCleared".Translate(), MessageTypeDefOf.NeutralEvent, false);
        }

        public static void Write(CarryOverManifest manifest)
        {
            XElement root = new XElement("carryover",
                new XAttribute("version", manifest.version),
                new XAttribute("cycle", manifest.cycle),
                new XAttribute("originId", manifest.originId),
                new XAttribute("createdUtc", manifest.createdUtc),
                manifest.pawns.Select(p => new XElement("pawn",
                    new XAttribute("thingId", p.thingId),
                    new XAttribute("name", p.name),
                    new XAttribute("file", p.file),
                    p.ideoName == null ? null : new XAttribute("ideoName", p.ideoName))),
                manifest.extras.Where(x => x != null).Select(x => x.ToXml()),
                AnimalCarry.ToXml(manifest.animals),
                CarriedItems.ToXml(manifest.carried),
                manifest.dead.Select(d => new XElement("dead",
                    new XAttribute("thingId", d.thingId),
                    new XAttribute("name", d.name ?? d.thingId))));

            Directory.CreateDirectory(Folder);
            string path = PathFor(ManifestFile);
            string temp = path + ".tmp";
            new XDocument(root).Save(temp);
            File.Move(temp, path, overwrite: true);
        }

        /// <summary>Returns the pending manifest, or null if there is none or it is unreadable.</summary>
        public static CarryOverManifest Read()
        {
            string path = PathFor(ManifestFile);
            if (!File.Exists(path)) return null;

            try
            {
                XElement root = XDocument.Load(path).Root;
                int version = (int)root.Attribute("version");
                if (version != CarryOverManifest.CurrentVersion)
                {
                    Log.Warning($"[Fimbulwinter] Ignoring carry-over {path}: version {version}, expected {CarryOverManifest.CurrentVersion}");
                    return null;
                }

                return new CarryOverManifest
                {
                    version = version,
                    cycle = (int)root.Attribute("cycle"),
                    originId = (string)root.Attribute("originId"),
                    createdUtc = (string)root.Attribute("createdUtc"),
                    pawns = root.Elements("pawn").Select(e => new CarryOverPawn
                    {
                        thingId = (string)e.Attribute("thingId"),
                        name = (string)e.Attribute("name"),
                        file = (string)e.Attribute("file"),
                        ideoName = (string)e.Attribute("ideoName"),
                    }).ToList(),
                    // Accepts both the old single <extra> element and the new multi form,
                    // so a carry-over written by an earlier build loads without loss.
                    extras = root.Elements("extra")
                        .Select(CarryOverExtra.FromXml)
                        .Where(x => x != null)
                        .ToList(),
                    animals = AnimalCarry.FromXml(root),
                    carried = CarriedItems.FromXml(root),
                    dead = root.Elements("dead").Select(e => new CarryOverPawn
                    {
                        thingId = (string)e.Attribute("thingId"),
                        name = (string)e.Attribute("name"),
                    }).ToList(),
                };
            }
            catch (Exception ex)
            {
                Log.Error($"[Fimbulwinter] Could not read carry-over {path}: {ex}");
                return null;
            }
        }
    }
}
