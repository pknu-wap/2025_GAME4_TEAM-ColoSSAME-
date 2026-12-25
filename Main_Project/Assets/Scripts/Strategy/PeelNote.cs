using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StrategyBook
{
    /// <summary>
    /// 확대한 포스트잇. 메모지를 한 번 찍어 둔 그림으로 휘어지는 종이를 그린다.
    /// - zoom 0 → 1: 목록 자리에서 페이지 크기로 커진다 (배율만 바뀜)
    /// - peel 0 → 1: 오른쪽 아래 모서리를 들춘 뒤 테이프 밑에서 말린다
    /// 접힘선은 종이 오른쪽 바깥의 한 점을 축으로 돌고, 종이는 길이를 지키며 휘기만 한다.
    /// 종이를 접힘선과 나란한 가는 띠로 나눠 낮은 것부터 겹쳐 그린다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class PeelNote : MaskableGraphic
    {
        private const float CardWidth = 70f, CardHeight = 88f;
        public const float Width = 222f, Height = CardHeight * Width / CardWidth;
        private const float Scale = Width / CardWidth;
        private const float HeadLeft = 15f;     // 다 걷어도 테이프 밑에 남는 길이
        private const float Corner = 11f * Scale;
        private const float Margin = 12f;       // 테이프·그림자가 종이 밖으로 나온 만큼
        private const float Step = .35f;
        private const int Stride = 3;
        private static readonly float Bend = (Height - HeadLeft) / Mathf.Tan(38f * Mathf.Deg2Rad);

        [Header("찍는 무대 (화면 밖)")]
        [SerializeField] private GameObject stage;
        [SerializeField] private Camera stageCamera;
        [SerializeField] private StrategyNoteCard stageCard;
        [SerializeField] private Image stageBack;
        [SerializeField] private Sprite backSprite;
        [SerializeField] private Sprite placedBackSprite;

        private RenderTexture shot;
        private Vector2 from;
        private float tilt, zoom, peel;

        private struct Ring { public float Forward, Height, Angle; }

        private struct Strip
        {
            public int First, Count;
            public float Height;
            public bool Front;
            public Color32 Tint;
        }

        private readonly List<Ring> rings = new List<Ring>();
        private readonly List<Strip> strips = new List<Strip>();
        private readonly List<Vector2> points = new List<Vector2>();    // 띠의 종이 좌표
        private readonly List<Vector2> placedPoints = new List<Vector2>();  // 띠의 화면 좌표
        private readonly List<Vector2> clipA = new List<Vector2>();
        private readonly List<Vector2> clipB = new List<Vector2>();
        private readonly List<Vector2> shadow = new List<Vector2>();
        private readonly List<Vector2> hull = new List<Vector2>();

        public override Texture mainTexture => shot != null ? shot : s_WhiteTexture;

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (shot != null) shot.Release();
        }

        /// <summary>메모지의 지금 모습을 찍는다. 용병이나 배치 상태가 바뀌면 다시 부른다.</summary>
        public void Capture(StrategyUnit unit, bool placed)
        {
            float pixels = Mathf.Clamp(canvas.scaleFactor * rectTransform.lossyScale.x / canvas.transform.lossyScale.x, 1f, 5f);
            int w = Mathf.CeilToInt((Width + Margin * 2f) * 2f * pixels);
            int h = Mathf.CeilToInt((Height + Margin * 2f) * pixels);
            if (shot != null && (shot.width != w || shot.height != h))
            {
                shot.Release();
                shot = null;
            }
            if (shot == null)
                shot = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "PeelNote" };

            stage.SetActive(true);
            stageCard.Show(unit, placed, false);
            stageBack.sprite = placed ? placedBackSprite : backSprite;
            stageCamera.targetTexture = shot;
            stageCamera.aspect = w / (float)h;
            Canvas.ForceUpdateCanvases();
            stageCamera.Render();
            stage.SetActive(false);
            SetMaterialDirty();
        }

        /// <param name="corner">목록에서 메모지의 왼쪽 위 (이 그림의 왼쪽 위 기준, 아래가 +)</param>
        public void SetPose(Vector2 corner, float cardTilt, float zoomAmount, float peelAmount)
        {
            from = corner;
            tilt = cardTilt;
            zoom = zoomAmount;
            peel = peelAmount;
            SetVerticesDirty();
        }

        // =============================
        // 종이 계산 (좌표: 왼쪽 위 0,0 / 아래가 +)
        // =============================

        private static float Smooth(float v)
        {
            v = Mathf.Clamp01(v);
            return v * v * (3f - 2f * v);
        }

        // 천천히 들추고 빠르게 넘긴 뒤, 끝에서 살짝 되튄다
        private static float Ease(float t)
        {
            if (t < .86f) return 1.012f * (1f - Mathf.Pow(1f - Mathf.Pow(t / .86f, 1.55f), 2.1f));
            float v = (t - .86f) / .14f;
            return 1f + .012f * Mathf.Cos(v * Mathf.PI * 1.5f) * (1f - v);
        }

        // 접힘선에서 떨어진 거리마다 종이가 나아간 거리·높이·기울기. 뒤로 갈수록 두루마리가 굵어진다.
        private void BuildRings(float amount, float length)
        {
            rings.Clear();
            float rolled = length * Smooth((amount - .3f) / .62f);
            float bendRadius = Mathf.Max(RollRadius(0f, length), Mathf.Lerp(14.3f, RollRadius(0f, length), Smooth(amount / .9f)));
            float bendLimit = Mathf.Lerp(95f, 150f, Smooth(amount / .4f)) * Mathf.Deg2Rad;
            float angle = 0f, forward = 0f, height = .2f;
            rings.Add(new Ring { Height = height });
            for (int i = 1; i * Step < length + Step; i++)
            {
                float s = (i - .5f) * Step;
                float k = s > length - rolled
                    ? 1f / RollRadius(s, length)
                    : Mathf.Min(1f / bendRadius, Mathf.Max(0f, bendLimit - angle) / Step);
                float mid = angle + k * Step * .5f;
                angle += k * Step;
                forward += Mathf.Cos(mid) * Step;
                height += Mathf.Sin(mid) * Step;
                rings.Add(new Ring { Forward = forward, Height = height, Angle = angle });
            }
        }

        private static float RollRadius(float s, float length) => Mathf.Sqrt(27.4f + Mathf.Max(0f, length - s) * .394f);

        // 직선 n·p = c의 한쪽만 남긴다 (side 1 = 큰 쪽, -1 = 작은 쪽)
        private static void Cut(List<Vector2> source, List<Vector2> result, Vector2 n, float c, float side)
        {
            result.Clear();
            for (int i = 0; i < source.Count; i++)
            {
                Vector2 p = source[i], q = source[(i + 1) % source.Count];
                float a = (Vector2.Dot(p, n) - c) * side, b = (Vector2.Dot(q, n) - c) * side;
                if (a >= 0f) result.Add(p);
                if (a * b < 0f) result.Add(Vector2.Lerp(p, q, a / (a - b)));
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (shot == null) return;

            if (peel <= 0f)
            {
                AddSheet(vh);
                return;
            }

            float amount = Ease(peel);
            float edge = Mathf.LerpUnclamped(Height + 1f, HeadLeft, amount);
            float slope = Mathf.Atan((edge - HeadLeft) / Bend);
            var n = new Vector2(Mathf.Sin(slope), Mathf.Cos(slope));
            float fold = Width * n.x + edge * n.y;
            float length = Width * n.x + Height * n.y - fold;
            if (length <= .5f)
            {
                AddSheet(vh);
                return;
            }

            // 아직 붙어 있는 부분
            clipA.Clear();
            clipA.Add(new Vector2(-Margin, -Margin));
            clipA.Add(new Vector2(Width + Margin, -Margin));
            clipA.Add(new Vector2(Width + Margin, Height + Margin));
            clipA.Add(new Vector2(-Margin, Height + Margin));
            Cut(clipA, clipB, n, fold + .3f, -1f);
            AddPolygon(vh, clipB, clipB, 0, clipB.Count, false, Color.white);

            BuildStrips(amount, n, fold, length);
            AddShadow(vh);
            foreach (Strip s in strips) AddPolygon(vh, points, placedPoints, s.First, s.Count, !s.Front, s.Tint);
        }

        private void BuildStrips(float amount, Vector2 n, float fold, float length)
        {
            BuildRings(amount, length);
            strips.Clear();
            points.Clear();
            placedPoints.Clear();
            shadow.Clear();
            var center = new Vector2(Width * .5f, Height * .5f);

            for (int j = 0; j + 1 < rings.Count; j += Stride)
            {
                Ring a = rings[j], b = rings[Mathf.Min(j + Stride, rings.Count - 1)];
                float d0 = j * Step, d1 = d0 + Stride * Step;
                float c = (b.Forward - a.Forward) / (d1 - d0);
                float height = (a.Height + b.Height) * .5f, angle = (a.Angle + b.Angle) * .5f;
                float overlap = Mathf.Min(Stride * Step * 2f, .35f / Mathf.Max(.05f, Mathf.Abs(c)));

                clipA.Clear();
                clipA.Add(Vector2.zero);
                clipA.Add(new Vector2(Width, 0f));
                clipA.Add(new Vector2(Width, Height - Corner));
                clipA.Add(new Vector2(Width - Corner, Height));
                clipA.Add(new Vector2(0f, Height));
                Cut(clipA, clipB, n, fold + d0 - (j > 0 ? overlap : 0f), 1f);
                Cut(clipB, clipA, n, fold + d1 + overlap, -1f);
                if (clipA.Count < 3) continue;

                float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                float light = Mathf.Min(1f, .6f + .4f * Mathf.Abs(cos) + .16f * (cos > 0f ? -sin : sin));
                float near = 905f / (905f - height);
                int first = points.Count;
                foreach (Vector2 p in clipA)
                {
                    float d = Vector2.Dot(p, n) - fold;
                    Vector2 q = p + n * (a.Forward + (d - d0) * c - d);
                    points.Add(p);
                    placedPoints.Add(center + (q - center) * near);
                    if (j % (Stride * 4) == 0) shadow.Add(q + new Vector2(height * .12f, height * .42f));
                }
                byte v = (byte)Mathf.RoundToInt(light * 255f);
                strips.Add(new Strip { First = first, Count = clipA.Count, Height = height, Front = angle < 1.15f, Tint = new Color32(v, v, v, 255) });
            }
            strips.Sort((x, y) => x.Height.CompareTo(y.Height));
        }

        // =============================
        // 그리기
        // =============================

        // 커지는 중: 목록의 메모지와 같은 자리·기울기에서 시작한다
        private void AddSheet(VertexHelper vh)
        {
            clipA.Clear();
            clipB.Clear();
            clipA.Add(new Vector2(-Margin, -Margin));
            clipA.Add(new Vector2(Width + Margin, -Margin));
            clipA.Add(new Vector2(Width + Margin, Height + Margin));
            clipA.Add(new Vector2(-Margin, Height + Margin));

            float size = Mathf.Lerp(1f / Scale, 1f, zoom);
            Vector2 corner = Vector2.Lerp(from, Vector2.zero, zoom);
            float rad = tilt * (1f - zoom) * Mathf.Deg2Rad, cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            foreach (Vector2 p in clipA)
            {
                var d = new Vector2(p.x - Width * .5f, p.y);
                clipB.Add(corner + size * new Vector2(d.x * cos - d.y * sin + Width * .5f, d.x * sin + d.y * cos));
            }
            AddPolygon(vh, clipA, clipB, 0, 4, false, Color.white);
        }

        private void AddPolygon(VertexHelper vh, List<Vector2> paper, List<Vector2> place, int first, int count, bool back, Color32 tint)
        {
            int start = vh.currentVertCount;
            for (int i = first; i < first + count; i++)
            {
                Vector2 uv = new Vector2(
                    (paper[i].x + Margin) / ((Width + Margin * 2f) * 2f) + (back ? .5f : 0f),
                    1f - (paper[i].y + Margin) / (Height + Margin * 2f));
                vh.AddVert(ToLocal(place[i]), tint, uv);
            }
            for (int i = 2; i < count; i++) vh.AddTriangle(start, start + i - 1, start + i);
        }

        // 말린 종이 아래 그림자: 띠를 감싸는 윤곽을 가장자리로 갈수록 흐리게
        private void AddShadow(VertexHelper vh)
        {
            BuildHull();
            if (hull.Count < 3) return;

            var middle = Vector2.zero;
            foreach (Vector2 p in hull) middle += p;
            middle /= hull.Count;

            // 뒷면 그림의 한가운데는 불투명하므로, 색을 거의 0으로 곱해 어두운 색으로 쓴다
            var uv = new Vector2(.75f, .5f);
            var dark = new Color32(70, 32, 18, 88);
            var clear = new Color32(70, 32, 18, 0);
            int start = vh.currentVertCount;
            vh.AddVert(ToLocal(middle), dark, uv);
            foreach (Vector2 p in hull)
            {
                Vector2 dir = (p - middle).normalized;
                vh.AddVert(ToLocal(p - dir * 3f), dark, uv);
                vh.AddVert(ToLocal(p + dir * 6f), clear, uv);
            }
            for (int i = 0; i < hull.Count; i++)
            {
                int a = start + 1 + i * 2, b = start + 1 + (i + 1) % hull.Count * 2;
                vh.AddTriangle(start, a, b);
                vh.AddTriangle(a, a + 1, b + 1);
                vh.AddTriangle(a, b + 1, b);
            }
        }

        private void BuildHull()
        {
            hull.Clear();
            if (shadow.Count < 3) return;
            shadow.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            for (int pass = 0; pass < 2; pass++)
            {
                int floor = hull.Count + 1;
                for (int k = 0; k < shadow.Count; k++)
                {
                    Vector2 p = shadow[pass == 0 ? k : shadow.Count - 1 - k];
                    while (hull.Count > floor && Cross(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0f) hull.RemoveAt(hull.Count - 1);
                    hull.Add(p);
                }
                hull.RemoveAt(hull.Count - 1);
            }
        }

        private static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        private Vector3 ToLocal(Vector2 p)
        {
            Rect r = rectTransform.rect;
            return new Vector3(r.xMin + p.x, r.yMax - p.y);
        }
    }
}
