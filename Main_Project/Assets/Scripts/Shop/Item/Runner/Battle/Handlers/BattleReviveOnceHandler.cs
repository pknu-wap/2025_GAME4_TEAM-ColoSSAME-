using BattleK.Scripts.AI;
using BattleK.Scripts.Combat.Revive;

internal sealed class BattleReviveOnceHandler : IReviveProvider
{
    private readonly BattleItemEffectRuntime runtime;

    public BattleReviveOnceHandler(BattleItemEffectRuntime runtime)
    {
        this.runtime = runtime;
    }

    public int Priority => 0;
    public bool IsSpent => !BattleItemEffectRules.CanTrigger(runtime, 1);

    public bool CanRevive(StaticAICore unit)
    {
        return unit == runtime.Owner && !IsSpent;
    }

    public ReviveResult Revive(StaticAICore unit)
    {
        int reviveHp = BattleItemEffectRules.ResolveReviveHp(unit, runtime.Effect);
        runtime.TriggerCount++;
        return new ReviveResult(reviveHp, invincibleSeconds: 0f, clearStatusEffects: false);
    }
}
