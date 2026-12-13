using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>幸存者状态效果模型，负责保存受状态效果影响的目标和效果实例。</summary>
    public sealed class SurvivorStatusEffectModel : AbstractModel
    {
        internal readonly Dictionary<int, SurvivorStatusTargetState> Targets = new();
        internal readonly List<int> TargetIds = new();
        internal readonly List<string> EffectIds = new();

        protected override void OnInit() { }
    }

    /// <summary>状态效果目标数据，负责保存目标的基础状态和效果列表。</summary>
    internal sealed class SurvivorStatusTargetState
    {
        public readonly int BaseMaxHealth;
        public readonly float BaseSpeed;
        public readonly Dictionary<string, SurvivorStatusInstanceState> Effects = new(System.StringComparer.Ordinal);
        public SurvivorStatusTargetState(int baseMaxHealth, float baseSpeed)
        {
            BaseMaxHealth = baseMaxHealth;
            BaseSpeed = baseSpeed;
        }
    }

    /// <summary>状态效果实例数据，负责保存单个效果的时间、强度、层数和护盾。</summary>
    internal sealed class SurvivorStatusInstanceState
    {
        public double Remaining, Fraction;
        public float Magnitude;
        public int Stacks, Pool;
    }
}
