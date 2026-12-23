using RimWorld;
using Verse;

namespace Fimbulwinter
{
    [DefOf]
    public static class MSSVDefOf
    {
        public static ThingDef MSSV_Mech_Hoarfrost;
        public static ThingDef MSSV_Gun_IcicleVents;
        public static PawnKindDef MSSV_Mech_Hoarfrost_Kind;
        public static BodyPartDef MSSV_CryoVial;
        public static ThingDef MSSV_LiquidNitrogen;
        public static ThingDef MSSV_Mote_HeatstrokePulse;
        public static ThingDef MSSV_Mote_Absorbed;
        public static ThingDef MSSV_CryoCore;
        public static ThingDef MSSV_InfiniteCooler;
        public static GameConditionDef MSSV_HoarfrostBlizzard;
        public static GameConditionDef MSSV_CryoCoreIceStorm;
        public static WeatherDef MSSV_HoarfrostBlizzardWeather;
        public static MentalStateDef MSSV_FakeHeatstroke;
        public static JobDef MSSV_Job_StripFakeHeatstroke;
        public static JobDef MSSV_Job_MaintainCryoCooler;
        public static AbilityDef MSSV_PsychicHeatstrokeWave;
        public static SoundDef GestatorGlassShattered;
        public static SoundDef PsychicPulseGlobal;
        public static FleckDef PsycastAreaEffect;
        public static TraitDef MSSV_Cyclic;
        public static ThoughtDef MSSV_RemembersRagnarok;
        public static HediffDef MSSV_RagnarokDeathEcho;

        static MSSVDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(MSSVDefOf));
        }
    }
}
