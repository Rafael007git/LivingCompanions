using FurnitureAnimations;
using FurnitureAnimationsMod;
using HarmonyLib;
using LivingCompanions.CastleLife;
using LivingCompanions.Core;
using LivingCompanions.Somatic.Emotions;
using LivingCompanions.Somatic.Visuals;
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

        private CharacterCustomization _carriedCompanion;
        private Transform _attachAnchor;
        // Локальное смещение от chestUpper носителя до поверхности правого плеча (вправо, вверх, вперёд)
        private static readonly Vector3 CarrierShoulderLocalOffset = new Vector3(0.15f, 0.11f, 0.00f);
        // Локальное смещение от корня (стоп) переносимой компаньонки до точки опоры её тела на плече
        private static readonly Vector3 CarriedBodyAnchorLocal = new Vector3(-0.05f, 1.09f, 0.02f);
        private GameObject _debugSocketMarker;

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

            Vector3 localShoulder = CarrierShoulderLocalOffset + ModConfig.CarryLocalPosOffset.Value;
            if (_debugSocketMarker != null)
            {
                _debugSocketMarker.transform.localPosition = localShoulder;
            }

            Quaternion targetRot = _attachAnchor.rotation * Quaternion.Euler(ModConfig.CarryLocalRotOffset.Value);
            Vector3 shoulderWorldPos = _attachAnchor.TransformPoint(localShoulder);

            Vector3 targetScale = _carriedCompanion.transform.lossyScale;
            Vector3 scaledAnchor = Vector3.Scale(CarriedBodyAnchorLocal, targetScale);

            _carriedCompanion.transform.rotation = targetRot;
            _carriedCompanion.transform.position = shoulderWorldPos - (targetRot * scaledAnchor);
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

        public bool StartCarry(CharacterCustomization companion)
        {
            if (IsCarrying || companion == null || Player.code == null)
                return false;

            if (companion.interactingObject != null || LoveKinematicBridge.IsFurnitureLocked(companion))
                return false;

            Transform playerRoot = Player.code.transform;
            var playerOverlay = playerRoot.GetComponent<CompanionPoseOverlay>() ?? playerRoot.gameObject.AddComponent<CompanionPoseOverlay>();
            var playerBones = playerOverlay.GetBoneMap();

            _attachAnchor = playerBones.TryGetValue("chestUpper", out Transform playerChestUpper)
                ? playerChestUpper
                : playerRoot;

            _carriedCompanion = companion;

            if (_debugSocketMarker != null) Destroy(_debugSocketMarker);
            _debugSocketMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _debugSocketMarker.name = "LC_ShoulderSocketMarker";
            Destroy(_debugSocketMarker.GetComponent<Collider>());
            _debugSocketMarker.transform.SetParent(_attachAnchor, false);
            _debugSocketMarker.transform.localPosition = CarrierShoulderLocalOffset + ModConfig.CarryLocalPosOffset.Value;
            _debugSocketMarker.transform.localScale = Vector3.one * 0.06f;
            var renderer = _debugSocketMarker.GetComponent<Renderer>();
            if (renderer != null) renderer.material.color = Color.red;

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

            // 2. Корректируем AI/эмоции из CompanionEmotionsMod
            ToggleCompanionEmotionsScripts(companion, false);

            // 3. Отключаем штатный Animator компаньонки и сразу ставим её на якорь
            _companionAnimator = companion.GetComponentInChildren<Animator>();

            UpdateCarriedTransform();

            // Гарантируем, что кинематический трекинг LoveKinematic АКТИВЕН во время переноски
            /* CharacterCustomization playerCc = playerRoot.GetComponent<CharacterCustomization>();
            if (playerCc != null) FurnitureAnimAPI.SetKinematicTracking(playerCc, true);
            FurnitureAnimAPI.SetKinematicTracking(companion, true); */

            // 4. Запускаем позу/анимацию "меня несут" на компаньонке (приоритет у .json клипа из Animation Studio)
            string carriedJsonPath = FindJsonPosePath("carried_ots-01");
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
                    _companionPoseOverlay = companion.gameObject.GetComponent<CompanionPoseOverlay>()
                                            ?? companion.gameObject.AddComponent<CompanionPoseOverlay>();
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
            string carrierJsonPath = FindJsonPosePath("carrier_ots-01");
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
                    _playerPoseOverlay = playerRoot.gameObject.GetComponent<CompanionPoseOverlay>()
                                         ?? playerRoot.gameObject.AddComponent<CompanionPoseOverlay>();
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

            LivingCompanionsPlugin.Log.LogInfo($"[CarryManager] Player picked up companion: {companion.name} at point {playerRoot.position}");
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
            if (_debugSocketMarker != null)
            {
                Destroy(_debugSocketMarker);
                _debugSocketMarker = null;
            }
            _attachAnchor = null;
            _nativeCompanionScript = null;

            StartCoroutine(CheckPlayerNextFrames());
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

            LivingCompanionsPlugin.Log.LogInfo($"[CarryManager] Companion {companion.name} was placed on furniture: {(furniture != null ? furniture.name : "null")}");

            _carriedCompanion = null;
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
