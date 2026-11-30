using RimWorld;
using Verse;

namespace Fimbulwinter
{
    public class CompProperties_AbilityPsychicHeatstrokeWave : CompProperties_AbilityEffect
    {
        public float radius = 6.5f;

        public CompProperties_AbilityPsychicHeatstrokeWave()
        {
            compClass = typeof(CompAbilityEffect_PsychicHeatstrokeWave);
        }
    }

    public class CompAbilityEffect_PsychicHeatstrokeWave : CompAbilityEffect
    {
        public new CompProperties_AbilityPsychicHeatstrokeWave Props => (CompProperties_AbilityPsychicHeatstrokeWave)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            if (parent?.pawn != null)
            {
                CompHoarfrostBoss.ApplyPsychicHeatstrokeWave(parent.pawn, Props.radius);
            }
        }

        public override bool AICanTargetNow(LocalTargetInfo target)
        {
            if (parent?.pawn == null)
            {
                return false;
            }
            if (target.HasThing && target.Thing is Pawn p)
            {
                return CompHoarfrostBoss.IsValidHeatstrokeVictim(parent.pawn, p);
            }
            return false;
        }
    }
}
