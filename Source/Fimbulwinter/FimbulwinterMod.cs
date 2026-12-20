using System.Reflection;
using HarmonyLib;
using Verse;

namespace Fimbulwinter
{
    [StaticConstructorOnStartup]
    public static class FimbulwinterMod
    {
        public const string HarmonyId = "MrSamuelStreamer.VikingFlavourPack.Fimbulwinter";

        static FimbulwinterMod()
        {
            var harmony = new Harmony(HarmonyId);
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            Mirror.MirrorVEF.TryPatch(harmony);
        }
    }
}
