using FurnitureAnimations;
using FurnitureAnimationsMod;
using HarmonyLib;
using LivingCompanions.CastleLife;
using LivingCompanions.Core;
using LivingCompanions.Somatic.Emotions;
using LivingCompanions.Somatic.Visuals;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.AI;

namespace LivingCompanions.Interactions
{
    [DefaultExecutionOrder(15000)]
    public class CarryManager : MonoBehaviour
    {
        public static CarryManager Instance { get; private set; }
        public static bool IsCarrying => Instance != null && Instance._carriedCompanion != null;
        public static CharacterCustomization CarriedCompanion => Instance?._carriedCompanion;

        private struct CarryAnchorSettings
        {
            public string CarrierBone;
            public Vector3 CarrierOffset;
            public Vector3 CarriedAnchor;
            public Vector3 RotationOffset;

            public static CarryAnchorSettings DefaultOts => new CarryAnchorSettings
            {
                CarrierBone = "chestUpper",
                CarrierOffset = new Vector3(0.13f, 0.12f, 0.01f),
                CarriedAnchor = new Vector3(0.02f, 1.17f, -0.03f),
                RotationOffset = new Vector3(12.00f, 0.00f, -19.00f)
            };
        }

        private CharacterCustomization _carriedCompanion;
        private Transform _attachAnchor;
        private Transform _carriedHipBone;
        private CarryAnchorSettings _activeAnchor = CarryAnchorSettings.DefaultOts;

        // Кэш мировых точек для рентген-отладки (F8)
        private Vector3 _debugCarrierSocketWorld;
        private Quaternion _debugCarrierSocketRot = Quaternion.identity;
        private Vector3 _debugCarriedAnchorWorld;

        private Animator _companionAnimator;
        private NavMeshAgent _companionAgent;
        private CharacterController _companionCharCtrl;
        private Companion _nativeCompanionScript;
        private readonly List<Collider> _disabledColliders = new List<Collider>();
        private bool _wasWanderTrackerEnabled;

        private struct SavedRigidbodyState
        {
            public Rigidbody rb;
            public bool isKinematic;
            public RigidbodyInterpolation interpolation;
        }
        private readonly List<SavedRigidbodyState> _savedRigidbodies = new List<SavedRigidbodyState>();

        private CompanionPoseOverlay _playerPoseOverlay;
        private CompanionPoseOverlay _companionPoseOverlay;

        private void Awake()
        {
            Instance = this;
        }

        private void LateUpdate()
        {
            if (IsCarrying && _carriedCompanion != null && _attachAnchor != null)
            {
                UpdateCarriedTransform();
            }
        }

        private void UpdateCarriedTransform()
        {
            if (_carriedCompanion == null || _attachAnchor == null)
                return;

            Vector3 localShoulder = _activeAnchor.CarrierOffset + ModConfig.CarryLocalPosOffset.Value;
            Vector3 localEuler = _activeAnchor.RotationOffset + ModConfig.CarryLocalRotOffset.Value;

            Quaternion targetRot = _attachAnchor.rotation * Quaternion.Euler(localEuler);
            Vector3 shoulderWorldPos = _attachAnchor.TransformPoint(localShoulder);

            Vector3 rootScale = _carriedCompanion.transform.lossyScale;
            Vector3 anchorScale = rootScale;
            if (_carriedHipBone != null && rootScale.x > 0.0001f && rootScale.y > 0.0001f && rootScale.z > 0.0001f)
            {
                Vector3 hipWorldScale = _carriedHipBone.lossyScale;
                anchorScale = new Vector3(
                    hipWorldScale.x / rootScale.x,
                    hipWorldScale.y / rootScale.y,
                    hipWorldScale.z / rootScale.z
                );
            }
            Vector3 scaledAnchor = Vector3.Scale(_activeAnchor.CarriedAnchor, anchorScale);

            _carriedCompanion.transform.rotation = targetRot;
            _carriedCompanion.transform.position = shoulderWorldPos - (targetRot * scaledAnchor);

            _debugCarrierSocketWorld = shoulderWorldPos;
            _debugCarrierSocketRot = targetRot;
            _debugCarriedAnchorWorld = _carriedCompanion.transform.position + (targetRot * scaledAnchor);
        }

