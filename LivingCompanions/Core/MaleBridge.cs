using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine;

namespace LivingCompanions.Core
{
    public static class MaleBridge
    {
        private static MethodInfo _isMaleMethod;
        private static MethodInfo _wearingMethod;
        private static bool _lookupAttempted;

        private static void EnsureLookedUp()
        {
            if (_lookupAttempted) return;
            _lookupAttempted = true;

            try
            {
                if (!Chainloader.PluginInfos.TryGetValue("curvilinea.incubusplus", out PluginInfo info) || info?.Instance == null)
                    return;

                Type apiType = info.Instance.GetType().Assembly.GetType("IncubusPlusApi");
                if (apiType == null)
                {
                    LivingCompanionsPlugin.Log?.LogInfo("[MaleBridge] IncubusPlus found, but IncubusPlusApi is missing.");
                    return;
                }

                _isMaleMethod = apiType.GetMethod("IsMale", BindingFlags.Public | BindingFlags.Static);
                _wearingMethod = apiType.GetMethod("Wearing", BindingFlags.Public | BindingFlags.Static);

                if (_isMaleMethod != null)
                {
                    LivingCompanionsPlugin.Log?.LogInfo($"[MaleBridge] Linked to IncubusPlusApi (Wearing={_wearingMethod != null}).");
                }
            }
            catch (Exception ex)
            {
                LivingCompanionsPlugin.Log?.LogWarning($"[MaleBridge] Reflection lookup failed: {ex.Message}");
            }
        }

        public static bool IsMale(Component character)
        {
            if (character == null) return false;
            EnsureLookedUp();
            if (_isMaleMethod == null) return false;

            try
            {
                return (bool)_isMaleMethod.Invoke(null, new object[] { character });
            }
            catch
            {
                return false;
            }
        }

        public static bool IsWearing(Component character, string piece)
        {
            if (character == null || string.IsNullOrEmpty(piece)) return false;
            EnsureLookedUp();
            if (_wearingMethod == null) return false;

            try
            {
                return (bool)_wearingMethod.Invoke(null, new object[] { character, piece });
            }
            catch
            {
                return false;
            }
        }

        public static bool IsMaleTopless(Component character)
        {
            if (!IsMale(character) || _wearingMethod == null) return false;
            return !IsWearing(character, "Coat") && !IsWearing(character, "T-shirt");
        }

        public static bool IsMaleBottomless(Component character)
        {
            if (!IsMale(character) || _wearingMethod == null) return false;
            return !IsWearing(character, "Trousers") && !IsWearing(character, "Briefs");
        }
    }
}
