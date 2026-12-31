using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>本局地面武器的稳定身份与位置。</summary>
    public sealed class DefenseGroundWeaponModel : AbstractModel
    {
        internal readonly Dictionary<string, DefenseGroundWeaponPickup> Pickups = new();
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
