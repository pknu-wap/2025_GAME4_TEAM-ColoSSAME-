using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BattleK.Scripts.AI.Skill.Base.Logic.ColliderLogics;
using BattleK.Scripts.AI.Skill.Base.Logic.ExecuteLogic;
using BattleK.Scripts.AI.Skill.Base.Logic.LogicBase;
using BattleK.Scripts.AI.Skill.Base.Logic.Ski;
using BattleK.Scripts.AI.Attack;
using BattleK.Scripts.Manager;
using BattleK.Scripts.Utils;
using UnityEngine;

namespace BattleK.Scripts.AI.Skill.Base
{
    [CreateAssetMenu(fileName = "NewSkill", menuName = "BattleK/Skill/GeneralSkill")]
    public sealed class SkillSO : ScriptableObject
    {
        public enum SpawnPosition { Owner, Target, OwnerMiddle, OwnerFront }
        public enum AlignmentMode { Any, YBand, Angle }
        public enum TargetingType { Enemy, Ally, None }

        private readonly struct SpriteFadeTarget
        {
            public readonly SpriteRenderer Renderer;
            public readonly Color BaseColor;

            public SpriteFadeTarget(SpriteRenderer renderer, Color baseColor)
            {
                Renderer = renderer;
                BaseColor = baseColor;
            }
        }
        
        [Header("Targeting Settings")]
        public TargetingType TargetType;
        [SerializeReference, SelectableReference]
        public List<IConditionLogic> ExecutionCondition = new();
        
        [Header("Basic Settings")]
        public string SkillName;
        public int InternalPriority;
        public int SkillLevel = 1;

        [Header("UI Settings")]
        public Sprite Icon;
        [TextArea(2, 5)] public string Description;

        [Header("전투 효과음")]
        [Tooltip("시전 시작 시 선딜레이 전에 한 번 재생합니다.")]
        public AudioClip CastSound;
    
        [Header("Skill Prefab Settings")]
        public GameObject SkillPrefab;
        [Min(0f)] public float SkillPrefabScale = 1f;
        public bool FlipSkillPrefabByOwnerFacing;
        public bool FollowSkillPrefab;
        [Min(1)] public int SkillPrefabSpawnCount = 1;
        [Min(0f)] public float SkillPrefabSpawnInterval;

        [Header("Windup Prefab Settings")]
        public GameObject WindupPrefab;
        public SpawnPosition WindupSpawnAt;
        [Min(0f)] public float WindupPrefabScale = 1f;
        public bool FlipWindupPrefabByOwnerFacing;
        public bool FadeWindupPrefab = true;
        [Min(0f)] public float WindupFadeInTime = 0.15f;
        [Min(0f)] public float WindupFadeOutTime = 0.15f;
        
        [Header("Combat Config")]
        public float Cooldown;
        public Vector2 SkillArea;
        [Min(0)] public int MaxHitTargets;
        [Min(0f)] public float OwnerFrontDistance = 1f;
        public SpawnPosition SpawnAt;

        [Header("Attack Alignment")]
        public AlignmentMode AlignmentType = AlignmentMode.Any;
        [Min(0f)] public float MaxYOffset = 0.4f;                 // YBand: 위/아래 공통 Y 허용 오차
        [Range(0f, 180f)] public float UpAngle = 30f;             // Angle: 정면 기준 위쪽 허용 각도
        [Range(0f, 180f)] public float DownAngle = 30f;           // Angle: 정면 기준 아래쪽 허용 각도
        public bool RequireFacingTarget = true;
        
        [Header("Timing Settings")]
        public float WindupTime;    // 선딜레이
        public float ActiveTime;    // 실행유지 시간
        public float RecoveryTime;  // 후딜레이
        
        [Header("Skill Logics")]
        [SerializeReference, SelectableReference]
        public List<ISkillLogic> SkillLogics = new ();

