using StrategyBook;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BattleScreen
{
    /// <summary>전투 화면 공통 색과 얼굴 표시.</summary>
    public static class BattleStyle
    {
        public static readonly Color Gold = Hex("FFD98A");
        public static readonly Color Ink = Hex("592A16");
        public static readonly Color Ink2 = Hex("754B22");
        public static readonly Color Ally = Hex("7FC4B8");
        public static readonly Color Foe = Hex("E08A68");
        public static readonly Color Low = Hex("FF4B38");
        public static readonly Color AllyDeep = Hex("4F9C8F");
        public static readonly Color FoeDeep = Hex("CF6A48");
        public static readonly Color LowDeep = Hex("E03A28");
        public static readonly Color DownText = Hex("8C2318");
        public static readonly Color AliveText = Hex("2E5E22");
        public static readonly Color SkillFill = Hex("B08A52");

        private static readonly Color PoisonChip = Hex("6A3A8A");
        private static readonly Color BurnChip = Hex("A83A16");
        private static readonly Color FaceDown = new Color(.42f, .4f, .39f, 1f);

        public static Color Side(bool ally) => ally ? Ally : Foe;
        public static Color SideDeep(bool ally) => ally ? AllyDeep : FoeDeep;

        /// <summary>아군은 오른쪽, 적군은 왼쪽을 보게 하고 쓰러지면 어둡게 한다.</summary>
        public static void ShowFace(RawImage image, BattleUnit unit, bool down)
        {
            StrategyUnit.ApplyPortrait(image, unit.Portrait);
            image.color = down ? FaceDown : Color.white;
            image.transform.localScale = new Vector3(unit.IsAlly ? -1f : 1f, 1f, 1f);
        }

        /// <summary>독·화상 이름표. status는 BattleUnit.Status.</summary>
        public static void ShowStatus(GameObject chip, TMP_Text text, int status)
        {
            chip.SetActive(status != 0);
            if (status == 0) return;
            text.text = status == 1 ? Loc.Get("battle_poison")
                : status == 2 ? Loc.Get("battle_burn")
                : Loc.Get("battle_poison") + " · " + Loc.Get("battle_burn");
            chip.GetComponent<Image>().color = status == 2 ? BurnChip : PoisonChip;
            var rect = (RectTransform)chip.transform;
            rect.sizeDelta = new Vector2(text.preferredWidth + 18f, rect.sizeDelta.y);
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color color);
            return color;
        }
    }
}
