using FurnitureAnimationsMod;
using LivingCompanions.Core;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace LivingCompanions.CastleLife
{
    public class PoseFrame
    {
        public float Time;
        public readonly Dictionary<string, Quaternion> BoneRotations = new Dictionary<string, Quaternion>(StringComparer.OrdinalIgnoreCase);
        public Vector3 HipLocalPosition;
        public bool HasHipPosition;
        public readonly Dictionary<int, float> MorphWeights = new Dictionary<int, float>();
    }

    public class UnifiedPoseData
    {
        public string Name;
        public bool IsLooping = true;
        public float Duration;
        public readonly List<PoseFrame> Frames = new List<PoseFrame>();

        public PoseFrame FirstFrame => Frames.Count > 0 ? Frames[0] : null;
    }

    public class PoseLayerState
    {
        public string LayerId;
        public int Priority;
        public UnifiedPoseData Pose;
        public HashSet<string> BoneMask;
        public bool ApplyHipPosition;

        public float CurrentWeight;
        public float TargetWeight;
        public float BlendSpeed = 6.0f;

        public float PlaybackTime;
        public bool IsOneShot;
        public float HoldRemaining;
        public bool IsStopping;
    }

    [DefaultExecutionOrder(10000)]
    public class CompanionPoseOverlay : MonoBehaviour
    {
        private static readonly Dictionary<string, UnifiedPoseData> _poseCache =
            new Dictionary<string, UnifiedPoseData>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, List<string>> _prefixCache =
            new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        private Dictionary<string, Transform> _boneMap;
        private readonly List<PoseLayerState> _layers = new List<PoseLayerState>();
        private CharacterCustomization _ownerCc;
        private bool _isKinematicTrackingActive;

        private void SyncKinematicTrackingState()
        {
            bool shouldTrack = _layers.Count > 0;
            if (shouldTrack == _isKinematicTrackingActive) return;

            if (_ownerCc == null)
            {
                _ownerCc = GetComponent<CharacterCustomization>();
            }

            if (_ownerCc != null)
            {
                FurnitureAnimAPI.SetKinematicTracking(_ownerCc, shouldTrack);
                _isKinematicTrackingActive = shouldTrack;
            }
        }

        private void OnDestroy()
        {
            if (_isKinematicTrackingActive && _ownerCc != null)
            {
                FurnitureAnimAPI.SetKinematicTracking(_ownerCc, false);
                _isKinematicTrackingActive = false;
            }
        }

        public bool HasActiveLayers => _layers.Count > 0;

        private void Awake()
        {
            BuildBoneMap();
        }

        public void BuildBoneMap()
        {
            if (_boneMap != null && _boneMap.Count > 0) return;

            _boneMap = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);

            var cc = GetComponent<CharacterCustomization>();
            if (cc != null && cc.bonesNeedSave != null)
            {
                for (int i = 0; i < cc.bonesNeedSave.Count; i++)
                {
                    Transform t = cc.bonesNeedSave[i];
                    if (t != null && !_boneMap.ContainsKey(t.name))
                    {
                        _boneMap.Add(t.name, t);
                    }
                }
            }

            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t != null && !_boneMap.ContainsKey(t.name))
                {
                    _boneMap.Add(t.name, t);
                }
            }
        }

        public Dictionary<string, Transform> GetBoneMap()
        {
            BuildBoneMap();
            return _boneMap;
        }

        /// <summary>
        /// Запускает или обновляет постоянный слой позы (например, "carry_carrier", "carry_target", "enf_cover").
        /// </summary>
        public PoseLayerState SetPoseLayer(
            string layerId,
            UnifiedPoseData pose,
            HashSet<string> boneMask = null,
            int priority = 10,
            float targetWeight = 1.0f,
            float blendSpeed = 6.0f,
            bool applyHipPosition = false)
        {
            if (pose == null) return null;
            BuildBoneMap();

            PoseLayerState layer = FindLayer(layerId);
            if (layer == null)
            {
                layer = new PoseLayerState
                {
                    LayerId = layerId,
                    Priority = priority,
                    Pose = pose,
                    BoneMask = boneMask,
                    ApplyHipPosition = applyHipPosition,
                    CurrentWeight = 0f,
                    TargetWeight = targetWeight,
                    BlendSpeed = blendSpeed,
                    PlaybackTime = 0f,
                    IsOneShot = false,
                    IsStopping = false
                };
                _layers.Add(layer);
                SortLayers();
                SyncKinematicTrackingState();
            }
            else
            {
                if (layer.Pose != pose)
                {
                    layer.Pose = pose;
                    layer.PlaybackTime = 0f;
                }
                layer.Priority = priority;
                layer.BoneMask = boneMask;
                layer.ApplyHipPosition = applyHipPosition;
                layer.TargetWeight = targetWeight;
                layer.BlendSpeed = blendSpeed;
                layer.IsOneShot = false;
                layer.IsStopping = false;
            }

            return layer;
        }

        /// <summary>
        /// Проигрывает разовый жест (например, реакцию на шлепок/ласку) с плавным входом, удержанием и затуханием.
        /// </summary>
        public void PlayOneShotGesture(
            string layerId,
            UnifiedPoseData pose,
            HashSet<string> boneMask = null,
            int priority = 20,
            float holdDuration = 1.2f,
            float blendSpeed = 6.0f)
        {
            if (pose == null) return;
            BuildBoneMap();

            PoseLayerState layer = SetPoseLayer(layerId, pose, boneMask, priority, 1.0f, blendSpeed, applyHipPosition: false);
            if (layer != null)
            {
                layer.IsOneShot = true;
                layer.HoldRemaining = Mathf.Max(0.05f, holdDuration);
                layer.IsStopping = false;
            }
        }

        /// <summary>
        /// Запускает случайную позу/жест по префиксу имени файла (например, "slap_react_").
        /// </summary>
        public void PlayRandomGestureByPrefix(
            string layerId,
            string prefix,
            HashSet<string> boneMask = null,
            int priority = 20,
            float holdDuration = 1.2f,
            float blendSpeed = 6.0f)
        {
            List<string> matches = GetPoseNamesByPrefix(prefix);
            if (matches == null || matches.Count == 0) return;

            string chosen = matches[UnityEngine.Random.Range(0, matches.Count)];
            UnifiedPoseData pose = LoadPose(chosen);
            if (pose != null)
            {
                PlayOneShotGesture(layerId, pose, boneMask, priority, holdDuration, blendSpeed);
            }
        }

        /// <summary>
        /// Плавно убирает слой позы.
        /// </summary>
        public void StopLayer(string layerId, float fadeOutSpeed = 6.0f, bool immediate = false)
        {
            PoseLayerState layer = FindLayer(layerId);
            if (layer == null) return;

            if (immediate)
            {
                _layers.Remove(layer);
                SyncKinematicTrackingState();
                return;
            }

            layer.TargetWeight = 0f;
            layer.BlendSpeed = fadeOutSpeed;
            layer.IsStopping = true;
        }

        public PoseLayerState FindLayer(string layerId)
        {
            for (int i = 0; i < _layers.Count; i++)
            {
                if (string.Equals(_layers[i].LayerId, layerId, StringComparison.OrdinalIgnoreCase))
                    return _layers[i];
            }
            return null;
        }

        private void SortLayers()
        {
            _layers.Sort((a, b) => a.Priority.CompareTo(b.Priority));
        }

        private void LateUpdate()
        {
            if (_layers.Count == 0 || _boneMap == null)
                return;

            float dt = Time.deltaTime;

            for (int i = _layers.Count - 1; i >= 0; i--)
            {
                PoseLayerState layer = _layers[i];

                if (layer.IsOneShot && !layer.IsStopping)
                {
                    if (layer.CurrentWeight >= 0.98f)
                    {
                        layer.HoldRemaining -= dt;
                        if (layer.HoldRemaining <= 0f)
                        {
                            layer.TargetWeight = 0f;
                            layer.IsStopping = true;
                        }
                    }
                }

                layer.CurrentWeight = Mathf.MoveTowards(layer.CurrentWeight, layer.TargetWeight, layer.BlendSpeed * dt);

                if (layer.IsStopping && layer.CurrentWeight <= 0.001f)
                {
                    _layers.RemoveAt(i);
                    SyncKinematicTrackingState();
                    continue;
                }

                if (layer.CurrentWeight <= 0.001f || layer.Pose == null || layer.Pose.Frames.Count == 0)
                    continue;

                ApplyLayer(layer, dt);
            }
        }

        private void ApplyLayer(PoseLayerState layer, float dt)
        {
            UnifiedPoseData pose = layer.Pose;

            if (pose.Frames.Count == 1 || pose.Duration <= 0.001f)
            {
                PoseFrame frame = pose.Frames[0];
                ApplyFrameRotations(frame, layer.BoneMask, layer.CurrentWeight, layer.ApplyHipPosition);
                return;
            }

            // Покадровая анимация с интерполяцией
            layer.PlaybackTime += dt;
            if (pose.IsLooping)
            {
                layer.PlaybackTime %= pose.Duration;
            }
            else if (layer.PlaybackTime > pose.Duration)
            {
                layer.PlaybackTime = pose.Duration;
            }

            FindFramesForTime(pose, layer.PlaybackTime, out PoseFrame f0, out PoseFrame f1, out float t);

            foreach (var kvp in f0.BoneRotations)
            {
                string boneName = kvp.Key;
                if (layer.BoneMask != null && !layer.BoneMask.Contains(boneName))
                    continue;

                if (!_boneMap.TryGetValue(boneName, out Transform bone) || bone == null)
                    continue;

                Quaternion targetRot = kvp.Value;
                if (f1 != null && f1 != f0 && f1.BoneRotations.TryGetValue(boneName, out Quaternion nextRot))
                {
                    targetRot = Quaternion.Slerp(targetRot, nextRot, t);
                }

                if (layer.CurrentWeight >= 0.999f)
                    bone.localRotation = targetRot;
                else
                    bone.localRotation = Quaternion.Slerp(bone.localRotation, targetRot, layer.CurrentWeight);
            }

            if (layer.ApplyHipPosition && f0.HasHipPosition && _boneMap.TryGetValue("hip", out Transform hipBone) && hipBone != null)
            {
                Vector3 targetPos = f0.HipLocalPosition;
                if (f1 != null && f1 != f0 && f1.HasHipPosition)
                {
                    targetPos = Vector3.Lerp(targetPos, f1.HipLocalPosition, t);
                }
                hipBone.localPosition = Vector3.Lerp(hipBone.localPosition, targetPos, layer.CurrentWeight);
            }
        }

        private void ApplyFrameRotations(PoseFrame frame, HashSet<string> boneMask, float weight, bool applyHip)
        {
            foreach (var kvp in frame.BoneRotations)
            {
                string boneName = kvp.Key;
                if (boneMask != null && !boneMask.Contains(boneName))
                    continue;

                if (_boneMap.TryGetValue(boneName, out Transform bone) && bone != null)
                {
                    if (weight >= 0.999f)
                        bone.localRotation = kvp.Value;
                    else
                        bone.localRotation = Quaternion.Slerp(bone.localRotation, kvp.Value, weight);
                }
            }

            if (applyHip && frame.HasHipPosition && _boneMap.TryGetValue("hip", out Transform hipBone) && hipBone != null)
            {
                hipBone.localPosition = Vector3.Lerp(hipBone.localPosition, frame.HipLocalPosition, weight);
            }
        }

        private static void FindFramesForTime(UnifiedPoseData pose, float time, out PoseFrame f0, out PoseFrame f1, out float lerpT)
        {
            f0 = pose.Frames[0];
            f1 = f0;
            lerpT = 0f;

            for (int i = 0; i < pose.Frames.Count - 1; i++)
            {
                if (time >= pose.Frames[i].Time && time <= pose.Frames[i + 1].Time)
                {
                    f0 = pose.Frames[i];
                    f1 = pose.Frames[i + 1];
                    float span = f1.Time - f0.Time;
                    lerpT = span > 0.0001f ? (time - f0.Time) / span : 0f;
                    return;
                }
            }

            f0 = pose.Frames[pose.Frames.Count - 1];
            f1 = pose.IsLooping ? pose.Frames[0] : f0;
            lerpT = 0f;
        }

        // =========================================================================
        // ЕДИНЫЙ ЗАГРУЗЧИК ПОЗ (.json и .bytes)
        // =========================================================================

        public static void ClearCache()
        {
            _poseCache.Clear();
            _prefixCache.Clear();
        }

        public static List<string> GetPoseNamesByPrefix(string prefix)
        {
            if (string.IsNullOrWhiteSpace(prefix)) return null;

            if (_prefixCache.TryGetValue(prefix, out List<string> cached))
                return cached;

            var list = new List<string>();
            string posesFolder = Path.Combine(LivingCompanionsPlugin.ModDirectory, "poses");
            if (Directory.Exists(posesFolder))
            {
                string[] files = Directory.GetFiles(posesFolder, "*.*", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    string ext = Path.GetExtension(files[i]);
                    if (!ext.Equals(".json", StringComparison.OrdinalIgnoreCase) &&
                        !ext.Equals(".bytes", StringComparison.OrdinalIgnoreCase) &&
                        !ext.Equals(".pose", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string noExt = Path.GetFileNameWithoutExtension(files[i]);
                    if (noExt.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !list.Contains(noExt))
                    {
                        list.Add(noExt);
                    }
                }
            }

            _prefixCache[prefix] = list;
            return list;
        }

        public static UnifiedPoseData LoadPose(string poseNameOrPath)
        {
            if (string.IsNullOrWhiteSpace(poseNameOrPath)) return null;

            string cleanKey = Path.GetFileNameWithoutExtension(poseNameOrPath);
            if (_poseCache.TryGetValue(cleanKey, out UnifiedPoseData cached))
                return cached;

            string resolvedPath = ResolvePoseFilePath(poseNameOrPath);
            if (string.IsNullOrEmpty(resolvedPath))
            {
                LivingCompanionsPlugin.Log?.LogWarning($"[CompanionPoseOverlay] Pose file not found: '{poseNameOrPath}'");
                _poseCache[cleanKey] = null;
                return null;
            }

            UnifiedPoseData parsed = null;
            string ext = Path.GetExtension(resolvedPath);

            try
            {
                if (ext.Equals(".json", StringComparison.OrdinalIgnoreCase))
                {
                    parsed = ParseJsonPose(cleanKey, File.ReadAllText(resolvedPath));
                }
                else
                {
                    parsed = ParseEs2BytesPose(cleanKey, resolvedPath);
                }
            }
            catch (Exception ex)
            {
                LivingCompanionsPlugin.Log?.LogError($"[CompanionPoseOverlay] Failed to load pose '{resolvedPath}': {ex.Message}");
            }

            if (parsed != null && parsed.Frames.Count > 0)
            {
                LivingCompanionsPlugin.Log?.LogInfo($"[CompanionPoseOverlay] Loaded pose '{cleanKey}' (frames: {parsed.Frames.Count}, duration: {parsed.Duration:F2}s)");
            }

            _poseCache[cleanKey] = parsed;
            return parsed;
        }

        private static string ResolvePoseFilePath(string poseNameOrPath)
        {
            if (File.Exists(poseNameOrPath))
                return poseNameOrPath;

            string posesFolder = Path.Combine(LivingCompanionsPlugin.ModDirectory, "poses");
            if (!Directory.Exists(posesFolder))
                return null;

            string cleanName = Path.GetFileNameWithoutExtension(poseNameOrPath);
            string[] directCandidates =
            {
                Path.Combine(posesFolder, poseNameOrPath),
                Path.Combine(posesFolder, cleanName + ".json"),
                Path.Combine(posesFolder, cleanName + ".bytes"),
                Path.Combine(posesFolder, cleanName + ".pose")
            };

            for (int i = 0; i < directCandidates.Length; i++)
            {
                if (File.Exists(directCandidates[i]))
                    return directCandidates[i];
            }

            // Поиск в подпапках (например, poses\carry, poses\cover, poses\gestures)
            string[] allFiles = Directory.GetFiles(posesFolder, "*.*", SearchOption.AllDirectories);
            for (int i = 0; i < allFiles.Length; i++)
            {
                string fName = Path.GetFileNameWithoutExtension(allFiles[i]);
                if (fName.Equals(cleanName, StringComparison.OrdinalIgnoreCase))
                {
                    return allFiles[i];
                }
            }

            return null;
        }

        private class JsonKeyframeDto
        {
            public float time;
            public float Time;
            public Dictionary<string, object> bones;
            public Dictionary<string, object> Bones;
        }

        private class JsonAnimContainerDto
        {
            public bool? loop;
            public bool? isLooping;
            public List<JsonKeyframeDto> keyframes;
            public List<JsonKeyframeDto> Keyframes;
            public List<JsonKeyframeDto> frames;
            public List<JsonKeyframeDto> Frames;
            public Dictionary<string, object> bones;
            public Dictionary<string, object> Bones;
        }

        private static UnifiedPoseData ParseJsonPose(string name, string json)
        {
            var data = new UnifiedPoseData { Name = name };

            // Пробуем разобрать как структурированный JSON (с keyframes или вложенным объектом bones)
            JsonAnimContainerDto container = null;
            try
            {
                container = JsonConvert.DeserializeObject<JsonAnimContainerDto>(json);
            }
            catch
            {
                // Игнорируем — ниже разберём как плоский словарь костей
            }

            if (container != null)
            {
                List<JsonKeyframeDto> kfList = container.keyframes ?? container.Keyframes ?? container.frames ?? container.Frames;
                if (kfList != null && kfList.Count > 0)
                {
                    if (container.loop.HasValue) data.IsLooping = container.loop.Value;
                    else if (container.isLooping.HasValue) data.IsLooping = container.isLooping.Value;

                    for (int i = 0; i < kfList.Count; i++)
                    {
                        JsonKeyframeDto kf = kfList[i];
                        if (kf == null) continue;

                        float t = kf.time > 0f ? kf.time : kf.Time;
                        var dict = kf.bones ?? kf.Bones;
                        PoseFrame frame = ParseBoneDictionary(dict, t);
                        if (frame != null && frame.BoneRotations.Count > 0)
                        {
                            data.Frames.Add(frame);
                        }
                    }

                    data.Frames.Sort((a, b) => a.Time.CompareTo(b.Time));
                    if (data.Frames.Count > 0)
                    {
                        data.Duration = data.Frames[data.Frames.Count - 1].Time;
                    }
                    return data;
                }

                var nestedBones = container.bones ?? container.Bones;
                if (nestedBones != null && nestedBones.Count > 0)
                {
                    PoseFrame nestedFrame = ParseBoneDictionary(nestedBones, 0f);
                    if (nestedFrame != null && nestedFrame.BoneRotations.Count > 0)
                    {
                        data.Frames.Add(nestedFrame);
                        data.Duration = 0f;
                        return data;
                    }
                }
            }

            // Вариант 2: Плоский словарь костей в корне JSON ("upperArm_L": "0.1, 0.2, 0.3, 0.9")
            var flatDict = JsonConvert.DeserializeObject<Dictionary<string, object>>(json);
            PoseFrame singleFrame = ParseBoneDictionary(flatDict, 0f);
            if (singleFrame != null && singleFrame.BoneRotations.Count > 0)
            {
                data.Frames.Add(singleFrame);
                data.Duration = 0f;
                return data;
            }

            return null;
        }

        private static PoseFrame ParseBoneDictionary(Dictionary<string, object> dictObj, float time)
        {
            if (dictObj == null) return null;

            var frame = new PoseFrame { Time = time };

            foreach (var kvp in dictObj)
            {
                string key = kvp.Key;
                if (key.Equals("time", StringComparison.OrdinalIgnoreCase) ||
                    key.Equals("loop", StringComparison.OrdinalIgnoreCase) ||
                    key.Equals("isLooping", StringComparison.OrdinalIgnoreCase))
                    continue;

                string valStr = kvp.Value?.ToString();
                if (string.IsNullOrWhiteSpace(valStr)) continue;

                // Морфы лица/тела ("Morph_74": "25.0")
                if (key.StartsWith("Morph_", StringComparison.OrdinalIgnoreCase))
                {
                    if (int.TryParse(key.Substring(6), out int morphIdx) &&
                        float.TryParse(valStr.Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture, out float weight))
                    {
                        frame.MorphWeights[morphIdx] = weight;
                    }
                    continue;
                }

                // Срезаем суффикс индекса кости (например, "upperArm_L_12" -> "upperArm_L")
                string boneName = key;
                int lastUnderscore = key.LastIndexOf('_');
                if (lastUnderscore > 0 && int.TryParse(key.Substring(lastUnderscore + 1), out _))
                {
                    boneName = key.Substring(0, lastUnderscore);
                }

                if (!BoneMasks.IsSafeAnimatedBone(boneName))
                    continue;

                if (TryParseBoneTransform(valStr, out Vector3 pos, out Quaternion rot, out bool hasPos))
                {
                    frame.BoneRotations[boneName] = rot;
                    if (boneName.Equals("hip", StringComparison.OrdinalIgnoreCase) && hasPos)
                    {
                        frame.HipLocalPosition = pos;
                        frame.HasHipPosition = true;
                    }
                }
            }

            return frame;
        }

        private static bool TryParseBoneTransform(string raw, out Vector3 pos, out Quaternion rot, out bool hasPos)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            hasPos = false;

            string cleaned = raw.Trim().Trim('[', ']', '"');
            string[] parts = cleaned.Split(',');
            if (parts.Length < 4) return false;

            float[] nums = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out nums[i]))
                    return false;
            }

            if (nums.Length >= 7)
            {
                pos = new Vector3(nums[0], nums[1], nums[2]);
                rot = new Quaternion(nums[3], nums[4], nums[5], nums[6]);
                hasPos = true;
                return true;
            }

            rot = new Quaternion(nums[0], nums[1], nums[2], nums[3]);
            return true;
        }

        private static UnifiedPoseData ParseEs2BytesPose(string name, string filePath)
        {
            var frame = new PoseFrame { Time = 0f };

            foreach (string bone in BoneMasks.AllBody)
            {
                string tagPath = filePath + "?tag=rotation" + bone;
                if (global::ES2.Exists(tagPath))
                {
                    frame.BoneRotations[bone] = global::ES2.Load<Quaternion>(tagPath);
                }
            }

            string hipPosTag = filePath + "?tag=poship";
            if (global::ES2.Exists(hipPosTag))
            {
                frame.HipLocalPosition = global::ES2.Load<Vector3>(hipPosTag);
                frame.HasHipPosition = true;
            }

            if (frame.BoneRotations.Count == 0)
                return null;

            var data = new UnifiedPoseData
            {
                Name = name,
                IsLooping = true,
                Duration = 0f
            };
            data.Frames.Add(frame);
            return data;
        }
    }
}
