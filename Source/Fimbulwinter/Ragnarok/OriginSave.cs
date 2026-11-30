using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Verse;

namespace Fimbulwinter.Ragnarok
{
    /// <summary>
    /// Resolves and loads the origin save: either the one bundled with the mod
    /// (copied into the Saves folder, because the game only loads from there)
    /// or one the player picked in mod settings.
    /// </summary>
    public static class OriginSave
    {
        public const string BundledFileName = "Fimbulwinter_Origin";

        private static RagnarokSettings Settings => RagnarokMod.Settings;

        private static string BundledSourcePath =>
            Path.Combine(RagnarokMod.ContentPack.RootDir, "Saves", BundledFileName + ".rws");

        public static string SaveName => Settings.UsesBundledOrigin ? BundledFileName : Settings.originSave;

        public static bool IsAvailable(out string reason)
        {
            reason = null;
            if (Settings.UsesBundledOrigin)
            {
                if (File.Exists(BundledSourcePath)) return true;
                reason = "MSSV_Ragnarok_NoBundledSave".Translate();
                return false;
            }

            if (File.Exists(GenFilePaths.FilePathForSavedGame(Settings.originSave))) return true;
            reason = "MSSV_Ragnarok_OriginMissing".Translate(Settings.originSave);
            return false;
        }

        public static IEnumerable<FloatMenuOption> MenuOptions()
        {
            yield return new FloatMenuOption("MSSV_Ragnarok_BundledOrigin".Translate(),
                () => Settings.originSave = RagnarokSettings.BundledOrigin);

            foreach (FileInfo file in GenFilePaths.AllSavedGameFiles)
            {
                string name = Path.GetFileNameWithoutExtension(file.Name);
                if (name == BundledFileName) continue;
                yield return new FloatMenuOption(name, () => Settings.originSave = name);
            }
        }

        /// <summary>Starts loading the origin save. Returns false, with a reason, if it cannot.</summary>
        public static bool TryLoad(out string reason)
        {
            if (!IsAvailable(out reason)) return false;

            if (Settings.UsesBundledOrigin)
            {
                try
                {
                    CopyBundledIntoSaves();
                }
                catch (Exception ex)
                {
                    Log.Error($"[Fimbulwinter] Could not copy the bundled origin save: {ex}");
                    reason = ex.Message;
                    return false;
                }
            }

            // Keeps the vanilla version and mod-list mismatch warning.
            GameDataSaveLoader.CheckVersionAndLoadGame(SaveName);
            return true;
        }

        private static void CopyBundledIntoSaves()
        {
            string dest = GenFilePaths.FilePathForSavedGame(BundledFileName);
            if (File.Exists(dest) && SameContents(BundledSourcePath, dest)) return;
            File.Copy(BundledSourcePath, dest, overwrite: true);
        }

        private static bool SameContents(string a, string b)
        {
            if (new FileInfo(a).Length != new FileInfo(b).Length) return false;
            return File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b));
        }
    }
}
