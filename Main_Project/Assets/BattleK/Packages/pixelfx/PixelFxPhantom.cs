using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

// 환영을 그리는 도구: 유닛을 보이지 않게 복사해 원하는 모션의 원하는 순간으로 세우고 (Puppet),
// 조각들을 한 장에 모아 그린 뒤 (Shot), 빛의 병사로 칠해 화면에 놓음 (Quad)
public static class PixelFxPhantom
{
    public const float Px = 0.7f / 32f;      // 시트 1px의 월드 크기
    public const float Feet = -0.25f;        // 유닛 기준점에서 발밑
    private const float Texel = 0.0175f;     // 유닛 도트 한 칸
    private const int W = 128, H = 96;
    private const float Below = 0.26f;       // 발밑 아래로 담는 높이

    private static readonly int MainTex = Shader.PropertyToID("_MainTex"), ColorId = Shader.PropertyToID("_Color"),
        RampId = Shader.PropertyToID("_Ramp"), LookId = Shader.PropertyToID("_Look"), ShapeId = Shader.PropertyToID("_Shape"), ModeId = Shader.PropertyToID("_Mode");

    private static readonly Dictionary<Sprite, Mesh> Meshes = new();
    private static Mesh _quad;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        Meshes.Clear();
        _quad = null;
    }

    private static Mesh MeshOf(Sprite s)
    {
        if (Meshes.TryGetValue(s, out var m) && m) return m;
        m = new Mesh { name = s.name, hideFlags = HideFlags.HideAndDontSave };
        m.vertices = System.Array.ConvertAll(s.vertices, v => (Vector3)v);
        m.uv = s.uv;
        m.triangles = System.Array.ConvertAll(s.triangles, t => (int)t);
        return Meshes[s] = m;
    }

    private static Mesh QuadMesh()
    {
        if (_quad) return _quad;
        var w = W * Texel * 0.5f;
        var top = H * Texel - Below;
        _quad = new Mesh { name = "pixelfx-phantom", hideFlags = HideFlags.HideAndDontSave };
        _quad.vertices = new[] { new Vector3(-w, -Below), new Vector3(w, -Below), new Vector3(w, top), new Vector3(-w, top) };
        _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        _quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        return _quad;
    }

    // 유닛 그림 한 장
    public class Shot
    {
        public readonly RenderTexture Texture = new(W, H, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point, name = "pixelfx-phantom" };
        private readonly CommandBuffer _cmd = new() { name = "pixelfx phantom" };
        private readonly MaterialPropertyBlock _block = new();

        // feet는 그 유닛의 발밑 (월드)
        public void Draw(IEnumerable<SpriteRenderer> parts, Vector3 feet, Material part)
        {
            _cmd.Clear();
            _cmd.SetRenderTarget(Texture);
            _cmd.ClearRenderTarget(false, true, Color.clear);
            var w = W * Texel * 0.5f;
            _cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(-w, w, -Below, H * Texel - Below, -10f, 10f));
            foreach (var sr in parts)
            {
                if (!sr || !sr.sprite || !sr.enabled || !sr.gameObject.activeInHierarchy || sr.color.a <= 0.01f) continue;
                var m = Matrix4x4.Translate(-feet) * sr.transform.localToWorldMatrix * Matrix4x4.Scale(new Vector3(sr.flipX ? -1f : 1f, sr.flipY ? -1f : 1f, 1f));
                m.m23 = 0f;
                _block.SetTexture(MainTex, sr.sprite.texture);
                _block.SetColor(ColorId, sr.color);
                _cmd.DrawMesh(MeshOf(sr.sprite), m, part, 0, 0, _block);
            }
            var active = RenderTexture.active;
            Graphics.ExecuteCommandBuffer(_cmd);
            RenderTexture.active = active;
        }

        public void Dispose()
        {
            _cmd.Release();
            Texture.Release();
            Object.Destroy(Texture);
        }
    }

    // 화면에 놓는 그림. up 발부터 드러난 만큼 (1.1이면 전부), keep 남은 만큼, white 하얗게
    public class Quad
    {
        private readonly GameObject _go;
        private readonly MeshRenderer _mr;
        private readonly MaterialPropertyBlock _block = new();

        public Quad(Transform parent, Material mat, Vector4[] ramp, bool rim)
        {
            _go = new GameObject("pixelfx-phantom");
            _go.transform.SetParent(parent, false);
            _go.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
            _mr = _go.AddComponent<MeshRenderer>();
            _mr.sharedMaterial = mat;
            _mr.shadowCastingMode = ShadowCastingMode.Off;
            _mr.receiveShadows = false;
            _mr.enabled = false;
            _block.SetVectorArray(RampId, ramp);
            _block.SetVector(ShapeId, new Vector4(Below / (H * Texel), H * Texel / Px, 0f, 0f));
            _block.SetFloat(ModeId, rim ? 1f : 0f);
        }

        public void Show(Texture tex, Vector3 feet, int order, float alpha, float up = 2f, float keep = 2f, float white = 0f)
        {
            _mr.enabled = alpha > 0.01f && up > 0f && keep > 0f;
            if (!_mr.enabled) return;
            _go.transform.position = feet;
            _mr.sortingOrder = order;
            _block.SetTexture(MainTex, tex);
            _block.SetVector(LookId, new Vector4(up, keep, white, alpha));
            _mr.SetPropertyBlock(_block);
        }

        public void Hide() => _mr.enabled = false;
        public float Scale { set => _go.transform.localScale = new Vector3(value, value, 1f); }
    }

    // 유닛 그림의 보이지 않는 복사본. 원하는 모션의 원하는 순간으로 세움
    public class Puppet
    {
        public readonly SpriteRenderer[] Parts;
        private readonly GameObject _holder;
        private readonly Transform[] _bones, _source;
        private readonly Animator _anim;
        private PlayableGraph _graph;
        private readonly AnimationPlayableOutput _output;
        private readonly Dictionary<AnimationClip, AnimationClipPlayable> _clips = new();
        private readonly AnimationClip _rest;
        private readonly Transform _owner;

        public Puppet(Transform owner, Animator visual, AnimationClip rest)
        {
            _owner = owner;
            _rest = rest;
            _holder = new GameObject("pixelfx-puppet");
            _holder.SetActive(false); // 복사본의 스크립트가 깨어나기 전에 떼어 냄
            var rel = owner.InverseTransformPoint(visual.transform.position);
            var go = Object.Instantiate(visual.gameObject, _holder.transform, false);
            _source = visual.GetComponentsInChildren<Transform>(true);
            _bones = go.GetComponentsInChildren<Transform>(true);
            foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(c);
            foreach (var c in go.GetComponentsInChildren<Collider2D>(true)) Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
            Vector3 a = visual.transform.lossyScale, b = owner.lossyScale;
            go.transform.localPosition = rel;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(a.x / b.x, a.y / b.y, 1f);
            _anim = go.GetComponent<Animator>();
            _anim.runtimeAnimatorController = null;
            _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _anim.applyRootMotion = false;
            _anim.speed = 1f;
            _anim.enabled = true;
            _holder.SetActive(true);

            Parts = go.GetComponentsInChildren<SpriteRenderer>(true).Where(r => !IsShadow(r.transform)).OrderBy(r => r.sortingOrder).ToArray();
            _graph = PlayableGraph.Create("pixelfx-puppet");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _output = AnimationPlayableOutput.Create(_graph, "pose", _anim);
            _graph.Play();
        }

        public static bool IsShadow(Transform t) => t.name.StartsWith("Shadow");

        // 발밑 (Shot.Draw에 넘김)
        public Vector3 FeetPosition => new(0f, Feet, 0f);

        public void Pose(AnimationClip clip, float time, float dir)
        {
            var s = _owner.lossyScale;
            _holder.transform.localScale = new Vector3(Mathf.Abs(s.x) * -dir, s.y, 1f); // 유닛은 x 스케일이 음수면 오른쪽을 봄
            Sample(_rest, 0f); // 모든 뼈를 기본 자세로 돌려놓고
            if (clip && clip != _rest) Sample(clip, time);
            else if (time > 0f) Sample(_rest, time);
        }

        private void Sample(AnimationClip clip, float time)
        {
            if (!clip) return;
            if (!_clips.TryGetValue(clip, out var p))
            {
                p = AnimationClipPlayable.Create(_graph, clip);
                p.SetApplyFootIK(false);
                _clips[clip] = p;
            }
            _output.SetSourcePlayable(p);
            p.SetTime(clip.isLooping ? Mathf.Repeat(time, clip.length) : Mathf.Clamp(time, 0f, clip.length - 0.001f));
            _graph.Evaluate();
        }

        // 지금 자세를 진짜 유닛에게 (Animator가 쓴 뒤에 덮음, 다음 프레임이면 저절로 풀림)
        public void CopyToSource()
        {
            for (var i = 1; i < _bones.Length && i < _source.Length; i++)
            {
                if (!_source[i] || !_bones[i]) continue;
                _source[i].localPosition = _bones[i].localPosition;
                _source[i].localRotation = _bones[i].localRotation;
                _source[i].localScale = _bones[i].localScale;
            }
        }

        public void Dispose()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (_holder) Object.Destroy(_holder);
        }
    }
}
