using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>为幸存者角色界面按配置异步加载头像，并在界面卸载时释放资源句柄。</summary>
    public sealed class SurvivorCharacterPortraitSet
    {
        private readonly Dictionary<int, Sprite> sprites = new Dictionary<int, Sprite>();
        private readonly List<ResourceLoadHandle> handles = new List<ResourceLoadHandle>();
        private bool loadAttempted;
        private bool released;

        /// <summary>读取头像目录并保留加载句柄；每张头像成功后通知当前界面刷新可见卡片。</summary>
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

        /// <summary>归还此界面持有的全部异步加载句柄。</summary>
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
