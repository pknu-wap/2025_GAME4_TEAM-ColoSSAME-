using System.Collections;
using BattleK.Scripts.HP;
using TMPro;
using UnityEngine;

namespace BattleScreen
{
    /// <summary>경기장 용병의 발밑 고리, 체력·스킬 막대, 머리 위 상태 이름.</summary>
    public class BattleUnitMark : MonoBehaviour
    {
        private const float FeetOffset = -.2f; // 용병 위치에서 발까지 (월드 거리)
        private const float RingWidth = .62f;
        private const int RingOrder = 4; // 용병(5) 바로 아래

        [SerializeField] private BattleBar hpBar;
        [SerializeField] private BattleBar skillBar;
        [SerializeField] private GameObject statusChip;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Sprite ringSprite;
        [SerializeField] private Sprite ringBoldSprite;

        private BattleUnit unit;
        private RectTransform area;
        private SpriteRenderer ring;
        private SpriteRenderer castRing;
        private float[] lastUsed;
        private int mainSkill;
        private Coroutine cast;

        public Vector3 FeetWorld => unit.Core.transform.position + Vector3.up * FeetOffset;

        public void Bind(BattleUnit target, RectTransform hudArea, Transform ringRoot)
        {
            unit = target;
            area = hudArea;
            gameObject.SetActive(unit != null);
            if (unit == null) return;

            mainSkill = unit.MainSkill;
            skillBar.gameObject.SetActive(mainSkill >= 0);
            lastUsed = new float[unit.Skills.Count];
            for (int i = 0; i < lastUsed.Length; i++) lastUsed[i] = unit.Skills[i].LastUsedTime;
            ring = CreateRing("Ring", ringRoot);
            castRing = CreateRing("CastRing", ringRoot);
            castRing.sprite = ringSprite;
            castRing.enabled = false;
        }

        public void Tick(Camera cam, bool isSelected)
        {
            if (unit == null) return;
            bool show = !unit.IsDown && unit.Core.gameObject.activeInHierarchy;
            if (gameObject.activeSelf != show) gameObject.SetActive(show);
            ring.enabled = show;
            if (!show)
            {
                castRing.enabled = false;
                return;
            }

            transform.localPosition = ToArea(cam, area, FeetWorld);
            hpBar.Set(unit.Ratio, unit.IsLow ? BattleStyle.Low : BattleStyle.Side(unit.IsAlly));
            if (mainSkill >= 0)
            {
                float charge = unit.SkillCharge(mainSkill);
                skillBar.Set(charge, charge >= 1f ? BattleStyle.Gold : BattleStyle.SkillFill);
            }

            Color color = isSelected ? BattleStyle.Gold : unit.IsLow ? BattleStyle.Low : BattleStyle.Side(unit.IsAlly);
            color.a = isSelected ? 1f : .75f;
            ring.color = color;
            ring.sprite = isSelected ? ringBoldSprite : ringSprite;
            Place(ring, isSelected ? RingWidth * 1.2f : RingWidth);

            // 지금 전투에서 화면 표시 값을 켜는 상태는 독뿐이다
            bool poisoned = unit.Core.HasVisualStatus(StatusVisualType.Poison);
            if (statusChip.activeSelf != poisoned)
            {
                statusChip.SetActive(poisoned);
                if (poisoned)
                {
                    statusText.text = Loc.Get("battle_poison");
                    ((RectTransform)statusChip.transform).sizeDelta = new Vector2(statusText.preferredWidth + 18f, 26f);
                }
            }

            for (int i = 0; i < lastUsed.Length; i++)
            {
                if (Mathf.Approximately(lastUsed[i], unit.Skills[i].LastUsedTime)) continue;
                lastUsed[i] = unit.Skills[i].LastUsedTime;
                if (cast != null) StopCoroutine(cast);
                cast = StartCoroutine(PlayCast(unit.SkillTier(i) == 2));
            }
        }

        /// <summary>스킬을 쓴 순간 발밑에서 퍼지는 금색 고리. 궁극기는 더 크게.</summary>
        private IEnumerator PlayCast(bool ultimate)
        {
            const float length = .6f;
            float to = ultimate ? 2.2f : 1.4f;
            castRing.enabled = true;
            for (float t = 0f; t < length; t += Time.deltaTime)
            {
                float k = 1f - Mathf.Pow(1f - t / length, 3f);
                Color color = BattleStyle.Gold;
                color.a = 1f - k;
                castRing.color = color;
                Place(castRing, Mathf.Lerp(.45f, to, k));
                yield return null;
            }
            castRing.enabled = false;
        }

        private void Place(SpriteRenderer target, float width)
        {
            target.transform.position = FeetWorld;
            target.transform.localScale = Vector3.one * (width / target.sprite.bounds.size.x);
        }

        private static SpriteRenderer CreateRing(string name, Transform root)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var sprite = go.AddComponent<SpriteRenderer>();
            sprite.sortingOrder = RingOrder;
            return sprite;
        }

        public static Vector2 ToArea(Camera cam, RectTransform area, Vector3 world)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, cam.WorldToScreenPoint(world), null, out Vector2 local);
            return local;
        }
    }
}
