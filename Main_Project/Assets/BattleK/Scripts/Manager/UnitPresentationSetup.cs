using BattleK.Scripts.Data.Type;
using Pathfinding;
using UnityEngine;

namespace BattleK.Scripts.Manager
{
    public class UnitPresentationSetup
    {
        private readonly string _playerLayerName;
        private readonly string _enemyLayerName;

        public UnitPresentationSetup(string playerLayerName, string enemyLayerName)
        {
            _playerLayerName = playerLayerName;
            _enemyLayerName = enemyLayerName;
        }

        public void Apply(GameObject go, UnitSpawnRequest req)
        {
            go.SetActive(false);

            var layerName = req.isPlayer ? _playerLayerName : _enemyLayerName;
            var layerIndex = LayerMask.NameToLayer(layerName);
            SetLayerRecursively(go, layerIndex);

            var scale = go.transform.localScale;
            scale.x = req.faceLeft ? -Mathf.Abs(scale.x) : Mathf.Abs(scale.x);
            go.transform.localScale = scale;

            go.transform.localPosition = req.startPos;

            go.SetActive(true);

            var worldPos = go.transform.position;
            if (go.TryGetComponent<Rigidbody2D>(out var rb))
            {
                rb.position = worldPos;
                rb.velocity = Vector2.zero;
            }
            if (go.TryGetComponent<AIPath>(out var aiPath))
            {
                aiPath.Teleport(worldPos, true);
            }
        }

        private void SetLayerRecursively(GameObject obj, int layer)
        {
            if (!obj) return;
            obj.layer = layer;
            foreach (Transform child in obj.transform)
                SetLayerRecursively(child.gameObject, layer);
        }
    }
}