        [Header("Animation Config")]
        public int AnimationIndex;

        [Header("Close BackStep")]
        [Min(0f)] public float BackStepIfCloserThan; // 0이면 안 씀. 대상이 이 거리보다 가까우면 선딜 동안 한 번 뒤로 물러난 뒤 시전
        [Min(0f)] public float BackStepDistance = 1.2f;
        [Min(0.01f)] public float BackStepDuration = 0.2f;
        public GameObject BackStepPrefab; // 물러나는 동안 시전자에게 붙는 연출

        [Header("AI Tactical Judgment")]
        [Tooltip("다수기·장판기 등 최대 이득 시점을 기다렸다 사용할 스킬인지 여부")]
        public bool UseTacticalTiming;
        [Tooltip("예상 적중 수 계산 및 위험 구역 회피에 사용할 실제 효과 반경 (0이면 미지정)")]
        [Min(0f)] public float EvaluateRadius;
        [Tooltip("즉시 발동할 목표 적중 수 (0이면 MaxHitTargets 기준 사용)")]
        [Min(0)] public int IdealHitTargets;
        [Tooltip("목표 적중 수 미만일 때 발동을 미루는 최대 대기 시간(초)")]
        [Min(0f)] public float MaxHoldTime = 1.5f;
        [Tooltip("시전 시 적이 회피할 위험 구역(광역기·장판기)으로 등록할지 여부")]
        public bool IsAvoidableHazard;

        public void ExecuteSkill(StaticAICore owner, Transform target)
        {
            PlayCastSound();
            var activeTime = GetSkillActiveTime();
            var spawnCount = GetSkillPrefabSpawnCount();
            for (var i = 0; i < spawnCount; i++)
            {
                SpawnSkillPrefab(owner, target, activeTime);
            }
        }

        private GameObject SpawnSkillPrefab(
            StaticAICore owner,
            Transform target,
            float activeTime,
            Vector3? lockedSpawnPos = null,
            bool trackThreat = false)
        {
            if (!SkillPrefab) return null;
            var spawnRot = owner.transform.rotation;
            var spawnPos = lockedSpawnPos ?? GetSpawnPosition(owner, target, SpawnAt);

            var instance = PrefabPoolManager.Instance ? PrefabPoolManager.Instance.Spawn(SkillPrefab, spawnPos, spawnRot) : Instantiate(SkillPrefab, spawnPos, spawnRot);
            ApplySkillPrefabScale(instance);
            var processors = instance.GetComponents<LogicProcessor>();
            
            Vector2 direction = Vector2.zero;
            if (target != null)
            {
                direction = ((Vector2)(target.position - spawnPos)).normalized;
            }

            var movement = instance.GetComponent<ProjectileBase>();
            if (movement)
            {
                movement.Init(direction);
            }

            // 프로세서 없이 직접 맞히는 회오리(척후병 궁극기)는 시전자를 알아야 데미지를 줌
            if (instance.TryGetComponent<TornadoHitLogic>(out var tornado))
            {
                tornado.Init(owner);
            }

            ApplyOwnerFacingFlip(instance, owner, FlipSkillPrefabByOwnerFacing);

            if (trackThreat && owner && activeTime > 0f)
            {
                RegisterTrackedThreatZone(owner, instance, activeTime);
            }
       
            LayerMask targetMask = TargetType switch
            {
                TargetingType.Enemy => owner.TargetLayer,
                TargetingType.Ally => (1 << owner.gameObject.layer),
                _ => 0
            };

            // 선딜 시작 시점에 착탄 지점을 고정한 범위 스킬은 대상 추적을 끄고 고정 지점에서 발동시킨다.
            var effectiveTarget = lockedSpawnPos.HasValue ? null : target;
            foreach (var p in processors)
            {
                p.Initialize(owner, SkillLogics, activeTime, targetMask, effectiveTarget, spawnPos, MaxHitTargets);
                p.StartProcess();
            }

            if (processors.Length == 0)
            {
                var releaser = instance.GetComponent<PooledLifetime>() ?? instance.AddComponent<PooledLifetime>();
                releaser.ReturnAfter(activeTime);
            }

            return instance;
        }
        
