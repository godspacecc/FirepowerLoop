using System;
using System.Collections.Generic;
using System.Linq;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者表现生命周期组合入口；业务投影由独立表现控制器拥有。</summary>
    public sealed class SurvivorCombatViewController : ISurvivorCombatViewPort, IDisposable
    {
        private GameObject root;
        private SurvivorArenaPresentationController arenaPresentation;
        private SurvivorPlayerPresentationController playerPresentation;
        private SurvivorEnemyPresentationController enemyPresentationController;
        private SurvivorProjectileEffectsPresentationController projectileEffectsPresentation;
        private SurvivorSupportWeaponPresentationController supportWeaponPresentation;
        private SurvivorThrowablePresentationController throwablePresentation;
        private SurvivorPickupFeedbackPresentationController pickupPresentation;

        public bool IsActive => root != null;

        /// <summary>由 Game 注入各自注册的控制器；此类只协调生命周期，不转发业务表现。</summary>
        internal void BindPresentationControllers(SurvivorArenaPresentationController arena,
            SurvivorPlayerPresentationController player, SurvivorEnemyPresentationController enemy,
            SurvivorProjectileEffectsPresentationController projectile,
            SurvivorSupportWeaponPresentationController support, SurvivorThrowablePresentationController throwable,
            SurvivorPickupFeedbackPresentationController pickup)
        {
            arenaPresentation = arena;
            playerPresentation = player;
            enemyPresentationController = enemy;
            projectileEffectsPresentation = projectile;
            supportWeaponPresentation = support;
            throwablePresentation = throwable;
            pickupPresentation = pickup;
        }

        /// <summary>校验正式地图和角色端口后启动所有本局表现控制器。</summary>
        public void Begin(int arenaNumber, float arenaHalfWidth, float arenaHalfHeight,
            IReadOnlyList<ArcadeObstacleDefinition> obstacles)
        {
            End();
            var architecture = Game.Interface;
            var mapModel = architecture.GetModel<MapSceneModel>();
            var mapSystem = architecture.GetSystem<MapSceneSystem>();
            var context = mapModel.CurrentHandle?.Context;
            if (mapModel.CurrentMapId != MapIds.Arcade ||
                (mapModel.CurrentMode != MapPreparationMode.ArcadePlayerOnly && mapModel.CurrentMode != MapPreparationMode.Survivor) ||
                context?.DynamicObjectRoot == null)
                throw new InvalidOperationException("幸存者表现启动失败：正式地图尚未提交");
            if (!architecture.GetUtility<IPlayerRuntimePortProvider>().TryGetMotorPort(
                    architecture.GetModel<PlayerModel>().PlayerUnitId,
                    mapSystem.CurrentMapInstanceId, out var playerMotor) || playerMotor == null || !playerMotor.IsValid)
                throw new InvalidOperationException("幸存者表现启动失败：玩家端口不可用");

            var enemyPresentation = architecture.GetUtility<IEnemyPresentationPort>();
            var projectilePresentation = architecture.GetUtility<IProjectilePresentationPort>();
            var lootPresentation = architecture.GetUtility<ILootPresentationPort>();
            if (enemyPresentation == null || projectilePresentation == null || lootPresentation == null)
                throw new InvalidOperationException("幸存者表现启动失败：敌人、投射物或掉落端口不可用");
            if (!architecture.GetUtility<IRuntimeConfigProvider>().TryGetArcadeCatalog(out var catalog, out var error))
                throw new InvalidOperationException(error);

            var mapRoot = context.DynamicObjectRoot;
            root = new GameObject("SurvivorPresentationRuntime");
            root.transform.SetParent(mapRoot, false);
            var earlyStage = catalog.EarlyStages.FirstOrDefault(p => p.ArenaConfigNumber == arenaNumber);
            try
            {
                arenaPresentation.Begin(arenaNumber, arenaHalfWidth, arenaHalfHeight, obstacles, mapRoot,
                    context.transform, earlyStage, catalog.Rule.PlayerRadius);
                playerPresentation.Begin(root.transform, mapRoot, playerMotor);
                enemyPresentationController.Begin(mapRoot, playerMotor, enemyPresentation, projectilePresentation);
                projectileEffectsPresentation.Begin(root.transform, mapRoot, projectilePresentation, playerPresentation);
                supportWeaponPresentation.Begin(root.transform);
                throwablePresentation.Begin(root.transform);
                pickupPresentation.Begin(mapRoot, playerMotor, lootPresentation);
            }
            catch
            {
                End();
                throw;
            }
        }

        /// <summary>从现有唯一战斗帧显式推进需要手动采样的表现模块。</summary>
        public void TickPresentationFeedback(float deltaTime)
        {
            playerPresentation?.TickPlayerFeedback(deltaTime);
            supportWeaponPresentation?.TickFeedback(deltaTime);
        }

        /// <summary>反向停止表现模块，最后销毁本局根与跨模块端口引用。</summary>
        public void End()
        {
            pickupPresentation?.End();
            throwablePresentation?.End();
            supportWeaponPresentation?.End();
            projectileEffectsPresentation?.End();
            enemyPresentationController?.End();
            playerPresentation?.End();
            arenaPresentation?.End();
            if (root != null)
            {
                root.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(root);
                else UnityEngine.Object.DestroyImmediate(root);
            }
            root = null;
        }

        public void Dispose() => End();
    }
}
