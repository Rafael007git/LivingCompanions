using System;
using System.Collections.Generic;

namespace LivingCompanions.Core
{
    public static class BoneMasks
    {
        /// <summary>
        /// Все разрешённые кости скелета SWPT (строго по иерархии Daz Genesis 8 из DioramaConstants).
        /// </summary>
        public static readonly HashSet<string> AllBody = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "hip", "pelvis",
            "lThighBend", "lThighTwist", "lShin", "lFoot", "lToe",
            "rThighBend", "rThighTwist", "rShin", "rFoot", "rToe",
            "abdomenLower", "abdomenUpper", "chestLower", "chestUpper",
            "neckLower", "neckUpper", "head",
            "lCollar", "lShldrBend", "lShldrTwist", "lForearmBend", "lForearmTwist", "lHand",
            "rCollar", "rShldrBend", "rShldrTwist", "rForearmBend", "rForearmTwist", "rHand",
            "lThumb1", "lThumb2", "lThumb3",
            "lIndex1", "lIndex2", "lIndex3",
            "lMid1", "lMid2", "lMid3",
            "lRing1", "lRing2", "lRing3",
            "lPinky1", "lPinky2", "lPinky3",
            "rThumb1", "rThumb2", "rThumb3",
            "rIndex1", "rIndex2", "rIndex3",
            "rMid1", "rMid2", "rMid3",
            "rRing1", "rRing2", "rRing3",
            "rPinky1", "rPinky2", "rPinky3"
        };

        /// <summary>
        /// Верхняя часть тела (от живота до головы и рук)
        /// </summary>
        public static readonly HashSet<string> UpperBody = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "abdomenLower", "abdomenUpper", "chestLower", "chestUpper",
            "neckLower", "neckUpper", "head",
            "lCollar", "lShldrBend", "lShldrTwist", "lForearmBend", "lForearmTwist", "lHand",
            "rCollar", "rShldrBend", "rShldrTwist", "rForearmBend", "rForearmTwist", "rHand",
            "lThumb1", "lThumb2", "lThumb3",
            "lIndex1", "lIndex2", "lIndex3",
            "lMid1", "lMid2", "lMid3",
            "lRing1", "lRing2", "lRing3",
            "lPinky1", "lPinky2", "lPinky3",
            "rThumb1", "rThumb2", "rThumb3",
            "rIndex1", "rIndex2", "rIndex3",
            "rMid1", "rMid2", "rMid3",
            "rRing1", "rRing2", "rRing3",
            "rPinky1", "rPinky2", "rPinky3"
        };

        /// <summary>
        /// Верхняя часть тела (от живота до головы и рук) — для поз носителя на ходу, выборочно пропускающая часть костей позвоночника
        /// </summary>
        public static readonly HashSet<string> CarrierUpperBody = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "abdomenLower",
            // "abdomenUpper", "chestLower", "chestUpper",
            "neckLower", "neckUpper", "head",
            "lCollar", "lShldrBend", "lShldrTwist", "lForearmBend", "lForearmTwist", "lHand",
            "rCollar", "rShldrBend", "rShldrTwist", "rForearmBend", "rForearmTwist", "rHand",
            "lThumb1", "lThumb2", "lThumb3",
            "lIndex1", "lIndex2", "lIndex3",
            "lMid1", "lMid2", "lMid3",
            "lRing1", "lRing2", "lRing3",
            "lPinky1", "lPinky2", "lPinky3",
            "rThumb1", "rThumb2", "rThumb3",
            "rIndex1", "rIndex2", "rIndex3",
            "rMid1", "rMid2", "rMid3",
            "rRing1", "rRing2", "rRing3",
            "rPinky1", "rPinky2", "rPinky3"
        };

        /// <summary>
        /// Только руки и ключицы (с пальцами) — для позы прикрытия на ходу (ENF Cover) и жестов.
        /// </summary>
        public static readonly HashSet<string> ArmsOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "lCollar", "lShldrBend", "lShldrTwist", "lForearmBend", "lForearmTwist", "lHand",
            "rCollar", "rShldrBend", "rShldrTwist", "rForearmBend", "rForearmTwist", "rHand",
            "lThumb1", "lThumb2", "lThumb3",
            "lIndex1", "lIndex2", "lIndex3",
            "lMid1", "lMid2", "lMid3",
            "lRing1", "lRing2", "lRing3",
            "lPinky1", "lPinky2", "lPinky3",
            "rThumb1", "rThumb2", "rThumb3",
            "rIndex1", "rIndex2", "rIndex3",
            "rMid1", "rMid2", "rMid3",
            "rRing1", "rRing2", "rRing3",
            "rPinky1", "rPinky2", "rPinky3"
        };

        /// <summary>
        /// Все кости тела, кроме рук и ключиц (торс, голова, таз, ноги) — для стоячей части позы прикрытия.
        /// </summary>
        public static readonly HashSet<string> NonArmBody = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "hip", "pelvis",
            "abdomenLower", "abdomenUpper", "chestLower", "chestUpper",
            "neckLower", "neckUpper", "head",
            "lThighBend", "lThighTwist", "lShin", "lFoot", "lToe",
            "rThighBend", "rThighTwist", "rShin", "rFoot", "rToe"
        };

        /// <summary>
        /// Только торс, шея и голова (без рук и ног).
        /// </summary>
        public static readonly HashSet<string> SpineAndNeck = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "abdomenLower", "abdomenUpper", "chestLower", "chestUpper",
            "neckLower", "neckUpper", "head"
        };

        /// <summary>
        /// Нижняя часть тела (таз и ноги).
        /// </summary>
        public static readonly HashSet<string> LowerBody = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "hip", "pelvis",
            "lThighBend", "lThighTwist", "lShin", "lFoot", "lToe",
            "rThighBend", "rThighTwist", "rShin", "rFoot", "rToe"
        };

        /// <summary>
        /// Проверяем, что имя кости не относится к физическим костям груди/ягодиц или сокетам оружия.
        /// </summary>
        public static bool IsSafeAnimatedBone(string boneName)
        {
            if (string.IsNullOrEmpty(boneName)) return false;

            string lower = boneName.ToLowerInvariant();
            if (lower.Contains("breast") || lower.Contains("boob") || lower.Contains("pectoral") ||
                lower.Contains("butt") || lower.Contains("glute") ||
                lower.Contains("weapon") || lower.Contains("socket") ||
                lower.Contains("jiggle"))
            {
                return false;
            }

            return true;
        }
    }
}
