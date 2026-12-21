using System;

namespace Game
{
    /// <summary>
    /// 保存一次音频播放所需的播放器和资源；播放停止或结束时负责释放它们并通知调用方。
    /// </summary>
    public readonly struct AudioPlaybackHandle : IEquatable<AudioPlaybackHandle>
    {
        public static readonly AudioPlaybackHandle Empty = new AudioPlaybackHandle(0);

        internal AudioPlaybackHandle(long id)
        {
            Id = id;
        }

        internal long Id { get; }
        public bool IsValid => Id > 0;

        public bool Equals(AudioPlaybackHandle other)
        {
            return Id == other.Id;
        }

        public override bool Equals(object obj)
        {
            return obj is AudioPlaybackHandle other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Id.GetHashCode();
        }
    }
}