        private void ToggleCompanionEmotionsScripts(CharacterCustomization companion, bool state)
        {
            if (companion == null) return;

            // 1. ИИ блуждания в замке ставим на паузу на время переноски
            var wanderTracker = companion.GetComponent<CastleWanderTracker>();
            if (wanderTracker != null)
            {
                if (!state)
                {
                    _wasWanderTrackerEnabled = wanderTracker.enabled;
                    wanderTracker.enabled = false;
                }
                else
                {
                    wanderTracker.enabled = _wasWanderTrackerEnabled;
                }
            }

            // 2. Контроллер эмоций НЕ отключаем, а переводим в режим переноски (IsCarried)
            var emotionCtrl = companion.GetComponent<CompanionEmotionController>();
            if (emotionCtrl != null)
            {
                emotionCtrl.IsCarried = !state;
            }
        }

        public bool StartCarry(CharacterCustomization companion, string styleBaseName = "ots-01")
        {
            if (IsCarrying || companion == null || Player.code == null)
                return false;

            if (companion.interactingObject != null || LoveKinematicBridge.IsFurnitureLocked(companion))
                return false;

            string carriedJsonPath = FindJsonPosePath($"carried_{styleBaseName}");
            _activeAnchor = LoadCarryAnchorFromJson(carriedJsonPath);

            Transform playerRoot = Player.code.transform;
            var playerOverlay = playerRoot.GetComponent<CompanionPoseOverlay>() ?? playerRoot.gameObject.AddComponent<CompanionPoseOverlay>();
            var playerBones = playerOverlay.GetBoneMap();

            _attachAnchor = playerBones.TryGetValue(_activeAnchor.CarrierBone, out Transform carrierBoneTrans)
                ? carrierBoneTrans
                : playerRoot;

            var compOverlay = companion.GetComponent<CompanionPoseOverlay>() ?? companion.gameObject.AddComponent<CompanionPoseOverlay>();
            compOverlay.GetBoneMap().TryGetValue("hip", out _carriedHipBone);

            _carriedCompanion = companion;

            // 1. Отключаем навигацию и контроллер столкновений компаньонки
            _companionAgent = companion.GetComponent<NavMeshAgent>();
            if (_companionAgent != null && _companionAgent.enabled)
            {
                _companionAgent.isStopped = true;
                _companionAgent.enabled = false;
            }

            _companionCharCtrl = companion.GetComponent<CharacterController>();
            if (_companionCharCtrl != null) _companionCharCtrl.enabled = false;

            // Отключаем родной скрипт Companion на время переноски, чтобы он не пытался возвращать её назад
            _nativeCompanionScript = companion.GetComponent<Companion>();
            if (_nativeCompanionScript != null && _nativeCompanionScript.enabled)
            {
                _nativeCompanionScript.enabled = false;
            }

            // Переводим все Rigidbody в кинематический режим без интерполяции
            _savedRigidbodies.Clear();
            foreach (var rb in companion.GetComponentsInChildren<Rigidbody>(true))
            {
                if (rb == null) continue;
                _savedRigidbodies.Add(new SavedRigidbodyState
                {
                    rb = rb,
                    isKinematic = rb.isKinematic,
                    interpolation = rb.interpolation
                });
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.None;
            }

            _disabledColliders.Clear();
            foreach (var col in companion.GetComponentsInChildren<Collider>(true))
            {
                if (col.enabled && !col.isTrigger)
                {
                    col.enabled = false;
                    _disabledColliders.Add(col);
                }
            }

            var wanderTracker = companion.GetComponent<CastleWanderTracker>();
            if (wanderTracker != null)
                wanderTracker.ResetWanderState(isCarried: true);

            if (_nativeCompanionScript != null && FollowManager.IsCalling(_nativeCompanionScript))
            {
                FollowManager.RemoveCompanion(_nativeCompanionScript);
            }

            // 2. Корректируем AI/эмоции из CompanionEmotionsMod
            ToggleCompanionEmotionsScripts(companion, false);

            // 3. Отключаем штатный Animator компаньонки и сразу ставим её на якорь
            _companionAnimator = companion.GetComponentInChildren<Animator>();

            UpdateCarriedTransform();

            // 4. Запускаем позу/анимацию "меня несут" на компаньонке (приоритет у .json клипа из Animation Studio)
            if (!string.IsNullOrEmpty(carriedJsonPath))
            {
                FurnitureAnimAPI.PlayStandaloneJsonFile(
                    companion,
                    carriedJsonPath,
                    BoneMasks.AllBody,
                    ignoreRootTransform: true,
                    keepNativeAnimatorAlive: true
                );
            }
            else
            {
                var carriedPose = CompanionPoseOverlay.LoadPose("Carried_Default");
                if (carriedPose != null)
                {
                    _companionPoseOverlay = compOverlay;
                    _companionPoseOverlay.SetPoseLayer(
                        "carry_target",
                        carriedPose,
                        BoneMasks.AllBody,
                        priority: 30,
                        targetWeight: 1.0f,
                        blendSpeed: 8.0f,
                        applyHipPosition: true
                    );
                }
            }

            // 5. Запускаем позу/анимацию переноски на игроке (ТОЛЬКО верхняя часть тела)
            string carrierJsonPath = FindJsonPosePath($"carrier_{styleBaseName}");
            CharacterCustomization playerCc = playerRoot.GetComponent<CharacterCustomization>();
            if (!string.IsNullOrEmpty(carrierJsonPath) && playerCc != null)
            {
                FurnitureAnimAPI.PlayStandaloneJsonFile(
                    playerCc,
                    carrierJsonPath,
                    BoneMasks.CarrierUpperBody,
                    ignoreRootTransform: true,
                    keepNativeAnimatorAlive: true
                );
            }
            else
            {
                var carrierPose = CompanionPoseOverlay.LoadPose("Carrier_Default");
                if (carrierPose != null)
                {
                    _playerPoseOverlay = playerOverlay;
                    _playerPoseOverlay.SetPoseLayer(
                        "carry_carrier",
                        carrierPose,
                        BoneMasks.CarrierUpperBody,
                        priority: 30,
                        targetWeight: 1.0f,
                        blendSpeed: 8.0f,
                        applyHipPosition: false
                    );
                }
            }

            string startBark = BarkLocalization.GetRandom("carry_start", companion);
            if (!string.IsNullOrEmpty(startBark))
            {
                FloatingBarkManager.ShowBark(companion.transform, startBark, isCompanion: true, duration: 3.4f, delay: 0.15f);
            }

            LivingCompanionsPlugin.Log.LogInfo($"[CarryManager] Player picked up companion: {companion.name} (style='{styleBaseName}', bone='{_activeAnchor.CarrierBone}') at {playerRoot.position}");
            return true;
        }

