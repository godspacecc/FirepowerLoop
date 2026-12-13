using System;
using UnityEngine;

namespace Game
{
    /// <summary>角色动画定义，负责保存动画片段配置。</summary>
    [CreateAssetMenu(menuName = "Game/Character Animation Definition")]
    public sealed class CharacterAnimationDefinition : ScriptableObject
    {
        /// <summary>角色动画片段适用的动作或武器类别，可组合多个类别。</summary>
        [Flags]
        public enum Categories
        {
            /// <summary>没有指定兼容类别。</summary>
            None = 0,
            /// <summary>空手动作。</summary>
            Unarmed = 1 << 0,
            /// <summary>单手近战武器动作。</summary>
            OneHandMelee = 1 << 1,
            /// <summary>双手近战武器动作。</summary>
            TwoHandMelee = 1 << 2,
            /// <summary>弓类武器动作。</summary>
            Bow = 1 << 3,
            /// <summary>手枪动作。</summary>
            Pistol = 1 << 4,
            /// <summary>步枪动作。</summary>
            Rifle = 1 << 5,
            /// <summary>发射器武器动作。</summary>
            Launcher = 1 << 6,
            /// <summary>投掷武器动作。</summary>
            Throwing = 1 << 7
        }

        [SerializeField] private AnimationClip clip;
        [SerializeField] private string displayName;
        [SerializeField] private Categories compatibleCategories;
        [SerializeField] private HumanBodyBones[] requiredBones = Array.Empty<HumanBodyBones>();
        [SerializeField] private bool allowOffhandGrip;
        /// <summary>单次攻击的默认表现秒数；0 沿用原速，显式街机间隔优先，不参与冷却或命中。</summary>
        [SerializeField, Min(0f)] private float singleAttackDurationSeconds;

        public AnimationClip Clip => clip;
        public string DisplayName => displayName;
        public Categories CompatibleCategories => compatibleCategories;
        public HumanBodyBones[] RequiredBones => requiredBones;
        public bool AllowOffhandGrip => allowOffhandGrip;
        public float SingleAttackDurationSeconds => singleAttackDurationSeconds;
    }

    /// <summary>角色动画集合，负责关联基础动作和预览动作。</summary>
    [Serializable]
    public sealed class CharacterAnimationSet
    {
        [SerializeField] private CharacterAnimationDefinition idle;
        [SerializeField] private CharacterAnimationDefinition moveForward;
        [SerializeField] private CharacterAnimationDefinition moveBackward;
        [SerializeField] private CharacterAnimationDefinition moveLeft;
        [SerializeField] private CharacterAnimationDefinition moveRight;
        [SerializeField] private CharacterAnimationDefinition attack;
        [SerializeField] private CharacterAnimationDefinition[] extras = Array.Empty<CharacterAnimationDefinition>();

        public CharacterAnimationDefinition Idle => idle;
        public CharacterAnimationDefinition MoveForward => moveForward;
        public CharacterAnimationDefinition MoveBackward => moveBackward;
        public CharacterAnimationDefinition MoveLeft => moveLeft;
        public CharacterAnimationDefinition MoveRight => moveRight;
        public CharacterAnimationDefinition Attack => attack;
        public CharacterAnimationDefinition[] Extras => extras;
    }
}