        public IEnumerator ExecuteSkillRoutine(StaticAICore owner, Transform target)
        {
            PlayCastSound();
            var stepEnd = StartBackStep(owner, target);

            var activeTime = GetSkillActiveTime();
            var isHazard = CanRegisterThreatZone();
            var isProjectile = HasProjectileMovement();
            var lockTargetPosition = isHazard && !isProjectile && SpawnAt == SpawnPosition.Target;
            Vector3? lockedSpawnPos = lockTargetPosition
                ? GetSpawnPosition(owner, target, SpawnAt)
                : (Vector3?)null;

            if (isHazard && WindupTime <= 0f && !isProjectile && activeTime > 0f && owner)
            {
                RegisterThreatZone(owner, target, SpawnAt, activeTime, lockedSpawnPos);
            }

            if (WindupTime > 0f)
            {
                if (isHazard && owner)
                {
                    var windupHazardDuration = isProjectile ? WindupTime : WindupTime + activeTime;
                    RegisterThreatZone(owner, target, SpawnAt, windupHazardDuration, lockedSpawnPos);
                }

                yield return PlayWindup(owner, target, WindupTime);
            }

            if (Time.time < stepEnd)
                yield return new WaitForSeconds(stepEnd - Time.time);

            yield return SpawnSkillPrefabsRoutine(owner, target, lockedSpawnPos, isHazard && isProjectile);
            yield return new WaitForSeconds(RecoveryTime);
        }

        private void PlayCastSound()
        {
            if (CastSound && SoundManager.Instance)
                SoundManager.Instance.PlaySkillSound(CastSound);
        }

        // 대상이 가까우면 선딜과 같이 뒤로 물러남 (시전마다 한 번). 끝나는 시각을 돌려줌
        private float StartBackStep(StaticAICore owner, Transform target)
        {
            if (BackStepIfCloserThan <= 0f || !owner || !target) return 0f;
            Vector2 away = owner.transform.position - target.position;
            if (away.magnitude >= BackStepIfCloserThan) return 0f;
            if (away.sqrMagnitude < 0.0001f) away = owner.transform.localScale.x < 0f ? Vector2.left : Vector2.right;

            if (BackStepPrefab)
            {
                var fx = Instantiate(BackStepPrefab, owner.transform.position, Quaternion.identity, owner.transform);
                Destroy(fx, BackStepDuration + 1f);
            }
            owner.StartCoroutine(BackStepRoutine(owner, away.normalized * BackStepDistance));
            return Time.time + BackStepDuration;
        }

        private IEnumerator BackStepRoutine(StaticAICore owner, Vector2 offset)
        {
            var from = owner.transform.position;
            var to = from + (Vector3)offset;
            for (var t = 0f; t < BackStepDuration && owner; t += Time.deltaTime)
            {
                var k = t / BackStepDuration;
                owner.transform.position = Vector3.Lerp(from, to, 1f - (1f - k) * (1f - k));
                if (owner.Rigidbody) owner.Rigidbody.velocity = Vector2.zero;
                yield return null;
            }
            if (!owner) yield break;
            owner.transform.position = to;
            if (owner.Rigidbody) owner.Rigidbody.velocity = Vector2.zero;
        }

