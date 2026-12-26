using System;
using System.Collections.Generic;

namespace LivingCompanions.Core
{
    public static class BoneMasks
    {
        /// <summary>
        /// Все разрешённые кости скелета (без служебных костей физики груди/ягодиц и сокетов оружия).
        /// </summary>
        public static readonly HashSet<string> AllBody = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "hip", "pelvis", "spine", "chest", "chestUpper", "neck", "head",
            "clavicle_L", "upperArm_L", "foreArm_L", "hand_L",
            "clavicle_R", "upperArm_R", "foreArm_R", "hand_R",
            "thigh_L", "shin_L", "foot_L", "toe_L",
            "thigh_R", "shin_R", "foot_R", "toe_R",
            "thumb_01_L", "thumb_02_L", "thumb_03_L",
            "index_01_L", "index_02_L", "index_03_L",
            "middle_01_L", "middle_02_L", "middle_03_L",
            "ring_01_L", "ring_02_L", "ring_03_L",
            "pinky_01_L", "pinky_02_L", "pinky_03_L",
            "thumb_01_R", "thumb_02_R", "thumb_03_R",
            "index_01_R", "index_02_R", "index_03_R",
            "middle_01_R", "middle_02_R", "middle_03_R",
            "ring_01_R", "ring_02_R", "ring_03_R",
            "pinky_01_R", "pinky_02_R", "pinky_03_R"
        };

        /// <summary>
        /// Верхняя часть тела (от позвоночника до головы и рук) — для поз носителя на ходу.
        /// </summary>
        public static readonly HashSet<string> UpperBody = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "spine", "chest", "chestUpper", "neck", "head",
            "clavicle_L", "upperArm_L", "foreArm_L", "hand_L",
            "clavicle_R", "upperArm_R", "foreArm_R", "hand_R",
            "thumb_01_L", "thumb_02_L", "thumb_03_L",
            "index_01_L", "index_02_L", "index_03_L",
            "middle_01_L", "middle_02_L", "middle_03_L",
            "ring_01_L", "ring_02_L", "ring_03_L",
            "pinky_01_L", "pinky_02_L", "pinky_03_L",
            "thumb_01_R", "thumb_02_R", "thumb_03_R",
            "index_01_R", "index_02_R", "index_03_R",
            "middle_01_R", "middle_02_R", "middle_03_R",
            "ring_01_R", "ring_02_R", "ring_03_R",
            "pinky_01_R", "pinky_02_R", "pinky_03_R"
        };

        /// <summary>
        /// Только руки и ключицы (с пальцами) — для позы прикрытия на ходу (ENF Cover) и жестов.
        /// </summary>
        public static readonly HashSet<string> ArmsOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "clavicle_L", "upperArm_L", "foreArm_L", "hand_L",
            "clavicle_R", "upperArm_R", "foreArm_R", "hand_R",
            "thumb_01_L", "thumb_02_L", "thumb_03_L",
            "index_01_L", "index_02_L", "index_03_L",
            "middle_01_L", "middle_02_L", "middle_03_L",
            "ring_01_L", "ring_02_L", "ring_03_L",
            "pinky_01_L", "pinky_02_L", "pinky_03_L",
            "thumb_01_R", "thumb_02_R", "thumb_03_R",
            "index_01_R", "index_02_R", "index_03_R",
            "middle_01_R", "middle_02_R", "middle_03_R",
            "ring_01_R", "ring_02_R", "ring_03_R",
            "pinky_01_R", "pinky_02_R", "pinky_03_R"
        };

        /// <summary>
        /// Только торс, шея и голова (без рук и ног).
        /// </summary>
        public static readonly HashSet<string> SpineAndNeck = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "spine", "chest", "chestUpper", "neck", "head"
        };

        /// <summary>
        /// Нижняя часть тела (таз и ноги) — для стоячих поз прикрытия, когда персонаж остановился.
        /// </summary>
        public static readonly HashSet<string> LowerBody = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "hip", "pelvis",
            "thigh_L", "shin_L", "foot_L", "toe_L",
            "thigh_R", "shin_R", "foot_R", "toe_R"
        };

        /// <summary>
        /// Проверяем, что имя кости не относится к физическим костям груди/ягодиц или сокетам оружия.
        /// </summary>
        public static bool IsSafeAnimatedBone(string boneName)
        {
            if (string.IsNullOrEmpty(boneName)) return false;

            string lower = boneName.ToLowerInvariant();
            if (lower.Contains("breast") || lower.Contains("boob") ||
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
