using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>幸存者尸潮模型，负责保存尸潮进度、生成请求和波次计时。</summary>
    public sealed class SurvivorHordeModel : AbstractModel
    {
        internal readonly SurvivorHordeState Horde=new();
        internal readonly List<SurvivorActivationRequest> Requests=new();
        internal bool Initialized;
        internal float WaveClock;
        internal int NearbySpawnSequence,WaveSide,WarmIndex;

        internal void Clear()
        {
            Horde.Clear();Requests.Clear();Initialized=false;WaveClock=0;NearbySpawnSequence=WaveSide=WarmIndex=0;
        }

        protected override void OnInit() { }
    }
}
