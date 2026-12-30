using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BattleScreen
{
    /// <summary>용병이나 위쪽 칸을 누르면 나오는 정보창. 자세한 정보는 여기에만 둔다.</summary>
    public class BattleInfoPanel : MonoBehaviour
    {
        [Serializable]
        public class SkillSlot
        {
            public GameObject root;
            public Image frame;
            public Image icon;
            public Image cover;
            public TMP_Text seconds;
        }

        private const float BottomY = 83f; // 화면 아래에서 판 가운데까지
        private const float TopY = 853f;
        private const float MoveSeconds = .22f;
        private const float StayOnTop = 1.5f;
        private static readonly Color SkillReady = new Color32(0xC9, 0x8A, 0x1E, 255);

        [SerializeField] private RectTransform panel;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private Image faceFrame;
        [SerializeField] private RawImage portrait;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text classText;
        [SerializeField] private TMP_Text starText;
        [SerializeField] private Image injuryIcon;
        [SerializeField] private TMP_Text injuryText;
        [SerializeField] private Sprite[] injurySprites;
        [SerializeField] private TMP_Text hpText;
        [SerializeField] private BattleBar hpBar;
        [SerializeField] private GameObject statusChip;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private SkillSlot[] skillSlots;
        [SerializeField] private Sprite[] skillSprites;
        [SerializeField] private TMP_Text skillEmptyText;
        [SerializeField] private GameObject itemRoot;
        [SerializeField] private Image itemIcon;
        [SerializeField] private TMP_Text itemText;
        [SerializeField] private TMP_Text itemEmptyText;
        [SerializeField] private TMP_Text attackText;
        [SerializeField] private TMP_Text attackDelta;
        [SerializeField] private TMP_Text defenseText;
        [SerializeField] private TMP_Text defenseDelta;

        private bool onTop;
        private float topUntil;
        private int shownStatus;
        private float shown; // 0 숨김 ~ 1 표시

        public BattleUnit Unit { get; private set; }

        public void Show(BattleUnit unit, bool crowded)
        {
            Unit = unit;
            if (unit == null) return; // Tick이 창을 부드럽게 내린다
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
                onTop = crowded;
                shown = 0f;
            }
            topUntil = Time.unscaledTime + StayOnTop;
            RefreshText();
            Tick(crowded);
        }

        /// <summary>움직임 없이 바로 숨긴다.</summary>
        public void Hide()
        {
            Unit = null;
            gameObject.SetActive(false);
        }

        public void RefreshText()
        {
            if (Unit == null) return;
            shownStatus = -1;
            nameText.text = Unit.Name;
            classText.text = Unit.ClassName + " · Lv." + Unit.Level;
            starText.text = Unit.Stars;

            int injury = Unit.Injury;
            injuryIcon.gameObject.SetActive(injury > 0);
            injuryText.gameObject.SetActive(injury > 0);
            if (injury > 0)
            {
                injuryIcon.sprite = injurySprites[injury - 1];
                injuryText.text = Loc.Get(injury == 1 ? "injury_injured" : "injury_fatal");
            }

            skillEmptyText.gameObject.SetActive(Unit.Skills.Count == 0);
            skillEmptyText.text = Loc.Get("battle_no_skill");
            for (int i = 0; i < skillSlots.Length; i++)
            {
                bool has = i < Unit.Skills.Count;
                skillSlots[i].root.SetActive(has);
                if (has) skillSlots[i].icon.sprite = skillSprites[Unit.SkillTier(i)];
            }

            ItemData item = Unit.Item;
            itemRoot.SetActive(item != null);
            itemEmptyText.gameObject.SetActive(item == null);
            if (item != null)
            {
                StorageBookView.SetIcon(itemIcon, item.icon);
                itemText.text = Loc.ItemName(item);
            }
        }

        /// <param name="crowded">정보창 자리에 용병이 서 있는지</param>
        public void Tick(bool crowded)
        {
            if (Unit == null)
            {
                Slide(0f);
                if (shown <= 0f) gameObject.SetActive(false);
                return;
            }
            Move(crowded);

            bool down = Unit.IsDown;
            faceFrame.color = BattleStyle.SideDeep(Unit.IsAlly);
            BattleStyle.ShowFace(portrait, Unit, down);
            hpText.text = down
                ? "<color=#8A1F14>" + Loc.Get("battle_down") + "</color>"
                : (Unit.IsLow ? "<color=#C22A18>" : "<color=#592A16>") + Unit.Hp + "</color><size=22><color=#754B22> / " + Unit.MaxHp + "</color></size>";
            hpBar.Set(Unit.Ratio, Unit.IsLow ? BattleStyle.LowDeep : BattleStyle.SideDeep(Unit.IsAlly));
            if (shownStatus != Unit.Status)
            {
                shownStatus = Unit.Status;
                BattleStyle.ShowStatus(statusChip, statusText, shownStatus);
            }

            for (int i = 0; i < skillSlots.Length && i < Unit.Skills.Count; i++)
            {
                float remain = Unit.SkillRemain(i);
                bool ready = !down && remain <= 0f;
                skillSlots[i].frame.color = ready ? SkillReady : BattleStyle.Ink;
                skillSlots[i].cover.rectTransform.anchorMin = new Vector2(0f, down ? 0f : Unit.SkillCharge(i));
                skillSlots[i].seconds.text = down || ready ? string.Empty : Mathf.CeilToInt(remain).ToString();
            }

            ShowStat(attackText, attackDelta, Unit.Attack);
            ShowStat(defenseText, defenseDelta, Unit.Defense);
        }

        private void Move(bool crowded)
        {
            float now = Time.unscaledTime;
            if (crowded) topUntil = now + StayOnTop;
            bool wantTop = crowded || (onTop && now < topUntil);
            if (wantTop != onTop)
            {
                onTop = wantTop;
                shown = 0f;
            }
            Slide(1f);
        }

        private void Slide(float target)
        {
            shown = Mathf.MoveTowards(shown, target, Mathf.Min(Time.unscaledDeltaTime, .05f) / MoveSeconds);
            float k = 1f - Mathf.Pow(1f - shown, 3f);
            float y = onTop ? Mathf.Lerp(TopY + 40f, TopY, k) : Mathf.Lerp(BottomY - 170f, BottomY, k);
            panel.anchoredPosition = new Vector2(0f, y);
            group.alpha = Mathf.Clamp01(k * 2f);
        }

        private static void ShowStat(TMP_Text value, TMP_Text delta, (float Base, float Total, float Delta) stat)
        {
            int change = Mathf.RoundToInt(stat.Delta);
            Color color = change == 0 ? BattleStyle.Ink : change > 0 ? BattleStyle.AliveText : BattleStyle.DownText;
            value.text = Mathf.RoundToInt(stat.Total).ToString();
            value.color = color;
            delta.text = change == 0 ? string.Empty : change.ToString("+0;-0");
            delta.color = color;
        }
    }
}