        private IEnumerator PlayWindup(StaticAICore owner, Transform target, float duration)
        {
            if (!WindupPrefab)
            {
                yield return new WaitForSeconds(duration);
                yield break;
            }

            var position = GetSpawnPosition(owner, target, WindupSpawnAt);
            var rotation = owner.transform.rotation;
            var pool = PrefabPoolManager.Instance;
            var instance = pool
                ? pool.Spawn(WindupPrefab, position, rotation)
                : Instantiate(WindupPrefab, position, rotation);

            var originalScale = instance.transform.localScale;
            ApplyWindupPrefabScale(instance);
            ApplyOwnerFacingFlip(instance, owner, FlipWindupPrefabByOwnerFacing);
            var fadeTargets = FadeWindupPrefab ? CaptureSpriteFadeTargets(instance) : null;

            var lifetime = instance.GetComponent<PooledLifetime>() ?? instance.AddComponent<PooledLifetime>();
            var returned = false;
            lifetime.ReturnAfter(duration, () =>
            {
                returned = true;
                instance.transform.localScale = originalScale;
                SetSpriteFadeAlpha(fadeTargets, 1f);
            });

            var startedAt = Time.time;
            while (Time.time - startedAt < duration)
            {
                if (!returned && instance)
                {
                    UpdateWindupFollow(instance, owner, target);
                    if (fadeTargets != null)
                        SetSpriteFadeAlpha(fadeTargets, CalculateWindupFadeAlpha(Time.time - startedAt, duration));
                }

                yield return null;
            }

            if (!returned && lifetime)
                lifetime.ReturnNow();
        }

        private IEnumerator SpawnSkillPrefabsRoutine(
            StaticAICore owner,
            Transform target,
            Vector3? lockedSpawnPos = null,
            bool trackThreat = false)
        {
            var skillInstances = new List<GameObject>();
            var activeTime = GetSkillActiveTime();
            var spawnCount = GetSkillPrefabSpawnCount();
            var spawnInterval = Mathf.Max(0f, SkillPrefabSpawnInterval);

            for (var i = 0; i < spawnCount; i++)
            {
                var skillInstance = SpawnSkillPrefab(owner, target, activeTime, lockedSpawnPos, trackThreat);
                if (skillInstance)
                {
                    skillInstances.Add(skillInstance);
                }

                if (i < spawnCount - 1 && spawnInterval > 0f)
                {
                    yield return WaitForSkillPrefabSpawnInterval(spawnInterval, skillInstances, owner, target);
                }
            }

            if (FollowSkillPrefab && skillInstances.Count > 0)
            {
                yield return FollowSkillPrefabsForActiveTime(skillInstances, owner, target, activeTime);
                yield break;
            }

            yield return new WaitForSeconds(activeTime);
        }

