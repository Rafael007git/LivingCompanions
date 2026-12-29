using System.Collections.Generic;
using FurnitureAnimations;
using FurnitureAnimationsMod;
using LivingCompanions.Core;
using UnityEngine;
using UnityEngine.AI;

namespace LivingCompanions.CastleLife
{
    public class CastleWanderTracker : MonoBehaviour
    {
        private Companion _companion;
        private NavMeshAgent _agent;
        private CharacterCustomization _customization;

        private Furniture _targetFurniture;
        private Furniture _activeFurniture;
        private bool _isUsingFurniture;
        private bool _extendedForAudio;
        private float _routineTimer;
        private float _standUpDelayTimer;
        private float _stuckTimer;
        private Vector3 _destinationPos;
        private Vector3 _lastCheckPos;
        private Vector3 _startWalkPos;

        private static bool _furnitureObstaclesInitialized;

        public string DebugStatus { get; private set; } = "Init";
        public bool IsWandering => _agent != null && _agent.enabled && (_agent.hasPath || _agent.pathPending);

        private void Awake()
        {
            _companion = GetComponent<Companion>();
            _agent = GetComponent<NavMeshAgent>();
            _customization = GetComponent<CharacterCustomization>();
            _routineTimer = 5f;
        }

        public void ResetWanderState(bool isCarried = false)
        {
            _targetFurniture = null;
            _activeFurniture = null;
            _isUsingFurniture = false;
            _extendedForAudio = false;
            _standUpDelayTimer = 0f;
            _routineTimer = 10f;
            DebugStatus = isCarried ? "Enjoying her ride" : $"Idle (Next:{_routineTimer:F0}s)";
        }

        public void Tick(float deltaTime)
        {
            if (_companion == null || _agent == null || _customization == null) return;

            if (!_furnitureObstaclesInitialized && Global.code != null && Global.code.interactableFurnitures != null)
            {
                EnsureFurnitureObstacles();
            }

            if (_standUpDelayTimer > 0f)
            {
                _standUpDelayTimer -= deltaTime;
                DebugStatus = "Stabilizing stand up...";
                return;
            }

            if (_isUsingFurniture)
            {
                _routineTimer -= deltaTime;
                if (_routineTimer > 0f)
                {
                    string furnName = _activeFurniture != null ? _activeFurniture.name : "Furniture";
                    DebugStatus = $"Using {furnName} ({_routineTimer:F0}s)";
                    return;
                }

                if (!_extendedForAudio)
                {
                    float remainingAudio = FurnitureAnimAPI.GetRemainingAudioTime(_customization);
                    if (remainingAudio > 0.3f)
                    {
                        _extendedForAudio = true;
                        _routineTimer = remainingAudio;
                        string furnName = _activeFurniture != null ? _activeFurniture.name : "Furniture";
                        DebugStatus = $"Finishing song at {furnName} ({_routineTimer:F0}s)";
                        LivingCompanionsPlugin.Log.LogInfo($"[CastleAI] {gameObject.name} продлевает выступление на {_routineTimer:F1}с, чтобы доиграть трек.");
                        return;
                    }
                }

                if (_activeFurniture != null && !CanLeaveFurniture(_activeFurniture))
                {
                    ResetRoutineTimer();
                    return;
                }

                if (_activeFurniture != null)
                {
                    try { _activeFurniture.QuitInteractWithOnlyPoses(_customization); }
                    catch { _customization.interactingObject = null; }
                }

                FurnitureAnimAPI.StopCompanionAnimation(_customization);

                _activeFurniture = null;
                _isUsingFurniture = false;
                _extendedForAudio = false;

                _standUpDelayTimer = 0.3f;
                _routineTimer = Random.Range(1f, 5f);
                DebugStatus = "Standing up...";
                return;
            }

            if (_customization.interactingObject != null || LoveKinematicBridge.IsFurnitureLocked(_customization))
            {
                if (_agent.enabled)
                {
                    if (_agent.isOnNavMesh) _agent.ResetPath();
                    _agent.enabled = false;
                }
                DebugStatus = "Manual Furniture / Pose (AI Paused)";
                return;
            }

            if (!_agent.enabled) _agent.enabled = true;

            if (_agent.isOnNavMesh)
            {
                _agent.nextPosition = transform.position;
            }

            if (!_agent.isOnNavMesh)
            {
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit snapHit, 5.0f, NavMesh.AllAreas))
                    _agent.Warp(snapHit.position);
                else
                {
                    DebugStatus = "Off NavMesh!";
                    return;
                }
            }

