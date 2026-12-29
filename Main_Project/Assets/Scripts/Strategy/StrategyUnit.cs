using BattleK.Scripts.Data.Stat;
using UnityEngine;
using UnityEngine.UI;

namespace StrategyBook
{
    /// <summary>전략 화면에 보여 줄 용병 한 명 (내 용병, 상대 용병 공용)</summary>
    public class StrategyUnit
    {
        public string Id;
        public string FullName;
        public string ShortName;
        public string ClassName;
        public int ClassId;
        public int Tier;
        public int Level;
        public int Injury;
        public Unit Unit;
        public CharacterData Data;
        public Sprite Portrait;

        public string ClassAndLevel => $"{ClassName} Lv.{Level}";
        public string Stars => new string('★', Mathf.Clamp(Tier, 0, 5));

        // 원본 그림(16:9)에서 캐릭터 몸통만 정사각형으로 보여 주는 범위
        private static readonly Rect BodyCrop = new Rect(.21f, .026f, .5f, .889f);

        public static void ApplyPortrait(RawImage image, Sprite sprite)
        {
            image.enabled = sprite != null;
            if (sprite == null) return;

            // 임포트할 때 빈 테두리가 잘린 그림이므로 원본 크기로 되돌려 계산한다
            var r = new Rect(sprite.textureRect.position - sprite.textureRectOffset, sprite.rect.size);
            Texture t = sprite.texture;
            image.texture = t;
            image.uvRect = new Rect(
                (r.x + BodyCrop.x * r.width) / t.width,
                (r.y + BodyCrop.y * r.height) / t.height,
                BodyCrop.width * r.width / t.width,
                BodyCrop.height * r.height / t.height);
        }

        /// <summary>좁은 칸에 쓰는 이름: 신병은 가문 이름(앞)을, 나머지는 성(뒤)을 뺀다.</summary>
        public static string Shorten(string id, string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return fullName;
            string[] words = fullName.Split(' ');
            if (words.Length < 2) return fullName;
            if (id == null || !id.Contains("_Recruit_"))
                return string.Join(" ", words, 0, words.Length - 1);

            int skip = words.Length > 2 && words[1] == "Recruit" ? 2 : 1;
            return string.Join(" ", words, skip, words.Length - skip);
        }
    }
}
