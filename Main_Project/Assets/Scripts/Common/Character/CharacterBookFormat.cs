using BattleK.Scripts.Data.Stat;
using TMPro;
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

        // 책 화면 글자색
        public static readonly Color Ink = new Color32(0x59, 0x2A, 0x16, 0xFF);
        public static readonly Color Ink2 = new Color32(0x75, 0x4B, 0x22, 0xFF);
        public static readonly Color Gray = new Color32(0x5E, 0x50, 0x44, 0xFF);
        public static readonly Color Win = new Color32(0x2E, 0x5E, 0x22, 0xFF);
        public static readonly Color Lose = new Color32(0x7E, 0x20, 0x20, 0xFF);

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

        /// <summary>상태 글자 왼쪽에 아이콘을 붙이고 둘을 함께 가운데로 맞춘다. sprites 순서 = Healthy, Injury, FatalInjury</summary>
        public static void ApplyStatusIcon(Image icon, Sprite[] sprites, TMP_Text label, InjuryStatus status, float gap = 5f)
        {
            if (icon == null || sprites == null || label == null) return;
            int index = (int)status;
            if (index < 0 || index >= sprites.Length || sprites[index] == null) return;

            icon.sprite = sprites[index];
            float iconWidth = icon.rectTransform.sizeDelta.x;
            float shift = (iconWidth + gap) * .5f;
            label.margin = new Vector4(shift, 0f, -shift, 0f);
            float left = shift - label.GetPreferredValues(label.text).x * .5f - gap - iconWidth * .5f;
            icon.rectTransform.anchoredPosition = new Vector2(left, 0f);
        }
    }
}
