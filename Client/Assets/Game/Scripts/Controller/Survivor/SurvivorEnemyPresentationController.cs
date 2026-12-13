using FirepowerLoop.Arcade;
using UnityEngine;

namespace Game
{
    /// <summary>独立适配幸存者敌人快照，并把通用实例生命周期交给 EnemyCtrl。</summary>
    public sealed class SurvivorEnemyPresentationController : ISurvivorEnemyPresentationPort
    {
        private Transform mapRoot;
        private ICharacterMotorPort playerMotor;
        private IEnemyPresentationPort enemyPresentation;
        private IProjectilePresentationPort projectilePresentation;
        private bool isActive;

        /// <summary>注入地图坐标系、玩家位置和既有敌人/投射物表现所有者。</summary>
        public void Begin(Transform mapRoot, ICharacterMotorPort playerMotor,
            IEnemyPresentationPort enemyPresentation, IProjectilePresentationPort projectilePresentation)
        {
            End();
            this.mapRoot = mapRoot;
            this.playerMotor = playerMotor;
            this.enemyPresentation = enemyPresentation;
            this.projectilePresentation = projectilePresentation;
            isActive = mapRoot != null && playerMotor != null && enemyPresentation != null;
        }

        /// <summary>归还本场敌人实例；对象池仍由 EnemyCtrl 所有。</summary>
        public void End()
        {
            if (enemyPresentation != null) enemyPresentation.ClearArcadeEnemies();
            mapRoot = null;
            playerMotor = null;
            enemyPresentation = null;
            projectilePresentation = null;
            isActive = false;
        }

        /// <summary>从预热池唤醒角色；完整创建成功后启用幸存者受击效果。</summary>
        public bool TryWakeSurvivorEnemy(int id, string configId, Vector2 position, int health,
            int maximum, int sequence, out string error)
        {
            error = null;
            if (!isActive || playerMotor == null || !playerMotor.IsValid)
            {
                error = "尸潮战场表现尚未准备";
                return false;
            }

            Vector3 playerLocal = mapRoot.InverseTransformPoint(playerMotor.Position);
            Vector3 facing = new Vector3(playerLocal.x - position.x, 0f, playerLocal.z - position.y);
            bool ready = enemyPresentation.TrySetEnemy(id, configId, ToWorld(position, 0f),
                mapRoot.TransformDirection(facing), health, maximum, out error, false, sequence);
            if (ready) EnableSurvivorHitFeedback(id);
            return ready;
        }

        /// <summary>只归还表现实例，不通知死亡、不掉落奖励。</summary>
        public void SuspendSurvivorEnemy(int id) => enemyPresentation?.SuspendEnemy(id);

        /// <summary>加载阶段按既有规则预热正式敌人 Prefab。</summary>
        public bool TryPrewarmSurvivorEnemy(string configId, int count, out bool complete, out string error)
        {
            complete = false;
            error = null;
            if (enemyPresentation == null)
            {
                error = "尸潮预加载表现不可用";
                return false;
            }
            return enemyPresentation.TryPrewarmEnemy(configId, count, out complete, out error);
        }

        /// <summary>同步本帧敌人位置与生命显示，朝向只面向实际玩家位置。</summary>
        public void SetEnemy(int id, string configId, Vector2 position, int currentHealth, int maximumHealth,
            bool telegraph = false, int attackSequence = 0, bool persistentHealthBar = false)
        {
            if (!isActive || playerMotor == null || !playerMotor.IsValid) return;
            Vector3 playerLocal = mapRoot.InverseTransformPoint(playerMotor.Position);
            Vector3 facing = new Vector3(playerLocal.x - position.x, 0f, playerLocal.z - position.y);
            enemyPresentation.TrySetEnemy(id, configId, ToWorld(position, 0f), mapRoot.TransformDirection(facing),
                currentHealth, maximumHealth, out _, telegraph, attackSequence, persistentHealthBar);
            EnableSurvivorHitFeedback(id);
        }

        /// <summary>把已裁决的敌人受击推力转换到地图世界轴。</summary>
        public void PlaySurvivorEnemyHit(int id, Vector2 push)
        {
            if (!isActive || !enemyPresentation.TryGetEnemyPresentationRoot(id, out var owner)) return;
            owner.GetComponent<EnemyView>()?.PlaySurvivorHitFeedback(
                mapRoot.TransformDirection(new Vector3(push.x, 0f, push.y)));
        }

