using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>提供当前模式的地面瞄准点和按住攻击状态。</summary>
    internal delegate Vector2? ReadSurvivorPrimaryAim(out bool attackHeld);

    /// <summary>将本局玩家的战场输入转成武器攻击请求。</summary>
    internal sealed class SurvivorManualAttackSystem : AbstractSystem, ISurvivorPrimaryAttack
    {
        private ReadSurvivorPrimaryAim readAim;
        private bool wasHeld;

        protected override void OnInit() { }

        internal ISurvivorPrimaryAttack BeginRun(ReadSurvivorPrimaryAim input)
        {
            readAim = input;
            wasHeld = false;
            return this;
        }

        public void Tick(Vector2 moveInput)
        {
            bool held = false;
            var aimPoint = readAim?.Invoke(out held);
            TickInput(moveInput, aimPoint, held);
        }

        /// <summary>无瞄准时随移动转向，持续按住时按当前武器射速攻击。</summary>
        internal void TickInput(Vector2 moveInput, Vector2? aimPoint, bool held)
        {
            bool pressed = held && !wasHeld;
            wasHeld = held;
            var weapons = this.GetSystem<SurvivorWeaponSystem>();
            if (!aimPoint.HasValue)
            {
                weapons.FaceMovementWhenNotFiring(moveInput);
                return;
            }

            var direction = aimPoint.Value - this.GetSystem<SurvivorPlayerSystem>().Position;
            if (direction.sqrMagnitude <= .0001f) return;
            weapons.FacePrimaryDirection(direction);
            if (held) weapons.TryAttackPrimary(direction, pressed);
        }

        public void Stop()
        {
            readAim = null;
            wasHeld = false;
        }
    }
}
