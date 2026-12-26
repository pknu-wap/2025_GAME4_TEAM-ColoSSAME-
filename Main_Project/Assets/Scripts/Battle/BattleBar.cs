using UnityEngine;
using UnityEngine.UI;

namespace BattleScreen
{
    /// <summary>체력·스킬 막대. 체력이 줄면 줄어든 만큼 밝은 자국이 남았다가 따라온다.</summary>
    public class BattleBar : MonoBehaviour
    {
        private const float TrailDelay = .35f;
        private const float TrailSpeed = .9f;

        [SerializeField] private RectTransform fill;
        [SerializeField] private Image fillImage;
        [SerializeField] private RectTransform trail;

        private float ratio = -1f;
        private float trailRatio;
        private float wait;

        public void Set(float value, Color color)
        {
            value = Mathf.Clamp01(value);
            fillImage.color = color;
            if (Mathf.Approximately(value, ratio)) return;

            if (ratio < 0f || value > trailRatio) trailRatio = value;
            else if (value < ratio) wait = TrailDelay;
            ratio = value;
            Stretch(fill, ratio);
            if (trail != null) Stretch(trail, trailRatio);
        }

        private void Update()
        {
            if (trail == null || trailRatio <= ratio) return;
            if (wait > 0f)
            {
                wait -= Time.deltaTime;
                return;
            }
            trailRatio = Mathf.MoveTowards(trailRatio, ratio, TrailSpeed * Time.deltaTime);
            Stretch(trail, trailRatio);
        }

        private static void Stretch(RectTransform rect, float ratio) => rect.anchorMax = new Vector2(ratio, 1f);
    }
}
