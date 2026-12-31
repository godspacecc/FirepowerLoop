using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>记录本局地面武器、携带槽位和当前手持槽位。</summary>
    public sealed class DefenseGroundWeaponModel : AbstractModel
    {
        internal readonly Dictionary<string, DefenseGroundWeaponPickup> Pickups = new();
        /// <summary>按快捷键顺序保存武器标识，空值表示空槽。</summary>
        internal readonly string[] Slots = new string[2];
        /// <summary>当前携带槽，空手时保留为上一次使用的武器槽。</summary>
        internal int LastWeaponSlot;
        protected override void OnInit() { }
    }

    /// <summary>可用世界位置不变的换装目标。</summary>
    internal readonly struct DefenseGroundWeaponPickup
    {
        internal readonly string Id, WeaponId;
        internal readonly Vector2 Position;

        internal DefenseGroundWeaponPickup(string id, string weaponId, Vector2 position)
        {
            Id = id;
            WeaponId = weaponId;
            Position = position;
        }
    }
}
