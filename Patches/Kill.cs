using System;
using System.Reflection;
using Deminvincibility.Model;
using EFT;
using EFT.Ballistics;
using EFT.HealthSystem;
using EFT.UI;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace Deminvincibility.Patches
{
    internal class Kill : ModulePatch
    {
        private const int ProtectionDurationMs = 350;
        private static bool hasSecondChance = true;
        private static long protectionEndsAt;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ActiveHealthController),
                nameof(ActiveHealthController.Kill), new[] { typeof(EDamageType) });
        }

        [PatchPrefix]
        public static bool Prefix(ActiveHealthController __instance)
        {
            var secondChanceTriggered = false;
            try
            {
                var player = __instance.Player;
                if (player == null || !player.IsYourPlayer)
                {
                    return true;
                }

                if (DeminvicibilityPlugin.Keep1Health.Value)
                {
                    return false;
                }

                var now = Environment.TickCount64;
                if (now < protectionEndsAt)
                {
                    return false;
                }

                if (!DeminvicibilityPlugin.SecondChanceProtection.Value || !hasSecondChance)
                {
                    return true;
                }

                hasSecondChance = false;
                protectionEndsAt = now + ProtectionDurationMs;
                secondChanceTriggered = true;

                if (DeminvicibilityPlugin.SecondChanceEffectRemoval.Value)
                {
                    foreach (var bodyPart in Enum.GetValues<EBodyPart>())
                    {
                        __instance.RemoveNegativeEffects(bodyPart);
                    }
                }

                RestoreCriticalBodyParts(__instance, DeminvicibilityPlugin.SecondChanceHealthRestoreAmount.Value);

                const string message = "SECOND CHANCE PROTECTION SAVED YOU, GOOD LUCK!";
                ConsoleScreen.Log(message);
                Logger.LogMessage(message);
                return false;
            }
            catch (Exception e)
            {
                Logger.LogError(e);
                return !secondChanceTriggered;
            }
        }

        private static void RestoreCriticalBodyParts(ActiveHealthController controller, SecondChanceRestoreEnum amount)
        {
            if (amount == SecondChanceRestoreEnum.None)
            {
                return;
            }

            var headHealth = controller.GetBodyPartHealth(EBodyPart.Head, false);
            var chestHealth = controller.GetBodyPartHealth(EBodyPart.Chest, false);
            float targetHeadHealth;
            float targetChestHealth;

            switch (amount)
            {
                case SecondChanceRestoreEnum.OneHealth:
                    targetHeadHealth = 1f;
                    targetChestHealth = 1f;
                    break;
                case SecondChanceRestoreEnum.Half:
                    targetHeadHealth = headHealth.Maximum / 2f;
                    targetChestHealth = chestHealth.Maximum / 2f;
                    break;
                case SecondChanceRestoreEnum.Full:
                    targetHeadHealth = headHealth.Maximum;
                    targetChestHealth = chestHealth.Maximum;
                    break;
                default:
                    Logger.LogError($"Unhandled SecondChanceRestoreEnum value: {amount}");
                    return;
            }

            // Preserve the existing head-based damage adjustment for both body parts.
            var damage = Math.Abs(targetHeadHealth - headHealth.Maximum);
            if (headHealth.Current < targetHeadHealth)
            {
                RestoreBodyPart(controller, EBodyPart.Head, damage);
            }

            if (chestHealth.Current < targetChestHealth)
            {
                RestoreBodyPart(controller, EBodyPart.Chest, damage);
            }
        }

        private static void RestoreBodyPart(ActiveHealthController controller, EBodyPart bodyPart, float damage)
        {
            if (!controller.FullRestoreBodyPart(bodyPart))
            {
                Logger.LogWarning($"Second chance could not restore {bodyPart}.");
                return;
            }

            var restoredHealth = controller.GetBodyPartHealth(bodyPart, false);
            if (restoredHealth.Current < restoredHealth.Maximum)
            {
                Logger.LogWarning($"Second chance restored {bodyPart} to {restoredHealth.Current}/{restoredHealth.Maximum} HP.");
                return;
            }

            controller.ApplyDamage(bodyPart, damage, new DamageInfo { DamageType = EDamageType.Undefined });
        }
    }
}
