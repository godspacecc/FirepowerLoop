using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>幸存者状态效果目标集合；只有 SurvivorStatusEffectSystem 执行规则变更。</summary>
    public sealed class SurvivorStatusEffectModel : AbstractModel
    {
        internal readonly Dictionary<int, SurvivorStatusTargetState> Targets = new();
        internal readonly List<int> TargetIds = new();
        internal readonly List<string> EffectIds = new();

        protected override void OnInit() { }
    }

    /// <summary>目标出生值、效果实例与状态光环时钟。</summary>
    internal sealed class SurvivorStatusTargetState
    {
        public readonly int BaseMaxHealth;
        public readonly float BaseSpeed;
        public readonly Dictionary<string, SurvivorStatusInstanceState> Effects = new(System.StringComparer.Ordinal);
        public double AuraElapsed;

        public SurvivorStatusTargetState(int baseMaxHealth, float baseSpeed)
        {
            BaseMaxHealth = baseMaxHealth;
            BaseSpeed = baseSpeed;
        }
    }

    /// <summary>单个配置效果实例的计时、强度、层数和护盾池。</summary>
    internal sealed class SurvivorStatusInstanceState
    {
        public double Remaining, Fraction;
        public float Magnitude;
        public int Stacks, Pool;
    }
}
