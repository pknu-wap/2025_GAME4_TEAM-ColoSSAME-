using UnityEngine;

// 배경을 잠깐 어둡게 (유닛과 이펙트는 그대로). 붙어 있는 동안 계속 어둡고, 떼거나 꺼지면 서서히 밝아짐
public class PixelFxDim : MonoBehaviour
{
    public float strength = 0.42f;

    private void Update() => Keep(strength);

    private static Layer _layer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLayer() => _layer = null;

    // 매 프레임 부르는 동안만 어두움 (여러 명이 같이 불러도 한 겹)
    public static void Keep(float strength)
    {
        if (!_layer) _layer = new GameObject("pixelfx-dim").AddComponent<Layer>();
        _layer.Want = Mathf.Max(_layer.Until > Time.time ? _layer.Want : 0f, strength);
        _layer.Until = Time.time + 0.1f;
    }

    private class Layer : MonoBehaviour
    {
        public float Want, Until;
        private static Sprite _white;
        private SpriteRenderer _sr;
        private float _now;

        private void Awake()
        {
            if (!_white)
            {
                var t = Texture2D.whiteTexture;
                _white = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), t.width);
                _white.hideFlags = HideFlags.HideAndDontSave;
            }
            _sr = gameObject.AddComponent<SpriteRenderer>();
            (_sr.sprite, _sr.sortingOrder, _sr.color) = (_white, 1, Color.clear);
        }

        private void LateUpdate()
        {
            var want = Time.time < Until ? Want : 0f;
            _now = Mathf.MoveTowards(_now, want, Time.deltaTime * (want > _now ? 1.1f : 0.95f));
            if (_now <= 0f && want <= 0f) { Destroy(gameObject); return; }
            _sr.color = new Color(0.086f, 0.05f, 0.157f, _now);
            var cam = Camera.main;
            if (!cam) return;
            var h = cam.orthographicSize * 2f + 1f; // 흔들려도 가장자리가 안 보이게
            transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 0f);
            transform.localScale = new Vector3(h * cam.aspect + 1f, h, 1f);
        }
    }
}
