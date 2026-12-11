using System.Collections.Generic;
using QFramework;

namespace Game
{
    /// <summary>尸潮运行账本、分帧请求与波次时钟由 Horde System 独占。</summary>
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
