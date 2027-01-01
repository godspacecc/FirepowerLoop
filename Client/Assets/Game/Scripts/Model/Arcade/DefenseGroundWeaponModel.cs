using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>记录本局地面武器、携带槽位和当前手持槽位。</summary>
    public sealed class DefenseGroundWeaponModel : AbstractModel
    {
        internal readonly Dictionary<string, DefenseGroundWeaponPickup> Pickups = new();
        /// <summary>按快捷键顺序保存武器实例，空值表示空槽。</summary>
        internal readonly DefenseWeaponInstance[] Slots = new DefenseWeaponInstance[2];
        /// <summary>当前携带槽，空手时保留为上一次使用的武器槽。</summary>
        internal int LastWeaponSlot;
        protected override void OnInit() { }
    }

    /// <summary>随武器在快捷槽、背包和地面之间移动的本局耐久。</summary>
    internal sealed class DefenseWeaponInstance
    {
        internal string Id { get; }
        internal int MaxDurability { get; }
        internal int Durability { get; private set; }
        internal bool IsBroken => Durability == 0;

        internal DefenseWeaponInstance(string id, int maxDurability)
        {
            Id = id;
            MaxDurability = maxDurability;
            Durability = maxDurability;
        }

        /// <summary>消耗一次耐久并返回武器是否刚损坏。</summary>
        internal bool Wear() => Durability > 0 && --Durability == 0;
    }

    /// <summary>可用世界位置不变的换装目标。</summary>
    internal readonly struct DefenseGroundWeaponPickup
    {
        internal readonly string Id;
        internal readonly DefenseWeaponInstance Weapon;
        internal string WeaponId => Weapon.Id;
        internal readonly Vector2 Position;

        internal DefenseGroundWeaponPickup(string id, DefenseWeaponInstance weapon, Vector2 position)
        {
            Id = id;
            Weapon = weapon;
            Position = position;
        }
    }
}
