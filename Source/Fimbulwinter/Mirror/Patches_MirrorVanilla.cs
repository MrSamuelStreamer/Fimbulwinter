using HarmonyLib;
using RimWorld;
using Verse;

namespace Fimbulwinter.Mirror
{
    /// <summary>Vanilla (Royalty) psycasts: aim at a psychic mirror, land on the caster.</summary>
    public static class MirrorVanilla
    {
        public static bool Eligible(Ability ability)
        {
            if (!(ability is Psycast) || ability.pawn == null || ability.def?.verbProperties == null)
            {
                return false;
            }

            TargetingParameters parms = ability.def.verbProperties.targetParams;
            return ability.def.verbProperties.targetable
                && parms != null && parms.canTargetPawns && !parms.canTargetSelf
                && !ability.def.HasAreaOfEffect
                && ability.CompOfType<CompAbilityEffect_WithDest>() == null;
        }
    }

    [HarmonyPatch(typeof(Verb), nameof(Verb.targetParams), MethodType.Getter)]
    public static class Patch_Verb_TargetParams_Mirror
    {
        public static void Postfix(Verb __instance, ref TargetingParameters __result)
        {
            if (__instance is Verb_CastAbility cast
                && PsychicMirror.PlayerIsTargetingWith(__instance)
                && MirrorVanilla.Eligible(cast.ability))
            {
                __result = PsychicMirror.WithMirrors(__result);
            }
        }
    }

    [HarmonyPatch(typeof(Verb_CastAbility), nameof(Verb_CastAbility.ValidateTarget))]
    public static class Patch_VerbCastAbility_ValidateTarget_Mirror
    {
        public static bool Prefix(Verb_CastAbility __instance, LocalTargetInfo target, bool showMessages, ref bool __result)
        {
            if (!PsychicMirror.IsMirror(target) || !MirrorVanilla.Eligible(__instance.ability))
            {
                return true;
            }

            Ability ability = __instance.ability;
            Pawn caster = ability.pawn;
            __result = Validate(__instance, ability, caster, target, showMessages);
            return false;
        }

        private static bool Validate(Verb_CastAbility verb, Ability ability, Pawn caster, LocalTargetInfo mirror, bool showMessages)
        {
            if (!PsychicMirror.CasterSeesMirror(caster, mirror.Thing))
            {
                if (showMessages)
                {
                    Messages.Message("MSSV_MirrorNoLineOfSight".Translate(caster.Named("PAWN")), mirror.Thing,
                        MessageTypeDefOf.RejectInput, historical: false);
                }

                return false;
            }

            if (verb.EffectiveRange > 0f && !verb.CanHitTarget(mirror))
            {
                return false;
            }

            if (!PsychicMirror.RulesAcceptCaster(ability.def.verbProperties.targetParams, caster, verb)
                || !verb.IsApplicableTo(caster, showMessages))
            {
                return false;
            }

            var self = new LocalTargetInfo(caster);
            foreach (CompAbilityEffect comp in ability.EffectComps)
            {
                if (!comp.Valid(self, showMessages))
                {
                    return false;
                }
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Ability), nameof(Ability.CanApplyOn), typeof(LocalTargetInfo))]
    public static class Patch_Ability_CanApplyOn_Mirror
    {
        public static void Prefix(Ability __instance, ref LocalTargetInfo target)
        {
            if (PsychicMirror.IsMirror(target) && MirrorVanilla.Eligible(__instance))
            {
                target = __instance.pawn;
            }
        }
    }

    [HarmonyPatch(typeof(Psycast), nameof(Psycast.Activate), typeof(LocalTargetInfo), typeof(LocalTargetInfo))]
    public static class Patch_Psycast_Activate_Mirror
    {
        public static void Prefix(Psycast __instance, ref LocalTargetInfo target)
        {
            if (PsychicMirror.IsMirror(target) && MirrorVanilla.Eligible(__instance))
            {
                target = __instance.pawn;
            }
        }
    }
}
