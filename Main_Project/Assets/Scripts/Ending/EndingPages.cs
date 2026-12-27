using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ending
{
    /// <summary>
    /// 책의 쪽 틀. 리그 기록을 채운 뒤 한 쪽씩 찍어 EndingBook에 넘긴다.
    /// 순서: 회상 장면마다 한 장 → 리그 기록 → 다음 리그 준비
    /// </summary>
    public class EndingPages : MonoBehaviour
    {
        private const int Thumbs = 3;

        [SerializeField] private EndingCamera shotCamera;

        [Header("회상 쪽")]
        [SerializeField] private RectTransform pictureTemplate;
        [SerializeField] private RawImage pictureImage;
        [SerializeField] private TMP_Text pictureRound;
        [SerializeField] private TMP_Text pictureTitle;
        [SerializeField] private EndingNotePage noteTemplate;

        [Header("리그 기록 쪽")]
        [SerializeField] private RectTransform recordLeft;
        [SerializeField] private RawImage recordImage;
        [SerializeField] private TMP_Text recordChapter;
        [SerializeField] private TMP_Text recordCaption;
        [SerializeField] private RectTransform recordRight;
        [SerializeField] private TMP_Text recordTitle;
        [SerializeField] private TMP_Text[] recordNames;  // 리그 성적, 경기 보상, 리그의 순간
        [SerializeField] private TMP_Text[] recordValues; // 리그 성적, 경기 보상
        [SerializeField] private RawImage[] thumbImages;
        [SerializeField] private TMP_Text[] thumbTexts;

        [Header("다음 리그 쪽")]
        [SerializeField] private RectTransform nextLeft;
        [SerializeField] private EndingCast nextCast;
        [SerializeField] private TMP_Text nextChapter;
        [SerializeField] private TMP_Text nextCaption;
        [SerializeField] private RectTransform nextRight;
        [SerializeField] private TMP_Text nextTitle;
        [SerializeField] private TMP_Text[] nextNames;  // 함께할 용병, 모아 둔 골드, 다음 목표, 새로 채울 순간
        [SerializeField] private TMP_Text[] nextValues; // 함께할 용병, 모아 둔 골드, 다음 목표

        private static readonly Color Ink = new Color32(89, 42, 22, 255);
        private static readonly Color BadInk = new Color32(140, 35, 24, 255);

        /// <summary>회상 장면의 어느 부분을 책에 넣을지 (그림 폭 1000 기준 왼쪽 위치)</summary>
        private static float CropLeft(MomentKind kind) => kind switch
        {
            MomentKind.FirstWin => 285f,
            MomentKind.Loss => 330f,
            MomentKind.Streak => 190f,
            MomentKind.Revenge => 300f,
            MomentKind.Top or MomentKind.Clinch => 215f,
            _ => 245f
        };

        public IEnumerator Build(EndingBook book, LeagueStory story, IReadOnlyList<Texture> memories, Texture celebration, IReadOnlyList<Sprite> cast, EndingNotes notes)
        {
            int count = story.Moments.Count;
            var left = new Texture[count + 2];
            var right = new Texture[count + 2];

            for (int i = 0; i < count; i++)
            {
                Moment moment = story.Moments[i];
                pictureImage.texture = memories[i];
                pictureImage.uvRect = new Rect(CropLeft(moment.Kind) / 1000f, 0f, .604f, 1f);
                pictureRound.text = LeagueEnding.RoundLabel(moment.From, moment.To);
                pictureTitle.text = moment.Title.Replace(", ", "\n");
                pictureTitle.color = moment.Bad ? BadInk : Ink;
                left[i] = shotCamera.Shoot(pictureTemplate);

                var note = notes.Pick(moment);
                noteTemplate.Fill(story, moment, note.body, note.author, note.reply, note.replier, i);
                right[i] = shotCamera.Shoot((RectTransform)noteTemplate.transform, noteTemplate.PlaceAuthor);
                yield return null;
            }

            FillRecord(story, memories, celebration);
            left[count] = shotCamera.Shoot(recordLeft);
            right[count] = shotCamera.Shoot(recordRight);
            yield return null;

            FillNext(story, cast);
            left[count + 1] = shotCamera.Shoot(nextLeft);
            right[count + 1] = shotCamera.Shoot(nextRight);
            book.SetPages(left, right);
        }

        private void FillRecord(LeagueStory story, IReadOnlyList<Texture> memories, Texture celebration)
        {
            recordImage.texture = celebration;
            recordChapter.text = Loc.Get("ending_chapter", story.Tier, LeagueManager.Instance.GetTierName(story.Tier));
            recordCaption.text = Loc.Get(story.FellAndRose ? "ending_caption_rise" : "ending_caption_steady");
            recordTitle.text = Loc.Get("ending_record");
            Set(recordNames, "ending_record_score", "ending_record_reward", "ending_record_moments");
            recordValues[0].text = Loc.Get("home_record_draw", story.Team.win, story.Team.draw, story.Team.lose);
            recordValues[1].text = "+" + story.Reward.ToString("N0");

            // 처음, 힘들었던 때(없으면 가운데), 가장 높이 오른 때
            int count = story.Moments.Count, bad = story.Moments.FindIndex(m => m.Bad), top = story.Moments.FindLastIndex(m => m.Kind == MomentKind.Top);
            var picks = new List<int>();
            foreach (int pick in new[] { 0, bad, top, count - 1, count / 2, 1, 2 })
                if (pick >= 0 && pick < count && picks.Count < Thumbs && !picks.Contains(pick)) picks.Add(pick);
            picks.Sort();
            for (int i = 0; i < Thumbs; i++)
            {
                thumbImages[i].transform.parent.gameObject.SetActive(i < picks.Count);
                thumbTexts[i].gameObject.SetActive(i < picks.Count);
                if (i >= picks.Count) continue;
                thumbImages[i].texture = memories[picks[i]];
                thumbImages[i].uvRect = new Rect(.28f, .03f, .54f, .8f);
                thumbTexts[i].text = story.Moments[picks[i]].Short;
            }
        }

        private void FillNext(LeagueStory story, IReadOnlyList<Sprite> cast)
        {
            int tier = Mathf.Min(story.Tier + 1, 6);
            User user = UserManager.Instance != null ? UserManager.Instance.user : null;
            nextCast.Seat(cast);
            nextChapter.text = Loc.Get("ending_chapter", tier, LeagueManager.Instance.GetTierName(tier));
            nextCaption.text = Loc.Get("ending_caption_next");
            nextTitle.text = Loc.Get("ending_next");
            Set(nextNames, "ending_next_units", "ending_next_gold", "ending_next_goal", "ending_next_moments");
            nextValues[0].text = Loc.Get("ending_next_units_value", user?.myUnits?.Count ?? 0);
            nextValues[1].text = (user?.money ?? 0).ToString("N0");
            nextValues[2].text = Loc.Get("ending_next_goal_value", tier);
        }

        private static void Set(TMP_Text[] texts, params string[] keys)
        {
            for (int i = 0; i < texts.Length; i++) texts[i].text = Loc.Get(keys[i]);
        }
    }
}
