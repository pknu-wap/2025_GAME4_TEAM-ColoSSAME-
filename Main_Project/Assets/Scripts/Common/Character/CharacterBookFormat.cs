using BattleK.Scripts.Data.Stat;
using UnityEngine;
using UnityEngine.UI;

namespace Colosseum.Character
{
    /// <summary>
    /// 책 화면(치유소 등)에서 같이 쓰는 표기: 등급 별, 부상 상태 표.
    /// </summary>
    public static class CharacterBookFormat
    {
        public const int MaxTier = 5;
        private const string StarColor = "#A0521C";
        private const string DimStarColor = "#A0521C40";

        /// <summary>★ n개 (showEmpty면 남은 칸을 흐린 ★로 채움)</summary>
        public static string Stars(int tier, bool showEmpty = false)
        {
            int filled = Mathf.Clamp(tier, 0, MaxTier);
            string text = $"<color={StarColor}>{new string('★', filled)}</color>";
            if (showEmpty && filled < MaxTier)
                text += $"<color={DimStarColor}>{new string('★', MaxTier - filled)}</color>";
            return text;
        }

        /// <summary>상태 표 그림 교체. sprites 순서 = Healthy, Injury, FatalInjury</summary>
        public static void ApplyStatusTag(Image tag, Sprite[] sprites, InjuryStatus status)
        {
            if (tag == null || sprites == null) return;
            int index = (int)status;
            if (index >= 0 && index < sprites.Length && sprites[index] != null)
                tag.sprite = sprites[index];
        }
    }
}
