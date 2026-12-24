using FurnitureAnimations;
using FurnitureAnimationsMod;
using HarmonyLib;
using LivingCompanions.CastleLife;
using LivingCompanions.Core;
using UnityEngine;

namespace LivingCompanions.Patches
{
    [HarmonyPatch(typeof(Companion), "CS")]
    public static class CompanionCastleAIPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(Companion __instance)
        {
            if (ModConfig.EnableCastleLifeFix != null && !ModConfig.EnableCastleLifeFix.Value) return true;
            if (__instance == null || __instance._ID == null || __instance._ID.isDead) return true;
            if (Global.code == null || Global.code.onGUI || Global.code.curlocation == null) return true;

            if (Global.code.curlocation.locationType == LocationType.home)
            {
                var cc = __instance.GetComponent<CharacterCustomization>();
                if (cc != null && (cc.interactingObject != null || LoveKinematicBridge.IsFurnitureLocked(cc)))
                {
                    return false;
                }

                CastleWanderTracker tracker = __instance.GetComponent<CastleWanderTracker>();
                if (tracker != null && tracker.IsWandering)
                {
                    return false;
                }
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(UIFreePose), nameof(UIFreePose.Close))]
    public static class UIFreePoseClosePatch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            if (ModConfig.EnableCastleLifeFix != null && !ModConfig.EnableCastleLifeFix.Value) return;

            if (Player.code != null && Player.code.anim != null && Player.code.anim.enabled)
            {
                Player.code.anim.speed = 1f;
            }

            if (Global.code != null && Global.code.companions != null)
            {
                foreach (Transform comp in Global.code.companions.items)
                {
                    if (!comp) continue;

                    Animator anim = comp.GetComponent<Animator>();
                    if (anim != null && anim.enabled)
                    {
                        anim.speed = 1f;

                        CastleWanderTracker tracker = comp.GetComponent<CastleWanderTracker>();
                        if (tracker != null)
                        {
                            tracker.UnfreezePhysics();
                        }
                        else
                        {
                            Rigidbody rb = comp.GetComponent<Rigidbody>();
                            if (rb != null)
                            {
                                rb.isKinematic = false;
                                rb.useGravity = true;
                                rb.constraints = RigidbodyConstraints.FreezeRotation;
                            }
                        }
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(Companion), nameof(Companion.InteractWithFurniture))]
    public static class CompanionFurniturePatch
    {
        [HarmonyPrefix]
        public static bool Prefix(Companion __instance)
        {
            if (ModConfig.EnableCastleLifeFix != null && !ModConfig.EnableCastleLifeFix.Value) return true;
            return false;
        }
    }
}