        public void StopCarry()
        {
            if (!IsCarrying) return;

            CharacterCustomization droppedCompanion = _carriedCompanion;
            Transform p = Player.code != null ? Player.code.transform : null;
            LivingCompanionsPlugin.Log.LogInfo($"[TeleCheck] 0. Start StopCarry: Player={p?.position}");

            Vector3 dropPos = _carriedCompanion.transform.position;
            Quaternion dropRot = _carriedCompanion.transform.rotation;

            if (p != null)
            {
                dropPos = p.position + p.forward * 1.1f + Vector3.up * 0.1f;
                dropRot = Quaternion.LookRotation(-p.forward);
            }

            CharacterCustomization playerCc = p != null ? p.GetComponent<CharacterCustomization>() : null;
            if (playerCc != null) FurnitureAnimAPI.StopStandaloneJsonFile(playerCc);
            if (_carriedCompanion != null) FurnitureAnimAPI.StopStandaloneJsonFile(_carriedCompanion);

            if (_playerPoseOverlay != null) _playerPoseOverlay.StopLayer("carry_carrier", fadeOutSpeed: 8.0f);
            if (_companionPoseOverlay != null) _companionPoseOverlay.StopLayer("carry_target", fadeOutSpeed: 8.0f);
            LivingCompanionsPlugin.Log.LogInfo($"[TeleCheck] 1. After BoneDriver: Player={p?.position}");

            _carriedCompanion.transform.position = dropPos;
            _carriedCompanion.transform.rotation = dropRot;

            if (_companionAnimator != null) _companionAnimator.enabled = true;

            foreach (var state in _savedRigidbodies)
            {
                if (state.rb != null)
                {
                    state.rb.velocity = Vector3.zero;
                    state.rb.angularVelocity = Vector3.zero;
                    state.rb.isKinematic = state.isKinematic;
                    state.rb.interpolation = state.interpolation;
                }
            }
            _savedRigidbodies.Clear();

            foreach (var col in _disabledColliders)
            {
                if (col != null) col.enabled = true;
            }
            _disabledColliders.Clear();

            if (_companionCharCtrl != null) _companionCharCtrl.enabled = true;

            if (_companionAgent != null)
            {
                _companionAgent.enabled = true;
                _companionAgent.Warp(dropPos);
                _companionAgent.ResetPath();
                _companionAgent.isStopped = false;
            }
            LivingCompanionsPlugin.Log.LogInfo($"[TeleCheck] 2. After Physics/Agent: Player={p?.position}");

            if (_nativeCompanionScript != null)
            {
                _nativeCompanionScript.enabled = true;
            }
            LivingCompanionsPlugin.Log.LogInfo($"[TeleCheck] 3. After NativeCompanion.enabled: Player={p?.position}");

            ToggleCompanionEmotionsScripts(_carriedCompanion, true);
            var wanderTracker = droppedCompanion.GetComponent<CastleWanderTracker>();
            if (wanderTracker != null)
                wanderTracker.ResetWanderState(isCarried: false);

            string endBark = BarkLocalization.GetRandom("carry_end", droppedCompanion);
            if (!string.IsNullOrEmpty(endBark))
            {
                FloatingBarkManager.ShowBark(droppedCompanion.transform, endBark, isCompanion: true, duration: 3.2f, delay: 0.15f);
            }

            LivingCompanionsPlugin.Log.LogInfo($"[TeleCheck] 4. After EmotionsScripts: Player={p?.position}");

            _carriedCompanion = null;
            _carriedHipBone = null;
            _attachAnchor = null;
            _nativeCompanionScript = null;

            StartCoroutine(CheckPlayerNextFrames());
        }

