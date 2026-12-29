using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine;
using LivingCompanions.Core;

namespace LivingCompanions.Somatic.Physics
{
    public static class CurvaceousBridge
    {
        private static MethodInfo _slapMethod;
        private static MethodInfo _slapAtMethod;
        private static MethodInfo _hasPhysicsMethod;
        private static PropertyInfo _lastErrorProp;
        private static bool _lookupAttempted;

        private static void EnsureLookedUp()
        {
            if (_lookupAttempted) return;
            _lookupAttempted = true;

            try
            {
                if (!Chainloader.PluginInfos.TryGetValue("curvilinea.curvaceous", out PluginInfo info) || info?.Instance == null)
                    return;

                Type apiType = info.Instance.GetType().Assembly.GetType("CurvaceousApi");
                if (apiType == null)
                {
                    LivingCompanionsPlugin.Log?.LogInfo("[CurvaceousBridge] Curvaceous found, but CurvaceousApi is missing (older version). Using built-in jiggle.");
                    return;
                }

                _slapMethod = apiType.GetMethod("BumSlap", BindingFlags.Public | BindingFlags.Static);
                _slapAtMethod = apiType.GetMethod("BumSlapAt", BindingFlags.Public | BindingFlags.Static);
                _hasPhysicsMethod = apiType.GetMethod("HasBumPhysics", BindingFlags.Public | BindingFlags.Static);
                _lastErrorProp = apiType.GetProperty("LastError", BindingFlags.Public | BindingFlags.Static);

                if (_slapMethod != null && _hasPhysicsMethod != null)
                {
                    LivingCompanionsPlugin.Log?.LogInfo("[CurvaceousBridge] Linked to CurvaceousApi v1.");
                }
            }
            catch (Exception ex)
            {
                LivingCompanionsPlugin.Log?.LogWarning($"[CurvaceousBridge] Reflection lookup failed: {ex.Message}");
            }
        }

        public static bool IsAvailable(Component character)
        {
            if (character == null) return false;
            EnsureLookedUp();
            if (_hasPhysicsMethod == null) return false;

            try
            {
                return (bool)_hasPhysicsMethod.Invoke(null, new object[] { character });
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// cheek: 0 = left glute, 1 = right glute, -1 = both
        /// strength: 1.0 = hard slap (~3 cm), max 3.0
        /// </summary>
        public static bool Slap(Component character, int cheek, float strength, Vector3 direction)
        {
            if (character == null) return false;
            EnsureLookedUp();
            if (_slapMethod == null) return false;

            try
            {
                float clampedStrength = Mathf.Clamp(strength, 0.05f, 3.0f);
                return (bool)_slapMethod.Invoke(null, new object[] { character, cheek, clampedStrength, direction });
            }
            catch
            {
                return false;
            }
        }

        public static string GetLastError()
        {
            if (_lastErrorProp == null) return string.Empty;
            try
            {
                return _lastErrorProp.GetValue(null, null) as string ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
