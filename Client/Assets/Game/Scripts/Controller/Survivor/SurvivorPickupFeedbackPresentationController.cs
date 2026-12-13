using System;
using FirepowerLoop.Arcade;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>管理经验与金币掉落的世界投影，以及成功拾取后的幸存者反馈。</summary>
    public sealed class SurvivorPickupFeedbackPresentationController : ISurvivorPickupFeedbackPresentationPort,
        IDisposable
    {
        private Transform mapRoot;
        private ICharacterMotorPort playerMotor;
        private ILootPresentationPort lootPresentation;
        private AudioSystem audioOwner;
        private AudioPlaybackHandle pickupSound;
        private double lastPickupSoundTime = double.NegativeInfinity;

        public bool IsActive => mapRoot != null && lootPresentation != null;

        /// <summary>将地图坐标、角色位置与 LootCtrl 明确注入。</summary>
        public void Begin(Transform mapRoot, ICharacterMotorPort playerMotor, ILootPresentationPort lootPresentation)
        {
            End();
            this.mapRoot = mapRoot;
            this.playerMotor = playerMotor;
            this.lootPresentation = lootPresentation;
        }

        /// <summary>将金币掉落投影交给共用 LootCtrl；可见性由规则层先行裁决。</summary>
        public void SetDrop(int id, ArcadeDropDefinition definition, Vector2 position)
        {
            if (lootPresentation == null || mapRoot == null) return;
            if (lootPresentation.TrySetDrop(id, ToWorld(position, .3f), string.Empty, definition.Amount,
                    definition.VisualPrefabAddress, out _))
                lootPresentation.GroundDrop(id, ToWorld(position, 0).y);
        }

        /// <summary>经验晶体不显示名称或数量，经验结算仍由拾取系统裁决。</summary>
        public void SetExperienceDrop(int id, string visualPrefabName, Vector2 position, long experience)
        {
            if (lootPresentation == null || mapRoot == null) return;
            if (lootPresentation.TrySetDrop(id, ToWorld(position, .3f), string.Empty,
                    (int)Math.Min(int.MaxValue, experience), visualPrefabName, out _))
                lootPresentation.GroundDrop(id, ToWorld(position, 0).y);
        }

        public void RemoveDrop(int id) => lootPresentation?.RemoveDrop(id);

        /// <summary>金币保存成功后将真实拾取位置转换为屏幕位置并播放提示。</summary>
        public void PlaySurvivorGoldPickup(long gold, Vector2 position)
        {
            if (!IsActive || gold <= 0) return;
            var camera = Camera.main;
            if (camera != null)
            {
                var screen = camera.WorldToScreenPoint(ToWorld(position, .65f));
                if (screen.z > 0) UIHelper.GetUICtrl<SurvivorHudUICtrl>()?.TryPlayGoldPickup(gold, screen);
            }
            PlayPickupSound();
        }

        private void PlayPickupSound()
        {
            double now = Time.unscaledTimeAsDouble;
            if (!IsActive || double.IsNaN(now) || now - lastPickupSoundTime < .12) return;
            lastPickupSoundTime = now;
            var audio = Game.Interface.GetSystem<AudioSystem>();
            if (audio == null || !TryGetPlayerPosition(out var position)) return;
            audioOwner = audio;
            audioOwner.Stop(pickupSound);
            pickupSound = audioOwner.PlaySoundAt("FoleyCollectItem", ToWorld(position, 0), 18f, 5,
                new SoundPlaybackOptions(.65f, 1f, .12f));
        }

        private bool TryGetPlayerPosition(out Vector2 position)
        {
            position = default;
            if (playerMotor == null || !playerMotor.IsValid || mapRoot == null) return false;
            var local = mapRoot.InverseTransformPoint(playerMotor.Position);
            position = new Vector2(local.x, local.z);
            return true;
        }

        private Vector3 ToWorld(Vector2 position, float height)
            => mapRoot.TransformPoint(new Vector3(position.x, height, position.y));

        /// <summary>离场时归还掉落实例、提示与音效，重开不补播旧拾取。</summary>
        public void End()
        {
            lootPresentation?.ClearArcadeDrops();
            UIHelper.GetUICtrl<SurvivorHudUICtrl>()?.ClearGoldPickupFeedback();
            audioOwner?.Stop(pickupSound);
            pickupSound = AudioPlaybackHandle.Empty;
            audioOwner = null;
            mapRoot = null;
            playerMotor = null;
            lootPresentation = null;
            lastPickupSoundTime = double.NegativeInfinity;
        }

        public void Dispose() => End();
    }
}