        private class CarryAnchorDto
        {
            public string carrierBone;
            public float[] carrierOffset;
            public float[] carriedAnchor;
            public float[] rotationOffset;
        }

        private class CarryPoseRootDto
        {
            public CarryAnchorDto carryAnchor;
        }

        private static CarryAnchorSettings LoadCarryAnchorFromJson(string jsonPath)
        {
            CarryAnchorSettings result = CarryAnchorSettings.DefaultOts;
            if (string.IsNullOrEmpty(jsonPath) || !File.Exists(jsonPath))
                return result;

            try
            {
                var root = JsonConvert.DeserializeObject<CarryPoseRootDto>(File.ReadAllText(jsonPath));
                var anchor = root?.carryAnchor;
                if (anchor != null)
                {
                    if (!string.IsNullOrWhiteSpace(anchor.carrierBone))
                        result.CarrierBone = anchor.carrierBone.Trim();

                    if (anchor.carrierOffset != null && anchor.carrierOffset.Length >= 3)
                        result.CarrierOffset = new Vector3(anchor.carrierOffset[0], anchor.carrierOffset[1], anchor.carrierOffset[2]);

                    if (anchor.carriedAnchor != null && anchor.carriedAnchor.Length >= 3)
                        result.CarriedAnchor = new Vector3(anchor.carriedAnchor[0], anchor.carriedAnchor[1], anchor.carriedAnchor[2]);

                    if (anchor.rotationOffset != null && anchor.rotationOffset.Length >= 3)
                        result.RotationOffset = new Vector3(anchor.rotationOffset[0], anchor.rotationOffset[1], anchor.rotationOffset[2]);
                }
            }
            catch (System.Exception ex)
            {
                LivingCompanionsPlugin.Log?.LogWarning($"[CarryManager] Failed to parse carryAnchor from '{jsonPath}': {ex.Message}");
            }

            return result;
        }

        /// <summary>
        /// Освобождает компаньонку с рук и сразу передаёт её мебельному взаимодействию.
        /// </summary>
        public CharacterCustomization ReleaseToFurniture(Furniture furniture)
        {
            if (!IsCarrying) return null;

            CharacterCustomization companion = _carriedCompanion;

            if (_playerPoseOverlay != null) _playerPoseOverlay.StopLayer("carry_carrier", fadeOutSpeed: 8.0f);
            if (_companionPoseOverlay != null) _companionPoseOverlay.StopLayer("carry_target", fadeOutSpeed: 8.0f);

            CharacterCustomization playerCc = Player.code != null ? Player.code.GetComponent<CharacterCustomization>() : null;
            if (playerCc != null) FurnitureAnimAPI.StopStandaloneJsonFile(playerCc);
            if (companion != null) FurnitureAnimAPI.StopStandaloneJsonFile(companion);

            if (furniture != null)
            {
                companion.transform.position = furniture.transform.position;
            }

            if (_companionAnimator != null) _companionAnimator.enabled = true;

            foreach (var state in _savedRigidbodies)
            {
                if (state.rb != null)
                {
                    state.rb.velocity = Vector3.zero;
                    state.rb.angularVelocity = Vector3.zero;
                    state.rb.isKinematic = state.isKinematic;
                    state.rb.interpolation = state.interpolation;
                }
            }
            _savedRigidbodies.Clear();

            foreach (var col in _disabledColliders)
            {
                if (col != null) col.enabled = true;
            }
            _disabledColliders.Clear();

            if (_companionCharCtrl != null) _companionCharCtrl.enabled = true;

            if (_companionAgent != null)
            {
                _companionAgent.enabled = true;
                _companionAgent.Warp(companion.transform.position);
                _companionAgent.ResetPath();
                _companionAgent.isStopped = false;
            }

            if (_nativeCompanionScript != null)
            {
                _nativeCompanionScript.enabled = true;
            }

            ToggleCompanionEmotionsScripts(companion, true);

            var wanderTracker = companion.GetComponent<CastleWanderTracker>();
            if (wanderTracker != null)
                wanderTracker.ResetWanderState(isCarried: false);

            if (_nativeCompanionScript != null)
            {
                FollowManager.RemoveCompanion(_nativeCompanionScript);
            }

            LivingCompanionsPlugin.Log.LogInfo($"[CarryManager] Companion {companion.name} was placed on furniture: {(furniture != null ? furniture.name : "null")}");

            _carriedCompanion = null;
            _carriedHipBone = null;
            _attachAnchor = null;
            _nativeCompanionScript = null;

            return companion;
        }

