using System.Collections.Generic;
using UnityEngine;

namespace BattleK.Scripts.AI
{
    public static class BattleThreatRegistry
    {
        public readonly struct ThreatZone
        {
            public readonly Vector2 Center;
            public readonly Vector2 HalfSize;
            public readonly float Radius;
            public readonly bool IsBox;
            public readonly int SourceLayer;
            public readonly float ExpireTime;
            public readonly Transform TrackedTransform;
            public readonly Vector2 LocalOffset;
            public readonly bool HasTrackedTransform;

            public ThreatZone(Vector2 center, Vector2 halfSize, int sourceLayer, float expireTime, Transform trackedTransform = null, Vector2 localOffset = default)
            {
                Center = center;
                HalfSize = halfSize;
                Radius = Mathf.Max(halfSize.x, halfSize.y);
                IsBox = true;
                SourceLayer = sourceLayer;
                ExpireTime = expireTime;
                TrackedTransform = trackedTransform;
                LocalOffset = localOffset;
                HasTrackedTransform = trackedTransform != null;
            }

            public ThreatZone(Vector2 center, float radius, int sourceLayer, float expireTime, Transform trackedTransform = null, Vector2 localOffset = default)
            {
                Center = center;
                HalfSize = Vector2.zero;
                Radius = radius;
                IsBox = false;
                SourceLayer = sourceLayer;
                ExpireTime = expireTime;
                TrackedTransform = trackedTransform;
                LocalOffset = localOffset;
                HasTrackedTransform = trackedTransform != null;
            }

            public bool IsExpired(float now)
            {
                if (ExpireTime <= now) return true;
                return HasTrackedTransform && (!TrackedTransform || !TrackedTransform.gameObject.activeInHierarchy);
            }

            public Vector2 GetCenter()
            {
                if (!HasTrackedTransform || !TrackedTransform) return Center;
                var rotatedOffset = (Vector2)(TrackedTransform.rotation * (Vector3)LocalOffset);
                return (Vector2)TrackedTransform.position + rotatedOffset;
            }
        }

        private static readonly List<ThreatZone> Zones = new();

        public static void RegisterBox(Vector2 center, Vector2 size, int sourceLayer, float duration)
        {
            if (size.x <= 0f || size.y <= 0f || duration <= 0f) return;
            PruneExpired(Time.time);
            Zones.Add(new ThreatZone(center, size * 0.5f, sourceLayer, Time.time + duration));
        }

        public static void RegisterTrackedBox(Transform target, Vector2 localOffset, Vector2 size, int sourceLayer, float duration)
        {
            if (!target || size.x <= 0f || size.y <= 0f || duration <= 0f) return;
            PruneExpired(Time.time);
            Zones.Add(new ThreatZone(target.position, size * 0.5f, sourceLayer, Time.time + duration, target, localOffset));
        }

        public static void Register(Vector2 center, float radius, int sourceLayer, float duration)
        {
            if (radius <= 0f || duration <= 0f) return;
            PruneExpired(Time.time);
            Zones.Add(new ThreatZone(center, radius, sourceLayer, Time.time + duration));
        }

        public static void RegisterTracked(Transform target, Vector2 localOffset, float radius, int sourceLayer, float duration)
        {
            if (!target || radius <= 0f || duration <= 0f) return;
            PruneExpired(Time.time);
            Zones.Add(new ThreatZone(target.position, radius, sourceLayer, Time.time + duration, target, localOffset));
        }

        public static void Clear()
        {
            Zones.Clear();
        }