            if (_companion.movingToTarget != null || _companion.target != null)
            {
                _targetFurniture = null;
                _stuckTimer = 0f;
                DebugStatus = "Following / Combat";
                return;
            }

            if (_agent.pathPending || _agent.hasPath)
            {
                float realDist = Vector3.Distance(transform.position, _destinationPos);
                string goalName = _targetFurniture != null ? _targetFurniture.name : "Point";
                DebugStatus = $"To {goalName} (Dist:{realDist:F1}m)";

                if (realDist <= 2.4f)
                {
                    _companion.Stop();
                    _stuckTimer = 0f;

                    if (_targetFurniture != null)
                    {
                        if (_targetFurniture.user == null)
                        {
                            _targetFurniture.InteractWithOnlyPoses(_customization);
                            FurnitureAnimAPI.PlayRandomPoseForCompanion(_targetFurniture, _customization);
                            _activeFurniture = _targetFurniture;
                            _isUsingFurniture = true;
                            _extendedForAudio = false;
                        }
                        _targetFurniture = null;
                    }

                    ResetRoutineTimer();
                    return;
                }

                if ((transform.position - _lastCheckPos).sqrMagnitude < 0.03f)
                {
                    _stuckTimer += deltaTime;
                    if (_stuckTimer >= 2f)
                    {
                        _companion.Stop();
                        _targetFurniture = null;
                        _stuckTimer = 0f;
                        _routineTimer = 2f;
                        DebugStatus = "Stuck -> Reset";
                    }
                }
                else
                {
                    _stuckTimer = 0f;
                    _lastCheckPos = transform.position;
                }
                return;
            }

            _routineTimer -= deltaTime;
            if (_routineTimer > 0f)
            {
                DebugStatus = $"Idle (Next:{_routineTimer:F0}s)";
                return;
            }

            if (Random.value < 0.50f && TryWalkToRandomFurniture())
            {
                _stuckTimer = 0f;
                _lastCheckPos = transform.position;
                ResetRoutineTimer();
                return;
            }

