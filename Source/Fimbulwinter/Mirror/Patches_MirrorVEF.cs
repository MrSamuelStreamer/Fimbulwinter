using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Fimbulwinter.Mirror
{
    /// <summary>
    /// VEF psycasts (Vanilla Psycasts Expanded): aim at a psychic mirror, land on the caster.
    /// Bound by reflection and patched only when VEF is loaded, like the Ragnarok psycast carry.
    /// </summary>
    public static class MirrorVEF
    {
        private const string PsycastExtensionName = "VanillaPsycastsExpanded.AbilityExtension_Psycast";
        private const string PawnTargetMode = "Pawn";

        private static FieldInfo abilityDefField;
        private static FieldInfo abilityPawnField;
        private static FieldInfo targetCountField;
        private static FieldInfo targetModesField;
        private static FieldInfo radiusField;
        private static FieldInfo targetingParamsListField;
        private static PropertyInfo modExtensionsProp;
        private static MethodInfo rangeMethod;
        private static MethodInfo extCanApplyOn;
        private static MethodInfo extValidateTarget;
        private static Type compAbilitiesType;
        private static FieldInfo castingTargetsField;

        private static readonly Dictionary<Def, bool> EligibleDefs = new Dictionary<Def, bool>();

        public static void TryPatch(Harmony harmony)
        {
            Type abilityType = AccessTools.TypeByName("VEF.Abilities.Ability");
            Type abilityDefType = AccessTools.TypeByName("VEF.Abilities.AbilityDef");
            Type extType = AccessTools.TypeByName("VEF.Abilities.AbilityExtension_AbilityMod");
            compAbilitiesType = AccessTools.TypeByName("VEF.Abilities.CompAbilities");
            if (abilityType == null || abilityDefType == null || extType == null || compAbilitiesType == null)
            {
                return;
            }

            abilityDefField = AccessTools.Field(abilityType, "def");
            abilityPawnField = AccessTools.Field(abilityType, "pawn");
            targetCountField = AccessTools.Field(abilityDefType, "targetCount");
            targetModesField = AccessTools.Field(abilityDefType, "targetModes");
            radiusField = AccessTools.Field(abilityDefType, "radius");
            targetingParamsListField = AccessTools.Field(abilityDefType, "targetingParametersList");
            modExtensionsProp = AccessTools.Property(abilityType, "AbilityModExtensions");
            rangeMethod = AccessTools.Method(abilityType, "GetRangeForPawn");
            extCanApplyOn = AccessTools.Method(extType, "CanApplyOn");
            extValidateTarget = AccessTools.Method(extType, "ValidateTarget");
            castingTargetsField = AccessTools.Field(compAbilitiesType, "currentlyCastingTargets");

            MethodInfo targetParamsGetter = AccessTools.PropertyGetter(abilityType, "targetParams");
            MethodInfo canHit = AccessTools.Method(abilityType, "CanHitTarget", new[] { typeof(LocalTargetInfo), typeof(bool) });
            MethodInfo validate = AccessTools.Method(abilityType, "ValidateTarget", new[] { typeof(LocalTargetInfo), typeof(bool) });
            MethodInfo startJob = AccessTools.Method(abilityType, "StartAbilityJob", new[] { typeof(GlobalTargetInfo[]) });

            if (new object[] { abilityDefField, abilityPawnField, targetCountField, targetModesField, radiusField,
                    targetingParamsListField, modExtensionsProp, rangeMethod, extCanApplyOn, extValidateTarget,
                    castingTargetsField, targetParamsGetter, canHit, validate, startJob }.Any(m => m == null))
            {
                Log.Warning("[Fimbulwinter] Psychic mirror: VEF ability API changed; mirror disabled for VEF psycasts.");
                return;
            }

            harmony.Patch(targetParamsGetter, postfix: new HarmonyMethod(typeof(MirrorVEF), nameof(TargetParamsPostfix)));
            harmony.Patch(canHit, postfix: new HarmonyMethod(typeof(MirrorVEF), nameof(CanHitTargetPostfix)));
            harmony.Patch(validate, postfix: new HarmonyMethod(typeof(MirrorVEF), nameof(ValidateTargetPostfix)));
            harmony.Patch(startJob, postfix: new HarmonyMethod(typeof(MirrorVEF), nameof(StartAbilityJobPostfix)));
        }

        public static void TargetParamsPostfix(object __instance, ref TargetingParameters __result)
        {
            if (PsychicMirror.PlayerIsTargetingWith(__instance) && Eligible(__instance))
            {
                __result = PsychicMirror.WithMirrors(__result);
            }
        }

        public static void CanHitTargetPostfix(object __instance, LocalTargetInfo target, ref bool __result)
        {
            if (PsychicMirror.IsMirror(target) && Eligible(__instance))
            {
                __result = CanReachReflection(__instance, target, showMessages: false);
            }
        }

        public static void ValidateTargetPostfix(object __instance, LocalTargetInfo target, bool showMessages, ref bool __result)
        {
            if (!PsychicMirror.IsMirror(target) || !Eligible(__instance))
            {
                return;
            }

            Pawn caster = Caster(__instance);
            __result = CanReachReflection(__instance, target, showMessages)
                && AllExtensions(__instance, extValidateTarget, new object[] { new LocalTargetInfo(caster), __instance, showMessages });
        }

        public static void StartAbilityJobPostfix(object __instance)
        {
            if (!Eligible(__instance))
            {
                return;
            }

            Pawn caster = Caster(__instance);
            ThingComp comp = caster?.AllComps?.Find(c => compAbilitiesType.IsInstanceOfType(c));
            if (comp == null || !(castingTargetsField.GetValue(comp) is GlobalTargetInfo[] targets))
            {
                return;
            }

            for (int i = 0; i < targets.Length; i++)
            {
                if (PsychicMirror.IsMirror(targets[i].Thing))
                {
                    targets[i] = new GlobalTargetInfo(caster);
                }
            }
        }

        private static bool CanReachReflection(object ability, LocalTargetInfo mirror, bool showMessages)
        {
            Pawn caster = Caster(ability);
            if (caster == null || !PsychicMirror.CasterSeesMirror(caster, mirror.Thing))
            {
                if (showMessages && caster != null)
                {
                    Messages.Message("MSSV_MirrorNoLineOfSight".Translate(caster.Named("PAWN")), mirror.Thing,
                        MessageTypeDefOf.RejectInput, historical: false);
                }

                return false;
            }

            float range = (float)rangeMethod.Invoke(ability, null);
            if (mirror.Cell.DistanceTo(caster.Position) >= range)
            {
                return false;
            }

            return PsychicMirror.RulesAcceptCaster(OriginalParams(ability), caster, ability as ITargetingSource)
                && AllExtensions(ability, extCanApplyOn, new object[] { new LocalTargetInfo(caster), ability, false });
        }

        private static bool AllExtensions(object ability, MethodInfo check, object[] args)
        {
            if (!(modExtensionsProp.GetValue(ability) is IEnumerable extensions))
            {
                return true;
            }

            foreach (object ext in extensions)
            {
                if (!(bool)check.Invoke(ext, args))
                {
                    return false;
                }
            }

            return true;
        }

        private static Pawn Caster(object ability) => abilityPawnField.GetValue(ability) as Pawn;

        private static TargetingParameters OriginalParams(object ability)
        {
            var list = targetingParamsListField.GetValue(abilityDefField.GetValue(ability)) as IList;
            return list != null && list.Count > 0 ? list[0] as TargetingParameters : null;
        }

        private static bool Eligible(object ability)
        {
            if (!(abilityDefField.GetValue(ability) is Def def))
            {
                return false;
            }

            if (!EligibleDefs.TryGetValue(def, out bool eligible))
            {
                eligible = ComputeEligible(def);
                EligibleDefs[def] = eligible;
            }

            return eligible;
        }

        private static bool ComputeEligible(Def def)
        {
            if ((int)targetCountField.GetValue(def) != 1 || (float)radiusField.GetValue(def) > 0f)
            {
                return false;
            }

            var modes = targetModesField.GetValue(def) as IList;
            if (modes == null || modes.Count == 0 || modes[0]?.ToString() != PawnTargetMode)
            {
                return false;
            }

            return def.modExtensions != null
                && def.modExtensions.Any(e => e.GetType().FullName == PsycastExtensionName);
        }
    }
}
