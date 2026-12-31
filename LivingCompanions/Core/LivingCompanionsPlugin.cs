using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using LivingCompanions.CastleLife;
using LivingCompanions.Interactions;
using LivingCompanions.Somatic.Physics;
using LivingCompanions.Somatic.Visuals;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LivingCompanions.Core
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency("com.lorifel007.furnitureanimations", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("aedenthorn.Tattoos", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("curvilinea.curvaceous", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("curvilinea.incubusplus", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInProcess("She Will Punish Them.exe")]
    public class LivingCompanionsPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.lorifel007.livingcompanions";
        public const string PluginName = "Living Companions";
        public const string PluginVersion = "0.3.7";

        public static LivingCompanionsPlugin Instance { get; private set; }
        public static ManualLogSource Log { get; private set; }
        public static string ModDirectory { get; private set; }

        private Harmony _harmony;

        public struct SavedEmotionState
        {
            public float Embarrassment;
            public float Arousal;
        }

        public static readonly Dictionary<string, SavedEmotionState> EmotionMemory =
            new Dictionary<string, SavedEmotionState>();

        public static Texture2D BlushTexture;
        public static Texture2D BodyBlushTopTexture;
        public static Texture2D BodyBlushBottomTexture;
        public static Texture2D BodyBlushBothTexture;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            ModDirectory = Path.GetDirectoryName(Info.Location) ?? Paths.PluginPath;

            Log.LogInfo($"[{PluginName}] Initializing v{PluginVersion} from '{ModDirectory}'...");

            try
            {
                ModConfig.Initialize(Config);
                LoadAssets();

                _harmony = new Harmony(PluginGuid);
                foreach (var type in Assembly.GetExecutingAssembly().GetTypes())
                {
                    if (type.GetCustomAttributes(typeof(HarmonyPatch), true).Length > 0)
                    {
                        try
                        {
                            _harmony.CreateClassProcessor(type).Patch();
                        }
                        catch (Exception patchEx)
                        {
                            Log.LogWarning($"[Harmony] Skipped patch {type.FullName}: {patchEx.Message}");
                        }
                    }
                }

                LoveInteractionInterpreter.Initialize();
                ButtockJiggleModule.Initialize();
                BreastPhysicsModule.InitializeKinematicReactions();

                BarkLocalization.Initialize(ModDirectory);

                gameObject.AddComponent<FloatingBarkManager>();
                gameObject.AddComponent<RoleplayMenuUI>();
                gameObject.AddComponent<CarryManager>();
                gameObject.AddComponent<LateBreastPhysicsRunner>();

                SceneManager.sceneLoaded += OnSceneLoaded;

                Log.LogInfo($"[{PluginName}] Successfully loaded and initialized!");
            }
            catch (Exception ex)
            {
                Log.LogError($"[{PluginName}] Failed to initialize: {ex.Message}\n{ex.StackTrace}");
            }
        }

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, LoadSceneMode mode)
        {
            StartCoroutine(RecordEntryAfterLoad());
        }

        private void LoadAssets()
        {
            string texturesFolder = Path.Combine(ModDirectory, "textures");
            string posesFolder = Path.Combine(ModDirectory, "poses");

            if (!Directory.Exists(texturesFolder))
                Directory.CreateDirectory(texturesFolder);

            BlushTexture = LoadTextureAsset(texturesFolder, "face_blush.png", isRequired: true);
            BodyBlushTopTexture = LoadTextureAsset(texturesFolder, "body_blush_top.png", isRequired: false);
            BodyBlushBottomTexture = LoadTextureAsset(texturesFolder, "body_blush_bottom.png", isRequired: false);
            BodyBlushBothTexture = LoadTextureAsset(texturesFolder, "body_blush_both.png", isRequired: false);

            // PoseLoader.LoadAllCoverPoses(posesFolder);
            var coverNames = CompanionPoseOverlay.GetPoseNamesByPrefix("enf_cover-");
            if (coverNames != null)
            {
                for (int i = 0; i < coverNames.Count; i++)
                {
                    CompanionPoseOverlay.LoadPose(coverNames[i]);
                }
            }
            EmotionVfxAssets.LoadAll(ModDirectory);
        }

        private Texture2D LoadTextureAsset(string texturesFolder, string fileName, bool isRequired)
        {
            string fullPath = Path.Combine(texturesFolder, fileName);
            if (File.Exists(fullPath))
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.LoadImage(File.ReadAllBytes(fullPath));
                Log.LogInfo($"[{PluginName}] Successfully loaded {fileName} from: {fullPath}");
                return tex;
            }

            if (isRequired)
                Log.LogWarning($"[{PluginName}] {fileName} not found at: {fullPath}");
            else
                Log.LogInfo($"[{PluginName}] Optional texture {fileName} not found at: {fullPath}");

            return null;
        }

        private IEnumerator RecordEntryAfterLoad()
        {
            yield return null;
            yield return new WaitForSeconds(0.15f);
            if (Player.code != null)
            {
                FollowManager.RecordLocationEntry(Player.code.transform.position, Player.code.transform.rotation);
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(ModConfig.ToggleDebugKey.Value))
            {
                ModConfig.ShowDebugOverlay.Value = !ModConfig.ShowDebugOverlay.Value;
                Log.LogInfo($"[{PluginName}] Debug overlay toggled: {ModConfig.ShowDebugOverlay.Value}");
            }

            FollowManager.UpdatePlayerEntry();
        }

        [DefaultExecutionOrder(20000)]
        public class LateBreastPhysicsRunner : MonoBehaviour
        {
            private void LateUpdate()
            {
                BreastPhysicsModule.UpdatePerFrame();
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            ButtockJiggleModule.Shutdown();
            _harmony?.UnpatchSelf();
        }
    }
}