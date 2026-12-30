using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ending
{
    /// <summary>회상 장면 하나를 1000×560 그림(책에는 BookArea)으로 꾸민다. 좌표는 왼쪽 위가 (0, 0)이고, 용병은 발 위치로 놓는다.</summary>
    public class EndingPicture : MonoBehaviour
    {
        private readonly struct Pose
        {
            public readonly int Who;      // 내 용병은 0부터, 상대는 -1부터 거꾸로
            public readonly float X, Y, Size, Turn;
            public readonly bool FaceRight, Down;

            public Pose(int who, float x, float y, float size, bool faceRight, float turn = 0f, bool down = false)
            {
                Who = who; X = x; Y = y; Size = size; FaceRight = faceRight; Turn = turn; Down = down;
            }
        }

        /// <summary>사진에 세울 용병. Fell이 null이면 장면에 정해 둔 자세를 쓴다.</summary>
        public readonly struct Actor
        {
            public readonly Sprite Sprite;
            public readonly bool? Fell;

            public Actor(Sprite sprite, bool? fell = null) { Sprite = sprite; Fell = fell; }
        }

        private class Look
        {
            public Color Tint;
            public float Saturation = 1f;
            public Color Veil = Color.clear;
            public Vector4 Glow; // x, y, 반지름, 진하기
            public Pose[] Poses;
        }

        // 용병 그림 전체의 크기와, 크기 값 1에 해당하는 그림 높이
        public static readonly Vector2 UnitImage = new(1100f, 618.75f);
        public const float UnitBody = 530f;

        /// <summary>책에 넣을 때 찍는 부분. 위쪽 관중석까지 넣어 책 사진 비율에 맞춘다.</summary>
        public static readonly Rect BookArea = new(120f, -130f, 760f, 704f);
        private const float BookMargin = 20f;
        private const float FloorTop = 350f, FloorBottom = 535f, FallenBottom = 565f; // 용병이 설 수 있는 바닥과, 누운 용병의 아래쪽 끝
        private const int SpreadTurns = 240;
        private const float BannerCenter = 500f, MissedBanner = 690f; // 깃발의 가운데

        [SerializeField] private Image field;
        [SerializeField] private Image glow;
        [SerializeField] private Image veil;
        [SerializeField] private RectTransform banner;
        [SerializeField] private Image crest;
        [SerializeField] private TMP_Text bannerText;
        [SerializeField] private GameObject confetti;
        [SerializeField] private Image[] units;
        [SerializeField] private Material tint;
        [SerializeField] private Material fallen;

        private Material fieldMaterial;

        public RectTransform Root => (RectTransform)transform;

        private static readonly Dictionary<MomentKind, Look> Looks = new()
        {
            [MomentKind.FirstWin] = new Look
            {
                Tint = Hex("FFF0DC"), Saturation = .7f,
                Poses = new[] { new Pose(-1, 770, 440, 150, true, -77, true), new Pose(3, 470, 374, 150, true), new Pose(1, 330, 492, 150, true), new Pose(0, 540, 486, 190, true) }
            },
            [MomentKind.Loss] = new Look
            {
                Tint = Hex("9A8A98"), Saturation = .35f, Veil = new Color32(70, 16, 6, 60),
                Poses = new[]
                {
                    new Pose(3, 250, 410, 150, false, 77, true), new Pose(1, 150, 510, 150, false, 77, true), new Pose(2, 390, 520, 150, false, 77, true),
                    new Pose(0, 520, 470, 170, true, 9), new Pose(-2, 890, 400, 180, false), new Pose(-3, 900, 535, 190, false), new Pose(-1, 730, 470, 205, false)
                }
            },
            [MomentKind.Streak] = new Look
            {
                Tint = Hex("F5C48A"), Saturation = .95f,
                Poses = new[]
                {
                    new Pose(-1, 760, 400, 150, true, -77, true), new Pose(-2, 890, 480, 150, true, -77, true), new Pose(-3, 720, 530, 150, true, -77, true),
                    new Pose(1, 180, 398, 150, true, 7), new Pose(2, 210, 518, 150, true, 7), new Pose(3, 380, 428, 160, true, 7), new Pose(0, 520, 508, 205, true, 7)
                }
            },
            [MomentKind.Revenge] = new Look
            {
                Tint = Hex("E08A5C"), Saturation = 1f, Glow = new Vector4(520, 330, 330, .5f),
                Poses = new[] { new Pose(-1, 800, 470, 200, true, -77, true), new Pose(1, 190, 406, 140, true), new Pose(3, 250, 527, 145, true), new Pose(0, 500, 500, 250, true, 6) }
            },
            [MomentKind.Top] = new Look
            {
                Tint = Hex("FFE2A0"), Saturation = .8f, Glow = new Vector4(500, 300, 340, .6f),
                Poses = new[] { new Pose(1, 230, 440, 155, true), new Pose(3, 350, 524, 155, true), new Pose(2, 770, 436, 155, false), new Pose(4, 650, 520, 155, false), new Pose(0, 500, 520, 200, false) }
            },
            [MomentKind.Clinch] = new Look
            {
                Tint = Hex("FFEAB4"), Saturation = .9f, Glow = new Vector4(400, 330, 420, .6f),
                Poses = new[]
                {
                    new Pose(-1, 700, 400, 150, true, -77, true), new Pose(-2, 850, 455, 150, true, -77, true), new Pose(-3, 730, 535, 150, true, -77, true),
                    new Pose(1, 130, 406, 140, true), new Pose(2, 120, 516, 140, true), new Pose(3, 250, 456, 140, true), new Pose(0, 430, 520, 300, true)
                }
            },
            // 뒤에는 우승한 가문이 깃발 아래에 서 있고, 우리는 어두운 앞쪽에서 지켜본다
            [MomentKind.Missed] = new Look
            {
                Tint = Hex("E08A62"), Saturation = .75f, Veil = new Color32(60, 20, 30, 70), Glow = new Vector4(690, 190, 330, .3f),
                Poses = new[]
                {
                    new Pose(-2, 600, 345, 96, true), new Pose(-1, 690, 362, 108, false), new Pose(-3, 785, 345, 96, false),
                    new Pose(1, 290, 420, 135, true, 3), new Pose(3, 640, 535, 145, false, 3), new Pose(2, 290, 540, 150, true, 3), new Pose(0, 465, 520, 185, true, 3)
                }
            },
            [MomentKind.Calm] = new Look
            {
                Tint = Hex("F2DFC4"), Saturation = .7f,
                Poses = new[]
                {
                    new Pose(1, 230, 410, 150, true), new Pose(2, 190, 520, 150, true), new Pose(0, 400, 490, 190, true),
                    new Pose(-2, 790, 410, 150, false), new Pose(-3, 830, 520, 150, false), new Pose(-1, 640, 490, 190, false)
                }
            }
        };

        /// <summary>forBook이면 용병이 모두 BookArea 안에 들어오게 좌우 간격을 좁힌다.</summary>
        public void Compose(MomentKind kind, IReadOnlyList<Actor> allies, IReadOnlyList<Actor> foes, Sprite crestSprite, bool forBook)
        {
            Look look = Looks[kind];
            Pose[] poses = System.Array.FindAll(look.Poses, p => p.Who < 0 ? -p.Who - 1 < foes.Count : p.Who < allies.Count);
            Actor Who(Pose p) => p.Who < 0 ? foes[-p.Who - 1] : allies[p.Who];
            // 1위 깃발이 있는 사진은 모두 서 있다
            bool flag = kind is MomentKind.Top or MomentKind.Missed;
            if (!flag) poses = System.Array.ConvertAll(poses, p => Settle(p, Who(p).Fell ?? p.Down));
            // 깃발은 가운데에 고정되어 있으므로 옆으로 옮기지 않는다
            (float squeeze, float shift) = forBook ? FitBook(poses, kind != MomentKind.Top) : (1f, 0f);
            poses = System.Array.ConvertAll(poses, p => new Pose(p.Who, p.X * squeeze + shift, p.Y, p.Size, p.FaceRight, p.Turn, p.Down));
            if (!flag) poses = Spread(poses, forBook ? BookArea.xMin + BookMargin : BookMargin, forBook ? BookArea.xMax - BookMargin : Root.rect.width - BookMargin);
            if (fieldMaterial == null) field.material = fieldMaterial = new Material(tint);
            fieldMaterial.SetFloat("_Saturation", look.Saturation);
            field.color = look.Tint;
            veil.color = look.Veil;

            glow.gameObject.SetActive(look.Glow.w > 0f);
            Place(glow.rectTransform, look.Glow.x * squeeze + shift, look.Glow.y);
            glow.rectTransform.sizeDelta = Vector2.one * (look.Glow.z * 2f);
            glow.color = new Color(1f, .9f, .62f, look.Glow.w);

            banner.gameObject.SetActive(flag);
            float bannerSize = kind == MomentKind.Missed ? .82f : 1f;
            banner.localScale = new Vector3(bannerSize, bannerSize, 1f);
            Place(banner, kind == MomentKind.Missed ? MissedBanner * squeeze + shift - BannerCenter * bannerSize : 0f, 0f);
            confetti.SetActive(kind == MomentKind.Clinch);
            var paper = (RectTransform)confetti.transform;
            Place(paper, 0f, forBook ? BookArea.y : 0f);
            paper.localScale = new Vector3(1f, forBook ? BookArea.height / Root.rect.height : 1f, 1f);
            crest.sprite = crestSprite;
            bannerText.text = Loc.Get("ending_rank_1");

            for (int i = 0; i < units.Length; i++)
            {
                units[i].gameObject.SetActive(i < poses.Length);
                if (i >= poses.Length) continue;
                Pose pose = poses[i];
                units[i].sprite = Who(pose).Sprite;
                units[i].material = pose.Down ? fallen : null;
                units[i].color = pose.Down ? new Color(.68f, .68f, .68f) : kind == MomentKind.Missed && pose.Who >= 0 ? new Color(.76f, .72f, .74f) : Color.white;
                RectTransform rect = units[i].rectTransform;
                float k = pose.Size / UnitBody;
                Place(rect, pose.X, pose.Y);
                rect.localScale = new Vector3(pose.FaceRight ? -k : k, k, 1f);
                rect.localEulerAngles = new Vector3(0f, 0f, pose.FaceRight ? pose.Turn : -pose.Turn);
            }
        }

        // 정해 둔 자세와 실제가 다르면 눕히거나 세운다. 누우면 발에서 오른쪽으로 길어지므로 자리를 맞춘다
        private static Pose Settle(Pose p, bool down)
        {
            if (p.Down == down) return p;
            float move = p.Size * .4f;
            if (!down) return new Pose(p.Who, p.X + move, p.Y, p.Size, p.Who >= 0);
            return new Pose(p.Who, Mathf.Min(p.X - move, 980f - p.Size * 1.05f), p.Y, p.Size, p.FaceRight, p.FaceRight ? -77f : 77f, true);
        }

        // 용병이 무기까지 BookArea 안에 들어오는 간격(배율)과 옆으로 옮길 거리
        private static (float squeeze, float shift) FitBook(Pose[] poses, bool center)
        {
            float room = BookArea.width - BookMargin * 2f, squeeze = 1f;
            foreach (Pose a in poses)
                foreach (Pose b in poses)
                    if (b.X > a.X) squeeze = Mathf.Min(squeeze, (room - Left(a) - Right(b)) / (b.X - a.X));

            if (!center || poses.Length == 0) return (squeeze, BookArea.center.x * (1f - squeeze));
            float min = float.MaxValue, max = float.MinValue;
            foreach (Pose p in poses)
            {
                min = Mathf.Min(min, p.X * squeeze - Left(p));
                max = Mathf.Max(max, p.X * squeeze + Right(p));
            }
            return (squeeze, BookArea.center.x - (min + max) / 2f);
        }

        // 겹친 용병을 조금씩 밀어내 한 명씩 보이게 한다. 자리가 모자라면 모두 조금 줄인다. 앞에 선 용병이 위에 그려진다
        private static Pose[] Spread(Pose[] poses, float left, float right)
        {
            float size = 1f;
            poses = System.Array.ConvertAll(poses, p => Move(p, Vector2.zero, 1f, left, right));
            for (int turn = 0; turn < SpreadTurns; turn++)
            {
                bool apart = true;
                for (int i = 0; i < poses.Length; i++)
                    for (int j = i + 1; j < poses.Length; j++)
                    {
                        Rect a = Body(poses[i]), b = Body(poses[j]);
                        float x = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), y = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                        if (x <= 1f || y <= 1f) continue;
                        apart = false;
                        // 덜 겹친 방향으로 반씩 물러난다
                        Vector2 push = x < y ? new Vector2(a.center.x < b.center.x ? x : -x, 0f) : new Vector2(0f, a.center.y < b.center.y ? y : -y);
                        poses[i] = Move(poses[i], -push * .5f, 1f, left, right);
                        poses[j] = Move(poses[j], push * .5f, 1f, left, right);
                    }
                if (apart) break;
                if (turn % 40 != 39 || size < .8f) continue;
                size *= .94f;
                poses = System.Array.ConvertAll(poses, p => Move(p, Vector2.zero, .94f, left, right));
            }
            return poses.OrderBy(p => p.Y).ToArray();
        }

        private static Pose Move(Pose p, Vector2 by, float scale, float left, float right)
        {
            p = new Pose(p.Who, p.X, p.Y, p.Size * scale, p.FaceRight, p.Turn, p.Down);
            return new Pose(p.Who, Mathf.Clamp(p.X + by.x, left + Left(p), right - Right(p)), Mathf.Clamp(p.Y + by.y, FloorTop, p.Down ? FallenBottom - p.Size * .3f : FloorBottom), p.Size, p.FaceRight, p.Turn, p.Down);
        }

        // 다른 용병이 가리면 안 되는 부분
        private static Rect Body(Pose p) => p.Down
            ? new Rect(p.X - p.Size * .1f, p.Y - p.Size * .42f, p.Size * 1f, p.Size * .6f)
            : new Rect(p.X - p.Size * .4f, p.Y - p.Size * .8f, p.Size * .8f, p.Size * .85f);

        // 발에서 그림 양 끝까지. 쓰러진 용병은 머리가 오른쪽을 향한다
        private static float Left(Pose pose) => pose.Size * (pose.Down ? .3f : .65f);
        private static float Right(Pose pose) => pose.Size * (pose.Down ? 1.05f : .65f);

        private static void Place(RectTransform rect, float x, float y) => rect.anchoredPosition = new Vector2(x, -y);

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color color);
            return color;
        }

        private void OnDestroy()
        {
            if (fieldMaterial != null) Destroy(fieldMaterial);
        }
    }
}
