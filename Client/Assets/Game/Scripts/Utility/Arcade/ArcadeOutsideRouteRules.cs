using System;
namespace FirepowerLoop.Arcade
{
    /// <summary>计算普通敌人从场外进入的路线；不改变玩家可移动范围或特殊入场方式。</summary>
    public static class ArcadeOutsideRouteRules
    {
        /// <summary>沿入口方向把路线延长到场外；保证敌人身体避开障碍，入口已在场外时不再延长。</summary>
        public static bool TryStart(ArcadeRoundLayoutParameters layout,int entryIndex,float halfWidth,float halfHeight,float radius,out ArcadeOutsideEntryState state)
        {
            state=default;
            if(layout==null||layout.ArenaConfigNumber==21||layout.OutsideEntryDistance<=0||entryIndex<0||entryIndex>=layout.Entries.Count||
                halfWidth<=0||halfHeight<=0||radius<=0)return false;
            var entry=layout.Entries[entryIndex];
            if(!layout.IsWalkable(entry.X,entry.Y,radius,halfWidth,halfHeight))return false;
            bool horizontal=Math.Abs(entry.X)/halfWidth>Math.Abs(entry.Y)/halfHeight;
            float x=horizontal?Math.Sign(entry.X)*(halfWidth+layout.OutsideEntryDistance):entry.X;
            float z=horizontal?entry.Y:Math.Sign(entry.Y)*(halfHeight+layout.OutsideEntryDistance);
            foreach(var obstacle in layout.Obstacles)
                if(!IsPlayerMouthCap(layout,obstacle)&&Intersects(x,z,entry.X,entry.Y,obstacle,radius))return false;
            return ArcadeOutsideEntryRules.TryStart(x,z,entry.X,entry.Y,out state);
        }
        /// <summary>沿原路线向场外搜索画面看不到的出生点；最多尝试 64 次，碰到实体障碍或找不到时返回失败。</summary>
        public static bool TryExtendToHidden(ArcadeRoundLayoutParameters layout,ArcadeOutsideEntryState original,float radius,
            Func<float,float,bool> isHidden,out ArcadeOutsideEntryState state)
        {
            state=default;
            if(layout==null||isHidden==null||!original.Active||original.Distance<=0||radius<=0)return false;
            float dx=(original.StartX-original.TargetX)/original.Distance,dz=(original.StartZ-original.TargetZ)/original.Distance;
            float step=Math.Max(1,layout.OutsideEntryDistance);
            for(int i=0;i<64;i++)
            {
                float x=original.StartX+dx*step*i,z=original.StartZ+dz*step*i;
                foreach(var obstacle in layout.Obstacles)
                    if(!IsPlayerMouthCap(layout,obstacle)&&Intersects(x,z,original.TargetX,original.TargetZ,obstacle,radius))return false;
                if(isHidden(x,z))return ArcadeOutsideEntryRules.TryStart(x,z,original.TargetX,original.TargetZ,out state);
            }
            return false;
        }
        /// <summary>为旧路线和挑战模式寻找无障碍的入口；先尝试原出生方向，再依次检查场地四边。</summary>
        public static bool TryStartFallback(ArcadeRoundLayoutParameters tuning,float preferredX,float preferredZ,float halfWidth,float halfHeight,
            float radius,System.Collections.Generic.IReadOnlyList<ArcadeLayoutObstacle> obstacles,out ArcadeOutsideEntryState state)
        {
            state=default;
            if(tuning==null||tuning.OutsideEntryDistance<=0||halfWidth<=radius*2||halfHeight<=radius*2)return false;
            int first=Math.Abs(preferredX)/halfWidth>Math.Abs(preferredZ)/halfHeight?(preferredX<0?0:1):(preferredZ<0?2:3);
            for(int n=0;n<4;n++)
            {
                int side=(first+n)%4;bool horizontal=side<2;float bound=horizontal?halfWidth:halfHeight;
                float lateral=horizontal?halfHeight:halfWidth;float preferred=horizontal?preferredZ:preferredX;
                int count=(int)Math.Ceiling((lateral-radius*2)*2/(radius*2));
                for(int j=-1;j<=count;j++)
                {
                    float lane=j<0?Math.Max(-lateral+radius*2,Math.Min(lateral-radius*2,preferred)):
                        -lateral+radius*2+j*(lateral-radius*2)*2/Math.Max(1,count);
                    float sign=side==0||side==2?-1:1;
                    float tx=horizontal?sign*(bound-radius*2):lane,tz=horizontal?lane:sign*(bound-radius*2);
                    float sx=horizontal?sign*(bound+tuning.OutsideEntryDistance):lane,sz=horizontal?lane:sign*(bound+tuning.OutsideEntryDistance);
                    bool blocked=false;
                    foreach(var o in obstacles)if(Intersects(sx,sz,tx,tz,o,radius)){blocked=true;break;}
                    if(!blocked&&ArcadeOutsideEntryRules.TryStart(sx,sz,tx,tz,out state))return true;
                }
            }
            return false;
        }
        /// <summary>保留原地、潜地和空降等特殊登场；背桶或疾跑中的敌人仍使用普通场外路线。</summary>
        public static bool HasSpecialArrival(int kind,int phase,bool boss,bool dock,bool island)
            =>phase!=0||boss||dock||island||kind==4||kind==11||kind==13;
        /// <summary>只忽略三张地图入口处的薄挡片；实体墙和其他阻挡行走的障碍仍会挡住敌人。</summary>
        public static bool IsPlayerMouthCap(ArcadeRoundLayoutParameters layout,ArcadeLayoutObstacle o)
        {
            if(o.BlocksProjectiles)return false;
            bool horizontal=Near(o.HalfWidth,.2f),vertical=Near(o.HalfHeight,.2f);
            if(layout.ArenaConfigNumber==23)
                return horizontal&&Near(Math.Abs(o.X),26.9f)&&Near(o.Y,0)&&Near(o.HalfHeight,4.2f)||vertical&&Near(Math.Abs(o.Y),26.9f)&&Near(o.X,0)&&Near(o.HalfWidth,4.2f);
            if(layout.ArenaConfigNumber==24)
                return horizontal&&Near(Math.Abs(o.X),27.9f)&&Near(o.Y,0)&&Near(o.HalfHeight,5)||vertical&&Near(Math.Abs(o.Y),27.9f)&&Near(o.X,0)&&Near(o.HalfWidth,5);
            if(layout.ArenaConfigNumber==25)
                return horizontal&&Near(Math.Abs(o.X),25)&&Near(Math.Abs(o.Y),9)&&Near(o.HalfHeight,5)||vertical&&Near(Math.Abs(o.Y),23)&&Near(Math.Abs(o.X),11)&&Near(o.HalfWidth,5.5f);
            return false;
        }
        /// <summary>检查路线是否穿过矩形障碍；障碍按敌人半径加宽，路线中途也会检查。</summary>
        public static bool Intersects(float ax,float az,float bx,float bz,ArcadeLayoutObstacle o,float radius)
            => TryIntersect(ax, az, bx, bz, o, radius, out _);