        /// <summary>只更新敌人自己的前摇/收招反馈。</summary>
        public void SetEnemyMelee(int id, float duration, float remaining, float recovery, Vector2 direction)
        {
            if (mapRoot == null) return;
            enemyPresentation?.SetMeleeAttack(id, duration, remaining, recovery,
                mapRoot.TransformDirection(new Vector3(direction.x, 0f, direction.y)));
        }

        /// <summary>将最终体型快照交给实例拥有者，不修改源 Prefab。</summary>
        public void SetEnemyScale(int id, Vector3 scale) => enemyPresentation?.SetPresentationScale(id, scale);

        /// <summary>投影规则层已经裁决的燃烧与冰冻状态。</summary>
        public void SetEnemyElementState(int id, bool fire, bool frost)
            => enemyPresentation?.SetElementState(id, fire, frost);

        /// <summary>投影地图内爬出进度与正式角色朝向。</summary>
        public void SetEnemyGroundEntry(int id, SurvivorGroundEntryState state)
        {
            if (mapRoot == null || !state.Started) return;
            enemyPresentation?.SetGroundEntry(id, state,
                mapRoot.TransformDirection(new Vector3(state.ForwardX, 0f, state.ForwardZ)), mapRoot.up);
        }

        /// <summary>投影权威盾状态，不在表现层维护耐久。</summary>
        public void SetSurvivorEnemyShield(int id, bool intact)
            => enemyPresentation?.SetSurvivorShield(id, intact);

        /// <summary>投影独立附魔快照。</summary>
        public void SetSurvivorEnemyEnchantment(int id, SurvivorEnchantSnapshot snapshot)
            => enemyPresentation?.SetSurvivorEnchantment(id, snapshot);

        /// <summary>把附魔脉冲位置转换到地图世界坐标。</summary>
        public void PlaySurvivorEnchantPulse(int id, string kind, Vector2 position, float radius)
        {
            if (mapRoot == null) return;
            enemyPresentation?.PlaySurvivorEnchantPulse(id, kind, ToWorld(position, 0f), radius);
        }

        /// <summary>投影特殊敌人方向和预警进度，不接受表现动画回传伤害。</summary>
        public void SetSurvivorEnemySpecial(int id, string kind, Vector2 direction, bool warning,
            float progress, Vector2 target, float radius)
        {
            if (mapRoot == null) return;
            enemyPresentation?.SetSurvivorSpecial(id, kind,
                mapRoot.TransformDirection(new Vector3(direction.x, 0f, direction.y)), warning, progress, radius);
        }

        /// <summary>敌人专属火球交由 ProjectileCtrl 管理实例与回收。</summary>
        public void SetSurvivorHostileProjectile(int id, Vector2 position, Vector2 direction)
        {
            if (mapRoot == null) return;
            projectilePresentation?.SetSurvivorHostileProjectile(id, ToWorld(position, 1.1f),
                mapRoot.TransformDirection(new Vector3(direction.x, 0f, direction.y)));
        }

        /// <summary>归还敌人专属火球实例。</summary>
        public void RemoveSurvivorHostileProjectile(int id)
            => projectilePresentation?.RemoveSurvivorHostileProjectile(id);

        /// <summary>敌人爆炸走独立容量，不占用玩家强化爆炸预算。</summary>
        public void SetSurvivorEnemyBlast(int id, Vector2 position, float radius, float progress, int capacity)
        {
            if (mapRoot == null) return;
            projectilePresentation?.SetSurvivorEnemyBlast(id, ToWorld(position, 0f), radius, progress, capacity);
        }

        /// <summary>归还敌人爆炸的专用表现实例。</summary>
        public void RemoveSurvivorEnemyBlast(int id)
            => projectilePresentation?.RemoveSurvivorEnemyBlast(id);

        /// <summary>敌人死亡与实例回收由 EnemyCtrl 唯一管理。</summary>
        public void RemoveEnemy(int id, bool playDeath = false)
            => enemyPresentation?.RemoveEnemy(id, playDeath);

        /// <summary>启用 Survivor 专属受击动作而不修改公共敌人 Prefab。</summary>
        private void EnableSurvivorHitFeedback(int id)
        {
            if (enemyPresentation != null && enemyPresentation.TryGetEnemyPresentationRoot(id, out var owner))
                owner.GetComponent<EnemyView>()?.SetSurvivorHitFeedbackActive(true);
        }

        /// <summary>把幸存者地图平面位置提升到当前动态根的世界坐标。</summary>
        private Vector3 ToWorld(Vector2 position, float height)
            => mapRoot.TransformPoint(new Vector3(position.x, height, position.y));
    }
}
