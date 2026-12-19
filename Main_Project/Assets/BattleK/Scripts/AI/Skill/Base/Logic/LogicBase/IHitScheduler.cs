namespace BattleK.Scripts.AI.Skill.Base.Logic.LogicBase
{
    // 스킬 프리팹에 붙어 있으면 맞는 순간(데미지, 상태 이상)을 뒤로 미룰 수 있음
    public interface IHitScheduler
    {
        // 미뤘으면 true. 때가 되면 apply를 부름
        bool Schedule(StaticAICore owner, StaticAICore target, System.Action apply);
    }
}
