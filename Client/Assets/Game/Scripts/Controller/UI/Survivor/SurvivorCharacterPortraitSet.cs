using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者角色头像资源，负责按角色配置加载并释放头像。</summary>
    public sealed class SurvivorCharacterPortraitSet
    {
        private readonly Dictionary<int, Sprite> sprites = new Dictionary<int, Sprite>();
        private readonly List<ResourceLoadHandle> handles = new List<ResourceLoadHandle>();
        private bool loadAttempted;
        private bool released;

        /// <summary>加载角色头像；每张头像加载完成后通知界面刷新。</summary>
        public void Load(IRuntimeConfigProvider config, Action onPortraitLoaded)
        {
            if (loadAttempted || released) return;
            loadAttempted = true;

            if (config == null)
            {
                Log.Error("[SurvivorCharacterPortraitSet] 角色头像配置读取失败：配置提供者为空");
                return;
            }

            if (!config.TryGetSurvivorCharacterIcons(out var icons, out var errorCode, out var errorDetail))
            {
                // 商品目录由商店和选角共用的经济系统记录，头像加载只记录自身故障。
                if (errorCode != SurvivorErrorCode.CharacterConfigFailed)
                    Log.Error($"[SurvivorCharacterPortraitSet] 角色头像配置读取失败：{errorCode} {errorDetail}");
                return;
            }

            foreach (var icon in icons)
            {
                int appearanceId = icon.AppearanceId;
                var handle = ResourceLoader.LoadAssetAsync<Sprite>(icon.IconAddress, sprite =>
                {
                    if (released || sprite == null) return;
                    sprites[appearanceId] = sprite;
                    onPortraitLoaded?.Invoke();
                });
                handles.Add(handle);
            }
        }

        /// <summary>返回当前已加载头像；加载完成前返回空值，由后续刷新补齐。</summary>
        public Sprite Get(int appearanceId)
        {
            return sprites.TryGetValue(appearanceId, out var sprite) ? sprite : null;
        }

        /// <summary>释放此界面加载的所有头像资源。</summary>
        public void Release()
        {
            if (released) return;
            released = true;
            foreach (var handle in handles)
            {
                if (handle.IsValid) ResourceLoader.Release(handle);
            }
            handles.Clear();
            sprites.Clear();
        }
    }
}
