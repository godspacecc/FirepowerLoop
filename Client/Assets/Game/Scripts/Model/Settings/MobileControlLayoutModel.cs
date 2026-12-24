using System;
using Newtonsoft.Json;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>手机摇杆布局数据，负责保存摇杆的位置和尺寸。</summary>
    [Serializable]
    public sealed class MobileStickLayoutData
    {
        [JsonProperty("x")] public float X { get; set; }
        [JsonProperty("y")] public float Y { get; set; }
        [JsonProperty("scale")] public float Scale { get; set; } = 1f;
        [JsonProperty("opacity")] public float Opacity { get; set; } = 1f;

        public MobileStickLayoutData Clone() => new MobileStickLayoutData
        { X = X, Y = Y, Scale = Scale, Opacity = Opacity };

        internal void Sanitize()
        {
            X = Finite(X, .18f, 0f, 0.48f);
            Y = Finite(Y, .24f, 0f, 0.55f);
            Scale = Finite(Scale, 1f, 0.7f, 1.5f);
            Opacity = Finite(Opacity, 1f, 0.25f, 1f);
        }

        private static float Finite(float value, float fallback, float min, float max) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);
    }

    /// <summary>手机布局编辑器中可以单独调整的按钮。</summary>
    public enum MobileLayoutButton
    {
        /// <summary>手机操作界面上的暂停按钮。</summary>
        Pause,
        /// <summary>手机操作界面上的换弹按钮。</summary>
        Reload
    }

    /// <summary>手机按钮布局数据，负责保存按钮的位置和尺寸。</summary>
    [Serializable]
    public sealed class MobileButtonLayoutData
    {
        [JsonProperty("x")] public float X { get; set; }
        [JsonProperty("y")] public float Y { get; set; }
        public MobileButtonLayoutData Clone() => new MobileButtonLayoutData { X = X, Y = Y };
        internal void Sanitize(MobileButtonLayoutData defaults)
        {
            X = float.IsNaN(X) || float.IsInfinity(X) ? defaults.X : Mathf.Clamp01(X);
            Y = float.IsNaN(Y) || float.IsInfinity(Y) ? defaults.Y : Mathf.Clamp01(Y);
        }
    }

    /// <summary>手机战斗界面三块信息栏的类别。</summary>
    public enum MobileLayoutHud
    {
        /// <summary>显示玩家状态效果的信息栏。</summary>
        Status,
        /// <summary>显示玩家生命值的信息栏。</summary>
        Health,
        /// <summary>显示当前武器的信息栏。</summary>
        Weapon
    }

    /// <summary>手机HUD布局数据，负责保存战斗信息栏的位置和尺寸。</summary>
    [Serializable]
    public sealed class MobileHudLayoutData
    {
        [JsonProperty("x")] public float X { get; set; }
        [JsonProperty("y")] public float Y { get; set; }
        [JsonProperty("scale")] public float Scale { get; set; } = 1f;
        public MobileHudLayoutData Clone() => new MobileHudLayoutData { X = X, Y = Y, Scale = Scale };
        internal void Sanitize(MobileHudLayoutData defaults)
        {
            X = float.IsNaN(X) || float.IsInfinity(X) ? defaults.X : Mathf.Clamp01(X);
            Y = float.IsNaN(Y) || float.IsInfinity(Y) ? defaults.Y : Mathf.Clamp01(Y);
            Scale = float.IsNaN(Scale) || float.IsInfinity(Scale) ? 1f : Mathf.Clamp(Scale, .7f, 1.5f);
        }
    }

    /// <summary>手机操作布局数据，负责保存手机操作界面的布局。</summary>
    [Serializable]
    public sealed class MobileControlLayoutData
    {
        [JsonProperty("move")] public MobileStickLayoutData Move { get; set; } =
            new MobileStickLayoutData { X = .18f, Y = .24f };
        [JsonProperty("pause")] public MobileButtonLayoutData Pause { get; set; } = DefaultButton(MobileLayoutButton.Pause);
        [JsonProperty("reload")] public MobileButtonLayoutData Reload { get; set; } = DefaultButton(MobileLayoutButton.Reload);
        [JsonProperty("status")] public MobileHudLayoutData Status { get; set; } = DefaultHud(MobileLayoutHud.Status);
        [JsonProperty("health")] public MobileHudLayoutData Health { get; set; } = DefaultHud(MobileLayoutHud.Health);
        [JsonProperty("weapon")] public MobileHudLayoutData Weapon { get; set; } = DefaultHud(MobileLayoutHud.Weapon);

        public MobileControlLayoutData Clone() => new MobileControlLayoutData
        {
            Move = Move?.Clone(), Pause = Pause?.Clone(), Reload = Reload?.Clone(),
            Status = Status?.Clone(), Health = Health?.Clone(), Weapon = Weapon?.Clone()
        }.Sanitize();

        public MobileButtonLayoutData Button(MobileLayoutButton id) => id switch
        {
            MobileLayoutButton.Pause => Pause,
            MobileLayoutButton.Reload => Reload,
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };

        private static MobileButtonLayoutData DefaultButton(MobileLayoutButton id) => id switch
        {
            MobileLayoutButton.Pause => new MobileButtonLayoutData { X = 1818f / 1920f, Y = 1016f / 1080f },
            // 默认与左侧移动摇杆左右对称，玩家仍可单独保存按钮位置。
            MobileLayoutButton.Reload => new MobileButtonLayoutData { X = .82f, Y = .24f },
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };

        public MobileHudLayoutData Hud(MobileLayoutHud id) => id switch
        {
            MobileLayoutHud.Status => Status, MobileLayoutHud.Health => Health,
            MobileLayoutHud.Weapon => Weapon, _ => throw new ArgumentOutOfRangeException(nameof(id))
        };

        private static MobileHudLayoutData DefaultHud(MobileLayoutHud id) => id switch
        {
            MobileLayoutHud.Status => new MobileHudLayoutData { X = 904f / 1920f, Y = 130f / 1080f },
            MobileLayoutHud.Health => new MobileHudLayoutData { X = .5f, Y = 67f / 1080f },
            MobileLayoutHud.Weapon => new MobileHudLayoutData { X = 1034f / 1920f, Y = 130f / 1080f },
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };

        /// <summary>返回适配当前屏幕的布局副本；玩家未调整的位置仍按默认间距排列。</summary>
        public MobileHudLayoutData HudForDisplay(MobileLayoutHud id, Vector2 areaSize)
        {
            var value = Hud(id).Clone();
            var defaults = DefaultHud(id);
            // 仅迁移旧版原始默认位置；玩家自行拖动过的中心与缩放保持原值。
            var oldX = id == MobileLayoutHud.Status ? 904f / 1920f : id == MobileLayoutHud.Health ? .5f : 984f / 1920f;
            var oldY = id == MobileLayoutHud.Status ? 170f / 1080f : id == MobileLayoutHud.Health ? 107f / 1080f : 54f / 1080f;
            if (Mathf.Approximately(value.Y, oldY) &&
                (Mathf.Approximately(value.X, oldX) || id == MobileLayoutHud.Weapon && Mathf.Approximately(value.X, .5f)))
            { value.X = defaults.X; value.Y = defaults.Y; }
            // 旧版默认武器栏中心为屏幕中线；仅适配这一默认位置，保留已拖动的玩家布局。
            if (id == MobileLayoutHud.Weapon && Mathf.Approximately(value.X, .5f) && Mathf.Approximately(value.Y, defaults.Y))
                value.X = defaults.X;
            if (areaSize.x > 0 && areaSize.y > 0 && Mathf.Approximately(value.X, defaults.X) && Mathf.Approximately(value.Y, defaults.Y))
            {
                value.X = .5f + (defaults.X - .5f) * 1920f / areaSize.x;
                value.Y = defaults.Y * 1080f / areaSize.y;
            }
            return value;
        }

        public MobileControlLayoutData Sanitize()
        {
            Move ??= new MobileControlLayoutData().Move;
            Move.Sanitize();
            MigrateDefaultStick(Move);
            Pause ??= DefaultButton(MobileLayoutButton.Pause);
            Reload ??= DefaultButton(MobileLayoutButton.Reload);
            // 仅迁移旧默认按钮位置；保留玩家主动拖动保存的位置。
            MigrateDefaultButton(Pause, .95f, .93f, MobileLayoutButton.Pause);
            MigrateDefaultButton(Pause, .05f, .93f, MobileLayoutButton.Pause);
            foreach (MobileLayoutButton id in Enum.GetValues(typeof(MobileLayoutButton))) Button(id).Sanitize(DefaultButton(id));
            Status ??= DefaultHud(MobileLayoutHud.Status);
            Health ??= DefaultHud(MobileLayoutHud.Health);
            Weapon ??= DefaultHud(MobileLayoutHud.Weapon);
            foreach (MobileLayoutHud id in Enum.GetValues(typeof(MobileLayoutHud))) Hud(id).Sanitize(DefaultHud(id));
            return this;
        }

        /// <summary>载入旧版默认按钮位置时改用当前默认位置，不覆盖玩家自定义的位置。</summary>
        private static void MigrateDefaultButton(MobileButtonLayoutData value, float oldX, float oldY, MobileLayoutButton id)
        {
            if (!Mathf.Approximately(value.X, oldX) || !Mathf.Approximately(value.Y, oldY)) return;
            var defaults = DefaultButton(id);
            value.X = defaults.X;
            value.Y = defaults.Y;
        }

        /// <summary>只更新旧版摇杆默认位置；保留玩家设置的尺寸、透明度和自定义位置。</summary>
        private static void MigrateDefaultStick(MobileStickLayoutData value)
        {
            const float oldX = 220f / 1920f;
            if (!Mathf.Approximately(value.X, oldX) || !Mathf.Approximately(value.Y, 205f / 1080f)) return;
            value.X = .18f;
            value.Y = .24f;
        }
    }

    public readonly struct MobileControlLayoutChangedEvent { }

    /// <summary>手机操作布局模型，负责保存本机已设置的操作布局。</summary>
    public sealed class MobileControlLayoutModel : AbstractModel
    {
        private MobileControlLayoutData current = new MobileControlLayoutData();
        protected override void OnInit() { }
        public MobileControlLayoutData ToData() => current.Clone();
        public void Apply(MobileControlLayoutData data) =>
            current = (data ?? new MobileControlLayoutData()).Clone();
    }
}
