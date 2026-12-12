using EFT;
using EFT.Ballistics;
using EFT.HealthSystem;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using System;
using System.Reflection;

namespace Deminvincibility.Patches
{
    internal class ApplyDamage : ModulePatch
    {
        private static readonly EBodyPart[] bodyParts =
        {
            EBodyPart.Head,
            EBodyPart.Chest,
            EBodyPart.Stomach,
            EBodyPart.LeftArm,
            EBodyPart.RightArm,
            EBodyPart.LeftLeg,
            EBodyPart.RightLeg
        };

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ActiveHealthController),
                nameof(ActiveHealthController.ApplyDamage), new[] { typeof(EBodyPart), typeof(float), typeof(DamageInfo) });
        }

        [PatchPrefix]
        private static bool Prefix(ActiveHealthController __instance, EBodyPart bodyPart, ref float damage)
        {
            try
            {
                var player = __instance.Player;
                if (player == null || !player.IsYourPlayer)
                {
                    return true;
                }

                var currentHealth = __instance.GetBodyPartHealth(bodyPart, false);

                // Remove negative health effects
                if (DeminvicibilityPlugin.MedicineBool.Value)
                {
                    foreach (EBodyPart bPart in bodyParts)
                    {
                        __instance.RemoveNegativeEffects(bPart);
                    }
                }

                // Scale damage based on our set damage %
                if (DeminvicibilityPlugin.CustomDamageModeVal.Value < 100)
                {
                    damage *= (float)DeminvicibilityPlugin.CustomDamageModeVal.Value / 100;
                }

                var healthSubtractedByDamage = currentHealth.Current - damage;
                if (DeminvicibilityPlugin.Keep1Health.Value && healthSubtractedByDamage < 1f)
                {
                    // Head and Chest will never be allowed below 1HP if Keep1Health is enabled
                    // Other limbs will also be protected if Allow0HpLimbs is disabled
                    if (bodyPart == EBodyPart.Head || bodyPart == EBodyPart.Chest || !DeminvicibilityPlugin.Allow0HpLimbs.Value)
                    {
                        damage = Math.Max(0, currentHealth.Current - 1f);
                    }
                }
            }
            catch (Exception e)
            {
                Logger.LogError(e);
            }

            return true;
        }
    }
}