        private System.Collections.IEnumerator CheckPlayerNextFrames()
        {
            yield return null;
            LivingCompanionsPlugin.Log.LogInfo($"[TeleCheck] 5. Next Update: Player={Player.code?.transform.position}");
            yield return new WaitForFixedUpdate();
            LivingCompanionsPlugin.Log.LogInfo($"[TeleCheck] 6. Next FixedUpdate: Player={Player.code?.transform.position}");
        }

        private static string FindJsonPosePath(string poseBaseName)
        {
            string posesRoot = Path.Combine(LivingCompanionsPlugin.ModDirectory, "poses");
            if (!Directory.Exists(posesRoot)) return null;

            string direct = Path.Combine(posesRoot, poseBaseName + ".json");
            if (File.Exists(direct)) return direct;

            string[] found = Directory.GetFiles(posesRoot, poseBaseName + ".json", SearchOption.AllDirectories);
            return found.Length > 0 ? found[0] : null;
        }

        private void OnGUI()
        {
            if (!IsCarrying || ModConfig.ShowDebugOverlay == null || !ModConfig.ShowDebugOverlay.Value) return;

            Camera cam = Camera.main;
            if (cam == null || !DebugGizmoDrawer.BeginQuads()) return;

            DebugGizmoDrawer.DrawScreenCircle(cam, _debugCarrierSocketWorld, 0.04f, 20, new Color(1f, 0.88f, 0.15f, 0.9f));
            DebugGizmoDrawer.DrawScreenCircle(cam, _debugCarriedAnchorWorld, 0.028f, 20, new Color(0.15f, 0.95f, 0.3f, 0.95f));
            DebugGizmoDrawer.DrawAxes(cam, _debugCarrierSocketWorld, _debugCarrierSocketRot, 0.14f);

            DebugGizmoDrawer.EndQuads();
        }

        [HarmonyPatch(typeof(ThirdPersonCharacter), nameof(ThirdPersonCharacter.Move))]
        public static class PlayerWalkMovePatch
        {
            private const float CarryWalkSpeed = 0.50f;
            private const float CarryFastWalkSpeed = 0.85f;
            private const float CarryFastWalkStaminaDrain = 100.0f;

            [HarmonyPrefix]
            public static void Prefix(ThirdPersonCharacter __instance, ref Vector3 move, ref bool crouch, ref bool jump)
            {
                if (!CarryManager.IsCarrying || Player.code == null || Player.code.customization == null)
                    return;

                if (__instance.gameObject != Player.code.gameObject)
                    return;

                jump = false;
                crouch = false;

                bool isMoving = move.sqrMagnitude > 0.01f;
                bool wantsFastWalk = Player.code.customization.sprinting && isMoving;

                // Гасим наклонную спринтерскую стойку — корпус остаётся прямым, шаг укороченный и частый
                if (Player.code.customization.sprinting)
                {
                    Player.code.customization.Unsprint();
                }

                if (wantsFastWalk && Player.code._ID != null)
                {
                    if (Player.code._ID.stamina > 15f)
                    {
                        Player.code._ID.stamina = Mathf.Max(0f, Player.code._ID.stamina - CarryFastWalkStaminaDrain * Time.deltaTime);
                    }
                    else
                    {
                        wantsFastWalk = false;
                    }
                }

                float maxSpeed = wantsFastWalk ? CarryFastWalkSpeed : CarryWalkSpeed;
                if (move.sqrMagnitude > maxSpeed * maxSpeed)
                {
                    move = move.normalized * maxSpeed;
                }
            }
        }

    }
}