            if (TryWanderToRandomPoint())
            {
                _targetFurniture = null;
                _stuckTimer = 0f;
                _lastCheckPos = transform.position;
                ResetRoutineTimer();
            }
            else
            {
                DebugStatus = "No Valid Path!";
                _routineTimer = 4f;
            }
        }

        private void ResetRoutineTimer()
        {
            float min = ModConfig.MinRoutineInterval != null ? ModConfig.MinRoutineInterval.Value : 60f;
            float max = ModConfig.MaxRoutineInterval != null ? ModConfig.MaxRoutineInterval.Value : 180f;
            _routineTimer = Random.Range(Mathf.Min(min, max), Mathf.Max(min, max));
        }

        private bool CanLeaveFurniture(Furniture f)
        {
            if (f.dontRandomPose) return false;
            return true;
        }

        private static void EnsureFurnitureObstacles()
        {
            _furnitureObstaclesInitialized = true;
            int carvedCount = 0;

            foreach (Transform item in Global.code.interactableFurnitures.items)
            {
                if (!item || !item.gameObject.activeInHierarchy) continue;
                if (item.GetComponent<NavMeshObstacle>() != null) continue;

                Collider col = item.GetComponentInChildren<Collider>();
                if (col == null || col.isTrigger) continue;

                Bounds b = col.bounds;
                if (b.size.y < 0.25f || b.size.x > 6f || b.size.z > 6f) continue;

                NavMeshObstacle obs = item.gameObject.AddComponent<NavMeshObstacle>();
                obs.shape = NavMeshObstacleShape.Box;
                obs.center = item.InverseTransformPoint(b.center);
                obs.size = new Vector3(
                    Mathf.Clamp(b.size.x / Mathf.Max(0.1f, item.lossyScale.x), 0.3f, 4f),
                    Mathf.Clamp(b.size.y / Mathf.Max(0.1f, item.lossyScale.y), 0.3f, 3f),
                    Mathf.Clamp(b.size.z / Mathf.Max(0.1f, item.lossyScale.z), 0.3f, 4f)
                );
                obs.carving = true;
                obs.carveOnlyStationary = true;
                carvedCount++;
            }

            if (carvedCount > 0)
            {
                LivingCompanionsPlugin.Log.LogInfo($"[CastleAI] Вырезано препятствий в NavMesh для {carvedCount} предметов мебели.");
            }
        }

        private bool IsPathClearForBody(NavMeshPath path, Furniture allowedTargetFurniture = null)
        {
            if (path == null || path.corners == null || path.corners.Length < 2)
                return false;

            float bodyRadius = 0.22f;
            Vector3 bottomOffset = Vector3.up * 0.48f;
            Vector3 topOffset = Vector3.up * 1.55f;

            for (int i = 0; i < path.corners.Length - 1; i++)
            {
                Vector3 segStart = path.corners[i];
                Vector3 segEnd = path.corners[i + 1];
                Vector3 dir = segEnd - segStart;
                float dist = dir.magnitude;

                if (dist < 0.05f) continue;
                dir /= dist;

                if (Physics.CapsuleCast(
                    segStart + bottomOffset,
                    segStart + topOffset,
                    bodyRadius,
                    dir,
                    out RaycastHit hit,
                    dist,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform.IsChildOf(transform)) continue;
                    if (Player.code != null && hit.transform.IsChildOf(Player.code.transform)) continue;
                    if (hit.transform.GetComponentInParent<Companion>() != null) continue;

                    if (allowedTargetFurniture != null &&
                        hit.transform.IsChildOf(allowedTargetFurniture.transform) &&
                        (dist - hit.distance) <= 1.6f)
                    {
                        continue;
                    }

                    return false;
                }
            }

            return true;
        }

        private bool TryWalkToRandomFurniture()
        {
            if (Global.code == null || Global.code.interactableFurnitures == null) return false;

            List<(Furniture furn, NavMeshPath path, Vector3 destPos)> candidates = new List<(Furniture, NavMeshPath, Vector3)>();

            foreach (Transform item in Global.code.interactableFurnitures.items)
            {
                if (!item || !item.gameObject.activeInHierarchy) continue;

                float directDist = Vector3.Distance(transform.position, item.position);
                if (directDist > 30f || directDist < 2f) continue;

                Furniture f = item.GetComponent<Furniture>();
                if (f != null && f.user == null)
                {
                    bool hasValidPoses = (f.poses != null && f.poses.items.Count > 0) || FurnitureAnimAPI.HasCustomAnimations(f);
                    if (!hasValidPoses) continue;
                    if (item.GetComponent<Mirror>() != null) continue;
                    if (item.GetComponent<LingerieShop>() != null) continue;

                    NavMeshPath path = new NavMeshPath();
                    if (NavMesh.SamplePosition(item.position, out NavMeshHit hit, 2.2f, NavMesh.AllAreas) &&
                        Vector3.Distance(hit.position, item.position) <= 2.3f &&
                        _agent.CalculatePath(hit.position, path) &&
                        path.status == NavMeshPathStatus.PathComplete &&
                        IsPathClearForBody(path, f))
                    {
                        candidates.Add((f, path, hit.position));
                    }
                }
            }

            if (candidates.Count == 0) return false;

            var chosen = candidates[Random.Range(0, candidates.Count)];
            _targetFurniture = chosen.furn;
            _destinationPos = chosen.destPos;

            UnfreezePhysics();
            _agent.nextPosition = transform.position;
            _startWalkPos = transform.position;
            _agent.SetPath(chosen.path);
            return true;
        }

        private bool TryWanderToRandomPoint()
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector2 circle = Random.insideUnitCircle.normalized * Random.Range(8.0f, 28.0f);
                Vector3 candidate = transform.position + new Vector3(circle.x, 0f, circle.y);

                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3.0f, NavMesh.AllAreas))
                    continue;

                NavMeshPath path = new NavMeshPath();
                if (!_agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete)
                    continue;

                if (!IsPathClearForBody(path))
                    continue;

                UnfreezePhysics();
                _agent.nextPosition = transform.position;
                _startWalkPos = transform.position;
                _destinationPos = hit.position;

                return _agent.SetPath(path);
            }

            return false;
        }

        public void UnfreezePhysics()
        {
            if (_isUsingFurniture || (_customization != null && (_customization.interactingObject != null || LoveKinematicBridge.IsFurnitureLocked(_customization))))
                return;

            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.constraints = RigidbodyConstraints.FreezeRotation;
            }

            if (_agent != null)
            {
                _agent.updatePosition = false;
                _agent.updateRotation = false;
                if (_agent.speed < 1.5f) _agent.speed = 3.5f;
                _agent.isStopped = false;
            }
        }

        private void OnDestroy()
        {
            _furnitureObstaclesInitialized = false;
            FollowManager.RemoveCompanion(_companion);
        }
    }
}