        /// <summary>返回线段最先进入障碍的位置比例。</summary>
        internal static bool TryIntersect(float ax, float az, float bx, float bz, ArcadeLayoutObstacle o,
            float radius, out float fraction, bool includeTouch = false)
        {
            double enter=0,exit=1;
            bool hit = Slab(ax,bx-ax,o.X-o.HalfWidth-radius,o.X+o.HalfWidth+radius,ref enter,ref exit,includeTouch)&&
                Slab(az,bz-az,o.Y-o.HalfHeight-radius,o.Y+o.HalfHeight+radius,ref enter,ref exit,includeTouch);
            fraction = hit ? (float)enter : 1f;
            return hit;
        }
        /// <summary>检查一条线段是否穿过单轴范围。</summary>
        private static bool Slab(double start, double delta, double min, double max, ref double enter,
            ref double exit, bool includeTouch)
        {
            if (Math.Abs(delta) < 1e-12)
                return includeTouch ? start >= min && start <= max : start > min && start < max;
            double first = (min - start) / delta;
            double second = (max - start) / delta;
            enter = Math.Max(enter, Math.Min(first, second));
            exit = Math.Min(exit, Math.Max(first, second));
            return includeTouch ? enter <= exit : enter < exit;
        }
        /// <summary>比较入口位置时允许 1 毫米误差；地图配置变化后要重新检查例外位置。</summary>
        private static bool Near(float a,float b)=>Math.Abs(a-b)<.001f;
    }
}
