using System;
using FirepowerLoop.Arcade;
using QFramework;

namespace Game
{
    /// <summary>玩家恢复，负责根据受伤情况推进并应用恢复效果。</summary>
    public sealed class SurvivorRecoverySystem : AbstractSystem
    {
        /// <summary>当前本局启用的强化与恢复规则配置。</summary>
        private SurvivorConfiguration config;
        /// <summary>玩家实际受伤事件的生命周期订阅。</summary>
        private IUnRegister playerHurtEvent;

        private SurvivorRecoveryModel Model => this.GetModel<SurvivorRecoveryModel>();
        private SurvivorModel RunModel => this.GetModel<SurvivorModel>();
        private SurvivorUpgradeSystem Upgrades => this.GetSystem<SurvivorUpgradeSystem>();
        private SurvivorPlayerSystem Player => this.GetSystem<SurvivorPlayerSystem>();

        /// <summary>恢复系统由幸存者协调系统显式推进，不注册独立帧更新。</summary>
        protected override void OnInit()
            => playerHurtEvent = this.RegisterEvent<SurvivorPlayerHurtEvent>(OnPlayerHurt);

        protected override void OnDeinit()
        {
            playerHurtEvent?.UnRegister();
            Stop();
        }

        /// <summary>绑定本局已校验的恢复卡配置。</summary>
        public void Configure(SurvivorConfiguration survivor)
            => config = survivor ?? throw new ArgumentNullException(nameof(survivor));

        /// <summary>新局开始时清除上一局恢复进度。</summary>
        public void BeginRun() => ResetProgress();

        /// <summary>每帧开头清除实际受伤标记。</summary>
        public void BeginFrame() => Model.BeginFrame();

        /// <summary>停止时清除条件时间、小数余量和本帧受伤状态。</summary>
        public void Stop() => ResetProgress();

        /// <summary>首次取得恢复强化时不继承取得前的任何计时。</summary>
        public void ResetProgress() => Model.ResetProgress();

        /// <summary>按取得的恢复条件计算有效时间，并通过玩家系统提交治疗。</summary>
        public void Advance(float deltaTime, bool moving)
        {
            if (deltaTime <= 0 || Player.Health <= 0 || config == null) return;
            for (int i = 0; i < config.Upgrades.Count; i++)
            {
                var definition = config.Upgrades[i];
                int level = Upgrades.LevelOf(i + 1);
                if (!definition.IsRecovery || level <= 0) continue;
                if ((definition.Kind == "RecoveryStill" && moving) ||
                    (definition.Kind == "RecoverySafe" && Model.DamagedThisFrame))
                {
                    Model.SetProgress(0, 0);
                    return;
                }

                double before = Model.ConditionSeconds;
                double conditionSeconds = before + deltaTime;
                double eligible = Math.Max(0, conditionSeconds - definition.ActivationDelaySeconds) -
                                  Math.Max(0, before - definition.ActivationDelaySeconds);
                if (Player.Health >= Player.MaximumHealth)
                {
                    Model.SetProgress(conditionSeconds, 0);
                    return;
                }

                double fraction = Model.Fraction + eligible * Player.MaximumHealth * definition.BonusAtLevel(level);
                int requested = (int)Math.Min(Player.MaximumHealth - Player.Health, Math.Floor(fraction + .000001));
                int restored = Player.TryHeal(requested);
                fraction = Math.Max(0, fraction - restored);
                if (Player.Health == Player.MaximumHealth) fraction = 0;
                Model.SetProgress(conditionSeconds, fraction);
                return;
            }
        }

        /// <summary>卡片读取恢复条件、延迟与当前和下一等级回血比例。</summary>
        public bool TryGetRecoveryUpgradeDetails(int id, out string kind, out float delay,
            out double current, out double next)
        {
            kind = null;
            delay = 0;
            current = next = 0;
            if (config == null || RunModel.State == null || id < 1 || id > config.Upgrades.Count) return false;
            var definition = config.Upgrades[id - 1];
            if (!definition.IsRecovery) return false;
            int level = Upgrades.LevelOf(id);
            kind = definition.Kind;
            delay = definition.ActivationDelaySeconds;
            current = definition.BonusAtLevel(level) * 100;
            next = definition.BonusAtLevel(level + 1) * 100;
            return true;
        }

        /// <summary>实际生命损失打断安全恢复；零伤害和无敌拦截不发布该事件。</summary>
        private void OnPlayerHurt(SurvivorPlayerHurtEvent _)
        {
            Model.MarkDamaged();
            if (config == null) return;
            for (int i = 0; i < config.Upgrades.Count; i++)
                if (config.Upgrades[i].Kind == "RecoverySafe" && Upgrades.LevelOf(i + 1) > 0)
                {
                    Model.SetProgress(0, 0);
                    return;
                }
        }
    }
}
