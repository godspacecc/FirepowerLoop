using System;

namespace FirepowerLoop.Arcade
{
    /// <summary>计算墓穴敌人起身、乌鸦现身和暗影换位的动作阶段；画面根据经过时间显示动作。</summary>
    public struct ArcadeStageEnemyState
    {
        /// <summary>动作阶段：追击、越过墓沿、乌鸦降临或被打倒后的蓝影换位。</summary>
        public int Phase;
        /// <summary>暗影只允许重生一次；已消费的次数随同一实体保留。</summary>
        public int RevivesRemaining;
        /// <summary>当前阶段已持续时间，以及动作起点位置。</summary>
        public float Age, OriginX, OriginY;
    }

    /// <summary>客户端和服务端共用动作时长与墓穴位置；不创建敌人，也不决定伤害。</summary>
    public static class ArcadeNextStageEnemyRules
    {
        /// <summary>两类特色敌人的编号，以及地图布局中的墓穴数量。</summary>
        public const int GraveKind=18, ShadowKind=19, TombCount=16;
        /// <summary>地面起点和越过墓沿后的落脚距离，已经算入敌人的碰撞半径。</summary>
        public const float GraveOriginOffset=.35f, GraveLandingOffset=2.85f;
        /// <summary>墓地固定为四列四排；坐标对应地图中墓碑的中心位置。</summary>
        public static void GraveTomb(int index,out float x,out float z)
        {
            if(index<0||index>=TombCount)throw new ArgumentOutOfRangeException(nameof(index));
            x=TombAxis(index%4);z=TombAxis(index/4);
        }
        /// <summary>中央通路两侧的四排墓穴，位置与实际地图一致。</summary>
        private static float TombAxis(int index)=>index==0?-13:index==1?-8:index==2?8:13;
        /// <summary>返回这帧是否仍在现身；动作完成帧不会攻击，下一帧才开始追击。</summary>
        public static bool Advance(ref ArcadeStageEnemyState state,float seconds,ArcadeContentTuning tuning)
        {
            if(state.Phase==0)return false;
            if(!ArcadeRoundContentRules.Finite(seconds)||seconds<=0)return true;
            float duration=state.Phase==1?tuning.SkillPeriod:state.Phase==2?tuning.SkillWarning:tuning.EventWarning;
            state.Age+=seconds;
            if(state.Age>=duration){state.Phase=0;state.Age=0;}
            return true;
        }
    }
}
