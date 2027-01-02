using System.Collections.Generic;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>模式在本局组装时选用的主武器攻击能力。</summary>
    internal interface ISurvivorPrimaryAttack
    {
        void Tick(Vector2 moveInput);
        void Stop();
    }

    /// <summary>在当前武器射程内选择可见敌人，由武器系统执行攻击。</summary>
    internal sealed class SurvivorAutoAttackSystem : AbstractSystem, ISurvivorPrimaryAttack
    {
        private readonly List<int> candidates = new();
        private SurvivorWeaponSystem Weapons => this.GetSystem<SurvivorWeaponSystem>();
        private SurvivorPlayerSystem Player => this.GetSystem<SurvivorPlayerSystem>();

        protected override void OnInit() { }

        public void Tick(Vector2 moveInput)
        {
            var weapons = Weapons;
            var origin = Player.Position;
            var range = weapons.PrimaryTargetRange;
            if (weapons.PrimaryCoolingDown)
            {
                int previous = weapons.rifleFacingTarget;
                if (previous != 0 && weapons.PrimaryHasAmmo && weapons.TryGetAimTarget(previous, out var enemy) &&
                    (enemy.Position - origin).sqrMagnitude <= range * range)
                {
                    weapons.FacePrimaryDirection(enemy.Position - origin);
                    return;
                }

                weapons.FaceMovementWhenNotFiring(moveInput);
                return;
            }

            this.GetSystem<SurvivorEnemySystem>().QueryTargets(origin, range, candidates);
            int target = 0;
            float nearest = range * range;
            Vector2 direction = default;
            foreach (int id in candidates)
            {
                if (!weapons.TryGetAimTarget(id, out var enemy)) continue;
                var offset = enemy.Position - origin;
                float distance = offset.sqrMagnitude;
                if (distance > nearest || (distance == nearest && target != 0 && id > target)) continue;
                target = id;
                nearest = distance;
                direction = offset;
            }

            weapons.rifleFacingTarget = target;
            if (target == 0 || !weapons.TryAttackPrimary(direction, attackPressed: false))
                weapons.FaceMovementWhenNotFiring(moveInput);
        }

        public void Stop() => candidates.Clear();
    }
}
