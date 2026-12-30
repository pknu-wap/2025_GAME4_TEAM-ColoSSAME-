using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Ending
{
    /// <summary>
    /// 내용이 이미 적힌 책. 쪽을 그림으로 갖고 있다가, 넘길 때 종이 모양 3장에 맞춰 기울여 보여 준다.
    /// 다른 화면의 BookAnimationController는 넘기는 중에 다음 넘김을 받지 않아서 따로 만들었다.
    /// </summary>
    public class EndingBook : MonoBehaviour
    {
        private const float Scale = 2.26f; // 책 그림 1px의 화면 크기

        [SerializeField] private RawImage leftPage;
        [SerializeField] private RawImage rightPage;
        [SerializeField] private Image sheet;
        [SerializeField] private EndingSheet sheetPage;
        [SerializeField] private Sprite[] sheetSprites; // 들림, 세워짐, 내려앉음
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip pageSound;

        // 종이 모양마다 쪽이 놓이는 네 꼭짓점 (책 그림 좌표: 왼위, 오른위, 오른아래, 왼아래)
        private static readonly Vector2[][] Corners =
        {
            Quad(300, 62, 503, 52, 490, 412, 300, 436),
            Quad(221, 6, 312, 34, 299, 398, 140, 368),
            Quad(99, 40, 276, 62, 276, 430, 67, 396)
        };
        private static readonly Color[] Shades = { new(.98f, .97f, .95f), new(.88f, .84f, .79f), new(.96f, .94f, .91f) };

        private Texture[] lefts, rights;

        public int Page { get; private set; }
        public bool Turning { get; private set; }

        public void SetPages(Texture[] left, Texture[] right)
        {
            lefts = left;
            rights = right;
        }

        /// <summary>page쪽의 내용을 other쪽의 내용으로 바꾼다.</summary>
        public void Replace(int page, int other)
        {
            lefts[page] = lefts[other];
            rights[page] = rights[other];
        }

        public void Show(int page)
        {
            Page = page;
            Turning = false;
            leftPage.texture = lefts[page];
            rightPage.texture = rights[page];
            sheet.gameObject.SetActive(false);
            sheetPage.gameObject.SetActive(false);
        }

        /// <summary>한 장 넘긴다. dir이 1이면 다음 쪽, -1이면 앞 쪽.</summary>
        public IEnumerator Turn(int dir, float frameSeconds, float volume)
        {
            int from = Page, front = dir > 0 ? from : from - 1;
            Turning = true;
            if (audioSource != null && pageSound != null && volume > 0f) audioSource.PlayOneShot(pageSound, volume);
            sheet.gameObject.SetActive(true);
            sheetPage.gameObject.SetActive(true);
            leftPage.texture = lefts[front];
            rightPage.texture = rights[front + 1];
            for (int i = 0; i < 3; i++)
            {
                int frame = dir > 0 ? i : 2 - i;
                sheet.sprite = sheetSprites[frame];
                sheet.color = sheetPage.color = Shades[frame];
                sheetPage.Show(frame == 0 ? rights[front] : lefts[front + 1], Corners[frame]);
                yield return Wait(frameSeconds);
            }
            Show(from + dir);
        }

        public static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Mathf.Min(Time.unscaledDeltaTime, .05f)) yield return null;
        }

        private static Vector2[] Quad(params float[] p)
        {
            var quad = new Vector2[4];
            for (int i = 0; i < 4; i++) quad[i] = new Vector2(p[i * 2] - 288f, 238.5f - p[i * 2 + 1]) * Scale;
            return quad;
        }
    }
}
