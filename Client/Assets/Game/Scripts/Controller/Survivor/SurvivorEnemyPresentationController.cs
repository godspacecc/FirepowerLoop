using FirepowerLoop.Arcade;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者敌人画面控制器，负责显示敌人位置、生命和攻击动作。</summary>
    public sealed class SurvivorEnemyPresentationController : ISurvivorEnemyPresentationPort
    {
        private Transform mapRoot;
        private ICharacterMotorPort playerMotor;
        private IEnemyPresentationPort enemyPresentation;
        private IProjectilePresentationPort projectilePresentation;
        private System.Func<string, Transform> resolveDefenseWeaponPrefab;
        private bool isActive;

        /// <summary>接入当前地图、玩家位置和敌人、投射物的显示接口。</summary>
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

        /// <summary>清除本场敌人的显示对象；敌人对象仍由 EnemyCtrl 管理。</summary>
        public void End()
        {
            if (enemyPresentation != null) enemyPresentation.ClearArcadeEnemies();
            mapRoot = null;
            playerMotor = null;
            enemyPresentation = null;
            projectilePresentation = null;
            resolveDefenseWeaponPrefab = null;
            isActive = false;
        }

        /// <summary>从已加载资源创建敌人；成功后启用幸存者模式的受击效果。</summary>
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

        /// <summary>暂时隐藏敌人，不算作死亡或发放奖励。</summary>
        public void SuspendSurvivorEnemy(int id) => enemyPresentation?.SuspendEnemy(id);

        /// <summary>在加载阶段提前加载敌人外观资源。</summary>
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

        /// <summary>更新敌人位置、生命和朝向，未指定方向时使用幸存者模式的玩家方向。</summary>
        public void SetEnemy(int id, string configId, Vector2 position, int currentHealth, int maximumHealth,
            bool telegraph = false, int attackSequence = 0, bool persistentHealthBar = false, Vector2? facing = null)
        {
            if (!isActive || playerMotor == null || !playerMotor.IsValid) return;
            Vector2 direction;
            if (facing.HasValue) direction = facing.Value;
            else
            {
                Vector3 playerLocal = mapRoot.InverseTransformPoint(playerMotor.Position);
                direction = new Vector2(playerLocal.x - position.x, playerLocal.z - position.y);
            }
            enemyPresentation.TrySetEnemy(id, configId, ToWorld(position, 0f),
                mapRoot.TransformDirection(new Vector3(direction.x, 0f, direction.y)),
                currentHealth, maximumHealth, out _, telegraph, attackSequence, persistentHealthBar);
            EnableSurvivorHitFeedback(id);
        }

        /// <summary>把击退方向转换为地图方向，再播放敌人受击效果。</summary>
        public void PlaySurvivorEnemyHit(int id, Vector2 push)
        {
            if (!isActive || !enemyPresentation.TryGetEnemyPresentationRoot(id, out var owner)) return;
            owner.GetComponent<EnemyView>()?.PlaySurvivorHitFeedback(
                mapRoot.TransformDirection(new Vector3(push.x, 0f, push.y)));
        }

        /// <summary>更新敌人的攻击准备和收招动作。</summary>
        public void SetEnemyMelee(int id, float duration, float remaining, float recovery, Vector2 direction)
        {
            if (mapRoot == null) return;
            enemyPresentation?.SetMeleeAttack(id, duration, remaining, recovery,
                mapRoot.TransformDirection(new Vector3(direction.x, 0f, direction.y)));
        }

        /// <summary>设置本局敌人的显示大小，不修改原始敌人资源。</summary>
        public void SetEnemyScale(int id, Vector3 scale) => enemyPresentation?.SetPresentationScale(id, scale);

        /// <summary>更新敌人身上的燃烧和冰冻效果。</summary>
        public void SetEnemyElementState(int id, bool fire, bool frost)
            => enemyPresentation?.SetElementState(id, fire, frost);

        /// <summary>更新敌人从地面出现的进度和朝向。</summary>
        public void SetEnemyGroundEntry(int id, SurvivorGroundEntryState state)
        {
            if (mapRoot == null || !state.Started) return;
            enemyPresentation?.SetGroundEntry(id, state,
                mapRoot.TransformDirection(new Vector3(state.ForwardX, 0f, state.ForwardZ)), mapRoot.up);
        }

        /// <summary>显示敌人护盾状态，不在画面端计算护盾耐久。</summary>
        public void SetSurvivorEnemyShield(int id, bool intact)
            => enemyPresentation?.SetSurvivorShield(id, intact);

        /// <summary>显示敌人的附魔效果。</summary>
        public void SetSurvivorEnemyEnchantment(int id, SurvivorEnchantSnapshot snapshot)
            => enemyPresentation?.SetSurvivorEnchantment(id, snapshot);

        /// <summary>把附魔脉冲位置转换到地图世界坐标。</summary>
        public void PlaySurvivorEnchantPulse(int id, string kind, Vector2 position, float radius)
        {
            if (mapRoot == null) return;
            enemyPresentation?.PlaySurvivorEnchantPulse(id, kind, ToWorld(position, 0f), radius);
        }

        /// <summary>显示特殊敌人的朝向和攻击预警；伤害由游戏规则处理。</summary>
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

        /// <summary>只在据点场景准备完成后绑定已有预加载缓存。</summary>
        public void BindDefenseWeaponPrefabs(System.Func<string, Transform> resolvePrefab)
            => resolveDefenseWeaponPrefab = resolvePrefab;

        /// <summary>将敌人本局携带的武器挂到画面对象上。</summary>
        public bool TryShowDefenseCarriedWeapon(int id, string weaponId)
        {
            if (!isActive || !enemyPresentation.TryGetEnemyPresentationRoot(id, out var owner)) return false;
            return owner.GetComponent<EnemyView>()?.TryShowDefenseCarriedWeapon(
                weaponId, resolveDefenseWeaponPrefab?.Invoke(weaponId)) == true;
        }

        /// <summary>死亡时撤去手持模型，由地面拾取物接管掉落表现。</summary>
        public void RemoveEnemy(int id, bool playDeath = false)
        {
            if (playDeath && enemyPresentation != null && enemyPresentation.TryGetEnemyPresentationRoot(id, out var owner))
                owner.GetComponent<EnemyView>()?.ClearDefenseCarriedWeapon();
            enemyPresentation?.RemoveEnemy(id, playDeath);
        }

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
