using System.Collections.Generic;
using BattleK.Scripts.AI;
using BattleK.Scripts.Combat.Damage;
using BattleK.Scripts.Manager;
using Shop.Item.Runner.Battle.Stat;
using UnityEngine;

namespace Shop.Item.Runner.Battle
{
    [DisallowMultipleComponent]
    public class BattleItemEffectRunner : MonoBehaviour
    {
        private static BattleItemEffectRunner instance;

        [Header("Manager")]
        [SerializeField] private AI_Manager aiManager;
        [SerializeField] private CalculateManager calculateManager;

        [Header("Auto Start")]
        [SerializeField] private bool waitForCalculatedStats = true;
        [SerializeField, Min(0)] private int calculatedStatsFallbackFrameDelay = 5;

        private BattleItemEffectContext context;
        private BattleItemEffectDispatcher dispatcher;
        private CombatEvents combatEvents;
        private CalculateManager subscribedCalculateManager;
        private bool battleStartApplied;
        private bool calculatedStatsReady;
        private int autoStartReadyFrame = -1;

        private void Awake()
        {
            if (instance && instance != this)
            {
                enabled = false;
                Destroy(this);
                return;
            }

            instance = this;
            context = new BattleItemEffectContext(
                new BattleItemEffectRegistry(), new BattleItemTargetResolver(), new BattleItemStatApplier());
            dispatcher = new BattleItemEffectDispatcher(context);
        }

        private void OnEnable()
        {
            TrySubscribeToStatsReady();
        }

        private void OnDisable()
        {
            if (subscribedCalculateManager)
                subscribedCalculateManager.OnStatsReady -= HandleStatsReady;

            subscribedCalculateManager = null;

            if (context != null)
                ClearBattleState();

            calculatedStatsReady = false;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void Update()
        {
            if (!battleStartApplied)
                TryAutoStartBattle();

            if (!battleStartApplied) return;

            if (!aiManager || aiManager.IsAlreadyDone)
            {
                ApplyBattleEndEffects();
                return;
            }

            RegisterCurrentUnits();
            dispatcher.UpdateTickEffects(Time.deltaTime);
            dispatcher.UpdateLowHpEffects();
        }

        private void StartBattle()
        {
            context.SetAiManager(aiManager);
            RegisterCurrentUnits();
            battleStartApplied = true;

            combatEvents = aiManager.Combat.Events;
            combatEvents.Killed += HandleCombatKill;
            dispatcher.Dispatch(ItemEffectTrigger.BattleStart);
        }

        private void RegisterCurrentUnits()
        {
            RegisterUnits(aiManager.playerUnits);
            RegisterUnits(aiManager.enemyUnits);
        }

        private void RegisterUnits(List<StaticAICore> units)
        {
            if (units == null) return;

            for (int i = 0; i < units.Count; i++)
            {
                StaticAICore unit = units[i];
                if (!unit || !unit.IsInitialized) continue;
                if (context.Registry.RegisterUnit(unit))
                    dispatcher.RegisterReviveProviders(unit);
            }
        }

        private void ApplyBattleEndEffects()
        {
            dispatcher.Dispatch(ItemEffectTrigger.BattleEnd);
            ClearBattleState();
            calculatedStatsReady = false;
        }

        private void HandleCombatKill(DamageResult result)
        {
            // AI_Manager processes the death first. Only confirmed combat deaths trigger items.
            if (!battleStartApplied || !result.Target || !result.Target.IsDead) return;

            dispatcher.NotifyUnitDeath(result.Target, result.Attacker);
        }

        private void TryAutoStartBattle()
        {
            if (!aiManager) aiManager = AI_Manager.Instance;
            if (!aiManager || aiManager.Combat == null || aiManager.IsAlreadyDone) return;

            if (!HasInitializedUnits(aiManager.playerUnits) ||
                !HasInitializedUnits(aiManager.enemyUnits))
            {
                autoStartReadyFrame = -1;
                return;
            }

            if (CanApplyItemStatsAfterBaseStats())
                StartBattle();
        }

        private bool CanApplyItemStatsAfterBaseStats()
        {
            if (!waitForCalculatedStats || calculatedStatsReady) return true;

            TrySubscribeToStatsReady();
            if (!subscribedCalculateManager) return true;

            if (autoStartReadyFrame < 0)
                autoStartReadyFrame = Time.frameCount;

            return Time.frameCount - autoStartReadyFrame >= calculatedStatsFallbackFrameDelay;
        }

        private void TrySubscribeToStatsReady()
        {
            if (!waitForCalculatedStats || subscribedCalculateManager) return;

            if (!calculateManager)
                calculateManager = FindObjectOfType<CalculateManager>();

            if (!calculateManager) return;

            subscribedCalculateManager = calculateManager;
            subscribedCalculateManager.OnStatsReady += HandleStatsReady;
        }

        private void HandleStatsReady()
        {
            calculatedStatsReady = true;
        }

        private static bool HasInitializedUnits(List<StaticAICore> units)
        {
            if (units == null || units.Count == 0) return false;

            for (int i = 0; i < units.Count; i++)
            {
                StaticAICore unit = units[i];
                if (!unit || unit.runtimeStat == null || !unit.IsInitialized)
                    return false;
            }

            return true;
        }

        private void ClearBattleState()
        {
            battleStartApplied = false;

            if (combatEvents != null)
            {
                combatEvents.Killed -= HandleCombatKill;
                combatEvents = null;
            }

            dispatcher.RemoveReviveProviders();
            context.StatApplier.RemoveAllAppliedEffects();
            context.Registry.Clear();
            autoStartReadyFrame = -1;
        }
    }
}