        private IEnumerator WaitForSkillPrefabSpawnInterval(float duration, List<GameObject> skillInstances, StaticAICore owner, Transform target)
        {
            if (!FollowSkillPrefab)
            {
                yield return new WaitForSeconds(duration);
                yield break;
            }

            var elapsed = 0f;
            while (elapsed < duration)
            {
                UpdateSkillPrefabFollows(skillInstances, owner, target);
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private IEnumerator FollowSkillPrefabsForActiveTime(
            List<GameObject> skillInstances,
            StaticAICore owner,
            Transform target,
            float activeTime)
        {
            var elapsed = 0f;
            while (elapsed < activeTime)
            {
                UpdateSkillPrefabFollows(skillInstances, owner, target);
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private void UpdateSkillPrefabFollows(List<GameObject> skillInstances, StaticAICore owner, Transform target)
        {
            for (var i = skillInstances.Count - 1; i >= 0; i--)
            {
                var skillInstance = skillInstances[i];
                if (!skillInstance)
                {
                    skillInstances.RemoveAt(i);
                    continue;
                }

                UpdateSkillPrefabFollow(skillInstance, owner, target);
            }
        }

        private int GetSkillPrefabSpawnCount()
        {
            return Mathf.Max(1, SkillPrefabSpawnCount);
        }

        private float GetSkillActiveTime()
        {
            return Mathf.Max(0f, ActiveTime);
        }
        
        public bool CanExecute(StaticAICore owner, out Transform foundTarget)
        {
            foundTarget = null;

            if (TargetType == TargetingType.None)
            {
                foundTarget = owner.transform;
                return true;
            }

            if (ExecutionCondition == null || ExecutionCondition.Count == 0) return false;

            LayerMask mask = TargetType switch
            {
                TargetingType.Enemy => owner.TargetLayer,
                TargetingType.Ally => (1 << owner.gameObject.layer),
                _ => 0
            };

            if (!ExecutionCondition[0].Evaluate(owner, mask, SkillArea, out foundTarget)) return false;
            return IsTargetAligned(owner, foundTarget);
        }
        
        public bool IsTargetAligned(StaticAICore owner, Transform target)
        {
            if (!owner || !target) return false;
            if (TargetType == TargetingType.None || AlignmentType == AlignmentMode.Any) return true;

            Vector2 delta = target.position - owner.transform.position;
            var facingSign = GetFacingSign(owner);

            if (RequireFacingTarget)
            {
                if (Mathf.Abs(delta.x) > 0.01f && Mathf.Sign(delta.x) != facingSign)
                    return false;
            }

            switch (AlignmentType)
            {
                case AlignmentMode.YBand:
                    return Mathf.Abs(delta.y) <= MaxYOffset;

                case AlignmentMode.Angle:
                    if (delta.sqrMagnitude < 0.0001f) return true;
                    var forwardX = delta.x * facingSign;
                    var signedAngle = Mathf.Atan2(delta.y, forwardX) * Mathf.Rad2Deg;
                    return signedAngle >= 0f
                        ? signedAngle <= UpAngle
                        : -signedAngle <= DownAngle;
                default:
                    return true;
            }
        }

        public void DrawGizmos(Transform owner)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(owner.position, new Vector3(SkillArea.x, SkillArea.y, 1));

            var p = owner.position;
            var length = SkillArea.x * 0.5f;

            switch (AlignmentType)
            {
                case AlignmentMode.YBand:
                    Gizmos.color = Color.yellow;
                    Gizmos.DrawLine(p + Vector3.up * MaxYOffset - Vector3.right * length,
                        p + Vector3.up * MaxYOffset + Vector3.right * length);
                    Gizmos.DrawLine(p - Vector3.up * MaxYOffset - Vector3.right * length,
                        p - Vector3.up * MaxYOffset + Vector3.right * length);
                    break;
                case AlignmentMode.Angle:
                    var sign = owner.localScale.x < 0f ? 1f : -1f;
                    var up = DirFromAngle(UpAngle, sign);
                    var down = DirFromAngle(-DownAngle, sign);
                    Gizmos.color = Color.yellow;
                    Gizmos.DrawLine(p, p + up * length);
                    Gizmos.DrawLine(p, p + down * length);
                    Gizmos.color = Color.green;
                    Gizmos.DrawLine(p, p + new Vector3(sign, 0f, 0f) * length);
                    break;
            }
        }

        private static Vector3 DirFromAngle(float degrees, float facingSign)
        {
            var rad = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(rad) * facingSign, Mathf.Sin(rad), 0f);
        }

        private bool CanRegisterThreatZone()
        {
            if (!IsAvoidableHazard) return false;
            if (!SkillPrefab) return true;

            var hasAreaOrProjectile =
                SkillPrefab.TryGetComponent<BoxLogicHandler>(out _) ||
                SkillPrefab.TryGetComponent<ColliderLogicHandler>(out _) ||
                SkillPrefab.TryGetComponent<TornadoHitLogic>(out _) ||
                SkillPrefab.TryGetComponent<ProjectileBase>(out _);

            if (hasAreaOrProjectile) return true;
            return !SkillPrefab.TryGetComponent<InstantTargetProcessor>(out _);
        }

        private bool HasProjectileMovement()
        {
            return SkillPrefab && SkillPrefab.TryGetComponent<ProjectileBase>(out _);
        }

        private void RegisterThreatZone(
            StaticAICore owner,
            Transform target,
            SpawnPosition spawnMode,
            float duration,
            Vector3? overrideCenter = null)
        {
            if (!owner || duration <= 0f) return;

            var baseCenter = (Vector2)(overrideCenter ?? GetSpawnPosition(owner, target, spawnMode));
            var facingSign = GetFacingSign(owner);
            var scale = SkillPrefabScale > 0f ? SkillPrefabScale : 1f;
            var layer = owner.gameObject.layer;

            if (SkillPrefab)
            {
                if (SkillPrefab.TryGetComponent<BoxLogicHandler>(out var boxHandler))
                {
                    var offset = boxHandler.Offset;
                    if (FlipSkillPrefabByOwnerFacing) offset.x *= -facingSign;
                    BattleThreatRegistry.RegisterBox(baseCenter + offset, boxHandler.AreaSize, layer, duration);
                    return;
                }

                if (SkillPrefab.TryGetComponent<BoxCollider2D>(out var boxCol))
                {
                    var offset = boxCol.offset * scale;
                    if (FlipSkillPrefabByOwnerFacing) offset.x *= -facingSign;
                    BattleThreatRegistry.RegisterBox(baseCenter + offset, boxCol.size * scale, layer, duration);
                    return;
                }

                if (SkillPrefab.TryGetComponent<CircleCollider2D>(out var circleCol))
                {
                    var offset = circleCol.offset * scale;
                    if (FlipSkillPrefabByOwnerFacing) offset.x *= -facingSign;
                    BattleThreatRegistry.Register(baseCenter + offset, circleCol.radius * scale, layer, duration);
                    return;
                }
            }

            BattleThreatRegistry.Register(baseCenter, GetThreatRadius(), layer, duration);
        }

        private void RegisterTrackedThreatZone(StaticAICore owner, GameObject instance, float duration)
        {
            if (!owner || !instance || duration <= 0f) return;

            var facingSign = GetFacingSign(owner);
            var scale = SkillPrefabScale > 0f ? SkillPrefabScale : 1f;
            var layer = owner.gameObject.layer;

            if (SkillPrefab)
            {
                if (SkillPrefab.TryGetComponent<BoxLogicHandler>(out var boxHandler))
                {
                    var offset = boxHandler.Offset;
                    if (FlipSkillPrefabByOwnerFacing) offset.x *= -facingSign;
                    BattleThreatRegistry.RegisterTrackedBox(instance.transform, offset, boxHandler.AreaSize, layer, duration);
                    return;
                }

                if (SkillPrefab.TryGetComponent<BoxCollider2D>(out var boxCol))
                {
                    var offset = boxCol.offset * scale;
                    if (FlipSkillPrefabByOwnerFacing) offset.x *= -facingSign;
                    BattleThreatRegistry.RegisterTrackedBox(instance.transform, offset, boxCol.size * scale, layer, duration);
                    return;
                }

                if (SkillPrefab.TryGetComponent<CircleCollider2D>(out var circleCol))
                {
                    var offset = circleCol.offset * scale;
                    if (FlipSkillPrefabByOwnerFacing) offset.x *= -facingSign;
                    BattleThreatRegistry.RegisterTracked(instance.transform, offset, circleCol.radius * scale, layer, duration);
                    return;
                }
            }

            BattleThreatRegistry.RegisterTracked(instance.transform, Vector2.zero, GetThreatRadius(), layer, duration);
        }

        private float GetThreatRadius()
        {
            return EvaluateRadius > 0f
                ? EvaluateRadius
                : Mathf.Clamp(Mathf.Max(SkillArea.x, SkillArea.y) * 0.5f, 0.8f, 3.5f);
        }

        private Vector3 GetSpawnPosition(StaticAICore owner, Transform target, SpawnPosition spawnAt)
        {
            if (!owner) return Vector3.zero;

            return spawnAt switch
            {
                SpawnPosition.Target when target => target.position,
                SpawnPosition.OwnerMiddle => GetOwnerMiddlePosition(owner),
                SpawnPosition.OwnerFront => GetOwnerMiddlePosition(owner) + GetOwnerFacingDirection(owner) * OwnerFrontDistance,
                _ => owner.transform.position
            };
        }

        private static Vector3 GetOwnerMiddlePosition(StaticAICore owner)
        {
            if (!owner) return Vector3.zero;

            if (owner.TryGetComponent(out Collider2D ownerCollider))
            {
                return ownerCollider.bounds.center;
            }

            var renderers = owner.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return owner.transform.position;
            }

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds.center;
        }

        private static Vector3 GetOwnerFacingDirection(StaticAICore owner)
        {
            if (!owner) return Vector3.right;

            return owner.transform.localScale.x < 0f ? Vector3.right : Vector3.left;
        }

        private static float GetFacingSign(StaticAICore owner)
        {
            return GetOwnerFacingDirection(owner).x > 0f ? 1f : -1f;
        }

        private static void ApplyOwnerFacingFlip(GameObject instance, StaticAICore owner, bool shouldFlip)
        {
            if (!instance || !owner || !shouldFlip) return;

            var scale = instance.transform.localScale;
            var facingDirection = GetOwnerFacingDirection(owner);

            scale.x = Mathf.Abs(scale.x) * (facingDirection.x > 0f ? -1f : 1f);
            instance.transform.localScale = scale;
        }

        private void ApplySkillPrefabScale(GameObject instance)
        {
            if (!instance || SkillPrefabScale <= 0f) return;

            instance.transform.localScale *= SkillPrefabScale;
        }

        private void ApplyWindupPrefabScale(GameObject instance)
        {
            if (!instance || WindupPrefabScale <= 0f) return;

            instance.transform.localScale *= WindupPrefabScale;
        }

        private void UpdateWindupFollow(GameObject instance, StaticAICore owner, Transform target)
        {
            if (!instance || !owner || WindupSpawnAt != SpawnPosition.Owner) return;

            instance.transform.position = GetSpawnPosition(owner, target, WindupSpawnAt);
            instance.transform.rotation = owner.transform.rotation;
        }

        private void UpdateSkillPrefabFollow(GameObject instance, StaticAICore owner, Transform target)
        {
            if (!instance || !owner || !FollowSkillPrefab) return;

            instance.transform.position = GetSpawnPosition(owner, target, SpawnAt);
            instance.transform.rotation = owner.transform.rotation;
        }

        private static List<SpriteFadeTarget> CaptureSpriteFadeTargets(GameObject instance)
        {
            var targets = new List<SpriteFadeTarget>();
            if (!instance) return targets;

            var renderers = instance.GetComponentsInChildren<SpriteRenderer>(true);
            targets.AddRange(from spriteRenderer in renderers where spriteRenderer select new SpriteFadeTarget(spriteRenderer, spriteRenderer.color));

            return targets;
        }

        private static void SetSpriteFadeAlpha(List<SpriteFadeTarget> targets, float alpha)
        {
            if (targets == null) return;

            alpha = Mathf.Clamp01(alpha);
            foreach (var target in targets)
            {
                if (!target.Renderer) continue;

                var color = target.BaseColor;
                color.a *= alpha;
                target.Renderer.color = color;
            }
        }

        private float CalculateWindupFadeAlpha(float elapsed, float duration)
        {
            if (duration <= 0f) return 1f;

            var alpha = 1f;
            if (WindupFadeInTime > 0f)
            {
                alpha = Mathf.Min(alpha, elapsed / WindupFadeInTime);
            }

            if (WindupFadeOutTime > 0f)
            {
                alpha = Mathf.Min(alpha, (duration - elapsed) / WindupFadeOutTime);
            }

            return Mathf.Clamp01(alpha);
        }
    }
}