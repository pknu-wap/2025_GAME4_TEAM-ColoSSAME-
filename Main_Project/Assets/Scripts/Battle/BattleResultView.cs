using System;
using System.Collections;
using System.Collections.Generic;
using BattleK.Scripts.Combat;
using BattleK.Scripts.Combat.Damage;
using BattleK.Scripts.Manager;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BattleScreen
{
    /// <summary>전투 결과 창. 저장은 지금처럼 돌아가기를 눌렀을 때 LeagueSceneManager가 한다.</summary>
    public class BattleResultView : MonoBehaviour
    {
        [Serializable]
        public class Row
        {
            public GameObject root;
            public Image paper;
            public Image faceFrame;
            public RawImage portrait;
            public TMP_Text nameText;
            public Image injuryIcon;
            public TMP_Text stateText;
            public GameObject itemRoot;
            public Image itemIcon;
            public TMP_Text dealtText;
            public RectTransform dealtFill;
            public Image dealtFillImage;
            public TMP_Text takenText;
            public TMP_Text killText;
            public TMP_Text healText;
        }

        // LeagueManager.ProcessRoundResult가 주는 골드와 같은 값
        private const int WinGold = 100;
        private const int DrawGold = 70;
        private const int LoseGold = 50;
        private static readonly Color LoseTitle = new Color32(0xF0, 0xDC, 0xD0, 255);
        private static readonly UnitBattleRecord NoRecord = new UnitBattleRecord();

        [SerializeField] private CanvasGroup group;
        [SerializeField] private RectTransform window;
        [SerializeField] private Image titlePlate;
        [SerializeField] private Sprite winPlate;
        [SerializeField] private Sprite losePlate;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text matchText;

        [Header("MVP")]
        [SerializeField] private RawImage mvpPortrait;
        [SerializeField] private TMP_Text mvpName;
        [SerializeField] private TMP_Text mvpClass;
        [SerializeField] private TMP_Text mvpStars;
        [SerializeField] private TMP_Text mvpDealt;

        [Header("기록")]
        [SerializeField] private Button[] tabs;
        [SerializeField] private Image[] tabImages;
        [SerializeField] private Sprite tabOn;
        [SerializeField] private Sprite tabOff;
        [SerializeField] private Row[] rows;
        [SerializeField] private Sprite rowPaper;
        [SerializeField] private Sprite rowMvpPaper;
        [SerializeField] private Sprite[] injurySprites;

        [SerializeField] private TMP_Text goldText;
        [SerializeField] private Button returnButton;

        private List<BattleUnit> units;
        private LeagueSceneManager league;
        private BattleUnit mvp;
        private bool foeTab;

        private void Awake()
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                bool foe = i == 1;
                tabs[i].onClick.AddListener(() =>
                {
                    foeTab = foe;
                    Refresh();
                });
            }
            returnButton.onClick.AddListener(() =>
            {
                returnButton.interactable = false; // 두 번 눌러 결과가 두 번 저장되지 않게
                league.SetFighters(units.ConvertAll(ToRecord));
                league.OnClickReturn();
            });
        }

        public void Show(List<BattleUnit> battleUnits, LeagueSceneManager leagueScene)
        {
            units = battleUnits;
            league = leagueScene;
            mvp = null;
            foreach (BattleUnit unit in units)
                if (unit.IsAlly && (mvp == null || Score(unit) > Score(mvp))) mvp = unit;
            gameObject.SetActive(true);
            Refresh();
            StartCoroutine(FadeIn());
        }

        public void Refresh()
        {
            if (units == null) return;
            int winner = league.ShownWinnerId;
            bool draw = winner == 0;
            bool win = !draw && league.MyTeam != null && winner == league.MyTeam.id;

            titlePlate.sprite = win ? winPlate : losePlate;
            titleText.text = Loc.Get(draw ? "battle_draw" : win ? "battle_victory" : "battle_defeat");
            titleText.color = win ? BattleStyle.Gold : LoseTitle;
            matchText.text = Loc.Get("battle_match", league.RoundNumber, Loc.TeamName(league.MyTeam), Loc.TeamName(league.OpponentTeam));
            goldText.text = "+" + (draw ? DrawGold : win ? WinGold : LoseGold);

            if (mvp != null)
            {
                BattleStyle.ShowFace(mvpPortrait, mvp, false);
                mvpName.text = mvp.Name;
                mvpClass.text = mvp.ClassName + " · Lv." + mvp.Level;
                mvpStars.text = mvp.Stars;
                mvpDealt.text = Record(mvp).DamageDealt.ToString();
            }

            for (int i = 0; i < tabImages.Length; i++) tabImages[i].sprite = i == 1 == foeTab ? tabOn : tabOff;

            List<BattleUnit> side = units.FindAll(u => u.IsAlly != foeTab);
            long most = 1;
            foreach (BattleUnit unit in side) most = Math.Max(most, Record(unit).DamageDealt);
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].root.SetActive(i < side.Count);
                if (i < side.Count) ShowRow(rows[i], side[i], most);
            }
        }

        private void ShowRow(Row row, BattleUnit unit, long most)
        {
            UnitBattleRecord record = Record(unit);
            bool down = unit.IsDown;
            int injury = down && unit.IsAlly ? unit.Injury : 0;

            row.paper.sprite = unit == mvp ? rowMvpPaper : rowPaper;
            row.faceFrame.color = BattleStyle.SideDeep(unit.IsAlly);
            BattleStyle.ShowFace(row.portrait, unit, down);
            row.nameText.text = unit.Name;
            row.stateText.text = Loc.Get(injury == 1 ? "injury_injured" : injury == 2 ? "injury_fatal" : down ? "battle_down" : "battle_alive");
            row.stateText.color = down ? BattleStyle.DownText : BattleStyle.AliveText;
            row.stateText.margin = new Vector4(injury > 0 ? 29f : 0f, 0f, 0f, 0f);
            row.injuryIcon.gameObject.SetActive(injury > 0);
            if (injury > 0) row.injuryIcon.sprite = injurySprites[injury - 1];

            row.itemRoot.SetActive(unit.Item != null);
            if (unit.Item != null) StorageBookView.SetIcon(row.itemIcon, unit.Item.icon);

            row.dealtText.text = record.DamageDealt.ToString();
            row.dealtFill.anchorMax = new Vector2((float)record.DamageDealt / most, 1f);
            row.dealtFillImage.color = BattleStyle.SideDeep(unit.IsAlly);
            row.takenText.text = record.DamageTaken.ToString();
            row.killText.text = record.Kills.ToString();
            row.healText.text = record.HealDone.ToString();
        }

        private static long Score(BattleUnit unit) => ToRecord(unit).Score;

        private static FighterRecord ToRecord(BattleUnit unit)
        {
            UnitBattleRecord record = Record(unit);
            return new FighterRecord
            {
                id = unit.Id,
                ally = unit.IsAlly,
                dealt = record.DamageDealt,
                heal = record.HealDone,
                kills = record.Kills,
                down = unit.IsDown
            };
        }

        private static UnitBattleRecord Record(BattleUnit unit)
        {
            CombatContext combat = AI_Manager.Instance != null ? AI_Manager.Instance.Combat : null;
            return combat != null && combat.Recorder.Records.TryGetValue(unit.Core, out UnitBattleRecord record) ? record : NoRecord;
        }

        private IEnumerator FadeIn()
        {
            Vector2 rest = window.anchoredPosition;
            for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, .05f) / .35f)
            {
                float k = 1f - Mathf.Pow(1f - t, 3f);
                group.alpha = k;
                window.anchoredPosition = rest + Vector2.down * (60f * (1f - k));
                yield return null;
            }
            group.alpha = 1f;
            window.anchoredPosition = rest;
        }
    }
}