        public static bool TryGetEscape(Vector2 position, int unitLayer, float padding, out Vector2 escapeDir, out Vector2 dangerCenter, out float dangerRadius)
        {
            escapeDir = Vector2.zero;
            dangerCenter = Vector2.zero;
            dangerRadius = 0f;

            var now = Time.time;
            PruneExpired(now);

            var found = false;
            var bestScore = float.PositiveInfinity;
            var combinedPush = Vector2.zero;

            for (var i = 0; i < Zones.Count; i++)
            {
                var zone = Zones[i];
                if (zone.SourceLayer == unitLayer) continue;

                if (!TryComputeZoneEscape(zone, position, padding, out var dir, out var remainingDist)) continue;

                found = true;
                combinedPush += dir * (1f + Mathf.Clamp01(remainingDist));

                if (remainingDist < bestScore)
                {
                    bestScore = remainingDist;
                    dangerCenter = zone.GetCenter();
                    dangerRadius = zone.Radius;
                }
            }

            if (!found) return false;

            escapeDir = combinedPush.sqrMagnitude > 0.0001f ? combinedPush.normalized : Vector2.up;
            return true;
        }

        private static bool TryComputeZoneEscape(in ThreatZone zone, Vector2 position, float padding, out Vector2 escapeDir, out float remainingDist)
        {
            var local = position - zone.GetCenter();

            if (zone.IsBox)
            {
                var halfX = zone.HalfSize.x + padding;
                var halfY = zone.HalfSize.y + padding;
                var penX = halfX - Mathf.Abs(local.x);
                var penY = halfY - Mathf.Abs(local.y);

                if (penX < 0f || penY < 0f)
                {
                    escapeDir = Vector2.zero;
                    remainingDist = 0f;
                    return false;
                }

                // 직사각형 구역 기준으로 가장 짧은 탈출 축 선택
                if (penX < penY)
                {
                    var signX = local.x >= 0f ? 1f : -1f;
                    escapeDir = new Vector2(signX, 0f);
                    remainingDist = penX;
                }
                else
                {
                    // Y축이 더 짧거나 같을 때: 중심과 같은 높이(Δy ≈ 0)면 경기장 중앙(-1.8) 쪽으로 탈출
                    var signY = Mathf.Abs(local.y) > 0.05f
                        ? (local.y >= 0f ? 1f : -1f)
                        : (position.y > -1.8f ? -1f : 1f);
                    escapeDir = new Vector2(0f, signY);
                    remainingDist = penY;
                }

                return true;
            }

            var triggerRadius = zone.Radius + padding;
            var distSqr = local.sqrMagnitude;
            if (distSqr > triggerRadius * triggerRadius)
            {
                escapeDir = Vector2.zero;
                remainingDist = 0f;
                return false;
            }

            var dist = Mathf.Sqrt(distSqr);
            remainingDist = triggerRadius - dist;
            if (dist > 0.001f)
            {
                escapeDir = local / dist;
            }
            else
            {
                escapeDir = new Vector2(0f, position.y > -1.8f ? -1f : 1f);
            }

            return true;
        }

        private static void PruneExpired(float now)
        {
            for (var i = Zones.Count - 1; i >= 0; i--)
            {
                if (Zones[i].IsExpired(now))
                {
                    Zones.RemoveAt(i);
                }
            }
        }

#if UNITY_EDITOR
        public static void DrawGizmos()
        {
            if (Zones.Count == 0) return;

            var now = Time.time;
            var prevColor = Gizmos.color;

            for (var i = 0; i < Zones.Count; i++)
            {
                var zone = Zones[i];
                if (zone.IsExpired(now)) continue;

                var zoneCenter = zone.GetCenter();
                var center = new Vector3(zoneCenter.x, zoneCenter.y, 0f);
                if (zone.IsBox)
                {
                    var size = new Vector3(zone.HalfSize.x * 2f, zone.HalfSize.y * 2f, 0.1f);
                    Gizmos.color = new Color(1f, 0.15f, 0.15f, 0.22f);
                    Gizmos.DrawCube(center, size);
                    Gizmos.color = new Color(1f, 0.15f, 0.15f, 0.9f);
                    Gizmos.DrawWireCube(center, size);
                }
                else
                {
                    Gizmos.color = new Color(1f, 0.15f, 0.15f, 0.22f);
                    Gizmos.DrawSphere(center, zone.Radius);
                    Gizmos.color = new Color(1f, 0.15f, 0.15f, 0.9f);
                    Gizmos.DrawWireSphere(center, zone.Radius);
                }
            }

            Gizmos.color = prevColor;
        }
#endif
    }
}
