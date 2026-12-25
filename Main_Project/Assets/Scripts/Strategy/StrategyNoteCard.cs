using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StrategyBook
{
    /// <summary>
    /// 용병 메모지 한 장. 목록과 확대한 포스트잇이 같은 그림을 쓰므로 글자 배열이 바뀌지 않는다.
    /// </summary>
    public class StrategyNoteCard : MonoBehaviour
    {
        private const float StampTime = .25f;

        [SerializeField] private Image paper;
        [SerializeField] private Sprite paperSprite;
        [SerializeField] private Sprite placedSprite;
        [SerializeField] private RawImage portrait;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text infoText;
        [SerializeField] private TMP_Text starText;
        [SerializeField] private RectTransform stamp;
        [SerializeField] private CanvasGroup stampGroup;
        [SerializeField] private TMP_Text stampText;
        [SerializeField] private Image injury;
        [SerializeField] private Image injuryIcon;
        [Tooltip("부상, 치명상 순서")]
        [SerializeField] private Sprite[] injurySprites;

        private bool placed;
        private float stampAge = StampTime;

        public void Show(StrategyUnit unit, bool isPlaced, bool animate)
        {
            paper.sprite = isPlaced ? placedSprite : paperSprite;
            StrategyUnit.ApplyPortrait(portrait, unit.Portrait);
            nameText.text = unit.ShortName;
            infoText.text = unit.ClassAndLevel;
            starText.text = unit.Stars;
            stampText.text = Loc.Get("formation_stamp");
            ShowInjury(injury, injuryIcon, injurySprites, unit.Injury);

            stamp.gameObject.SetActive(isPlaced);
            if (isPlaced && !placed && animate) stampAge = 0f;
            else if (!isPlaced || !animate) stampAge = StampTime;
            placed = isPlaced;
            ApplyStamp();
        }

        private void Update()
        {
            if (stampAge >= StampTime) return;
            stampAge += Time.unscaledDeltaTime;
            ApplyStamp();
        }

        // 배치한 순간 위에서 쿵 찍힌다
        private void ApplyStamp()
        {
            float t = Mathf.Clamp01(stampAge / StampTime);
            float press = 1f - Mathf.Pow(1f - t, 3f);
            stamp.localScale = Vector3.one * (Mathf.Lerp(1.8f, 1f, press) - .08f * Mathf.Sin(t * Mathf.PI) * t);
            stampGroup.alpha = Mathf.Clamp01(t * 2.5f + (t >= 1f ? 1f : 0f));
        }

        public static void ShowInjury(Image back, Image icon, Sprite[] sprites, int level)
        {
            back.gameObject.SetActive(level > 0);
            if (level <= 0) return;
            back.color = level == 1 ? new Color32(0x6B, 0x4A, 0x2A, 0xFF) : new Color32(0x7E, 0x20, 0x20, 0xFF);
            icon.sprite = sprites[Mathf.Min(level, sprites.Length) - 1];
        }
    }
}
