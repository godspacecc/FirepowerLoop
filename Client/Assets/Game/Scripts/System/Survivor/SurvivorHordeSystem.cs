using System;
using FirepowerLoop.Arcade;
using Unity.Profiling;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>尸潮管理，负责准备尸潮敌人并按波次安排生成。</summary>
    public sealed class SurvivorHordeSystem : AbstractSystem
    {
        private static readonly ProfilerMarker TickMarker=new ProfilerMarker(ProfilerCategory.Scripts,"FirepowerLoop.Horde.Tick");
        private SurvivorConfiguration config;
        private SurvivorHordeModel Model=>this.GetModel<SurvivorHordeModel>();
        private SurvivorEnemySystem Enemies=>this.GetSystem<SurvivorEnemySystem>();

        public int NearbySpawnSequence{get=>Model.NearbySpawnSequence;set=>Model.NearbySpawnSequence=value;}

        public SurvivorHordeSystem(SurvivorConfiguration configuration=null)=>config=configuration;
        protected override void OnInit() { }
        protected override void OnDeinit()=>Stop();

        public void Configure(SurvivorConfiguration configuration)
        {
            config=configuration??throw new ArgumentNullException(nameof(configuration));
        }

        public void BeginRun()=>Model.Clear();
        public void Stop()=>Model.Clear();

        /// <summary>每帧最多预热一个敌人表现，确保资源准备完成后再交接战场。</summary>
        public bool TryPreparePresentation(out bool complete,out string error)
        {
            complete=false;error=null;int count=Enemies.HordeRosterCount;
            if(count<=0){error="尸潮敌池尚未准备";return false;}
            if(Model.WarmIndex>=count){complete=true;return true;}
            int desired=Math.Max(config.HordeActivationBudget,config.HordeGridSize);
            if(!Enemies.TryPrewarmHordeEnemy(Enemies.HordeRosterEntryId(Model.WarmIndex),desired,out bool warmed,out error))return false;
            if(warmed)Model.WarmIndex++;
            complete=Model.WarmIndex>=count;
            if(complete)Enemies.UpdateNavigationTargets();
            return true;
        }

        /// <summary>按波次新增远场敌群，并按预算逐只展开为普通敌人实体。</summary>
        public bool Tick(float dt)
        {
            using var sample=TickMarker.Auto();
            if(config.HordeGridSize<=0)return false;
            if(!Enemies.TryGetSurvivorViewBounds(out _))
            {
                if(Model.Initialized){Enemies.ReportHordeFailure("尸潮相机范围暂不可用，请返回菜单重新进入");return true;}
                return false;
            }
            Enemies.UpdateNavigationTargets();
            if(!Model.Initialized){Model.Initialized=true;Model.WaveClock=NextScatterInterval();}
            Model.WaveClock-=dt;
            if(Model.WaveClock<=0){SpawnWave();Model.WaveClock=NextScatterInterval();}
            Model.Horde.Reserve(-Enemies.HalfWidth,-Enemies.HalfHeight,Enemies.HalfWidth,Enemies.HalfHeight,config.HordeActivationBudget,Model.Requests);
            foreach(var request in Model.Requests)
            {
                var position=new Vector2(request.X,request.Y);
                if(!Enemies.IsHordeFloor(position.x,position.y,false)){Model.Horde.Defer(request.Id);continue;}
                if(!Enemies.TryActivateHordeRequest(request))return true;
                Model.Horde.Commit(request.Id);
            }
            return true;
        }

        private void SpawnWave()
        {
            int side=Enemies.NextEnemyRandomInt(4);Model.WaveSide++;
            for(int i=0;i<config.HordeSpawnAttempts;i++)
            {
                float x=((float)Enemies.NextEnemyRandomDouble()*2-1)*(Enemies.HalfWidth-3);
                float y=((float)Enemies.NextEnemyRandomDouble()*2-1)*(Enemies.HalfHeight-3);
                if(side==0)x=-Enemies.HalfWidth+3;else if(side==1)y=Enemies.HalfHeight-3;else if(side==2)x=Enemies.HalfWidth-3;else y=-Enemies.HalfHeight+3;
                var position=new Vector2(x,y);
                if(!Enemies.IsHordeFloor(x,y)||!Enemies.IsArenaSpawnHidden(position,2))continue;
                var choice=Enemies.SelectHordeChoice(side);Model.Horde.Add(side,choice.EnemyId,x,y,choice.Speed,1);return;
            }
        }

        private float NextScatterInterval()=>config.HordeWaveSeconds*(.65f+(float)Enemies.NextEnemyRandomDouble()*.7f);
    }
}
