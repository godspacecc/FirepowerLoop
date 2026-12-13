using UnityEngine;

namespace Game
{
    /// <summary>碰撞对象声明的命中音色；不参与碰撞、伤害或地表移动规则，未知对象保持 Unknown。</summary>
    public enum CombatImpactMaterial
    {
        /// <summary>没有匹配的命中音色。</summary>
        Unknown,
        /// <summary>命中身体时使用的音色。</summary>
        Body,
        /// <summary>命中金属时使用的音色。</summary>
        Metal,
        /// <summary>命中冰面时使用的音色。</summary>
        Ice
    }
    /// <summary>战斗命中表面，负责提供命中特效使用的表面信息。</summary>
    public sealed class CombatImpactSurface : MonoBehaviour
    {
        [SerializeField] private CombatImpactMaterial material;
        public CombatImpactMaterial Material => material;
    }
}
