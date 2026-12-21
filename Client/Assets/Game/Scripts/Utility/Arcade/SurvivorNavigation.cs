using System;
using System.Collections.Generic;
using UnityEngine;
namespace Game
{
    /// <summary>为敌人寻找避开固定障碍的路线，并让同类敌人共用路线数据。</summary>
    public sealed class SurvivorNavigation
    {
        /// <summary>地图路线网格中每个小格的边长。</summary>
        private const float Cell=.4f;
        /// <summary>场地大小和敌人体型，用来判断敌人能否通过狭窄位置。</summary>
        private readonly float width,height,radius;
        /// <summary>路线网格的行列数，以及每个格子是否可以通行。</summary>
        private readonly int columns,rows;
        private readonly bool[] walkable;
        /// <summary>记录相邻小格之间能否通行；地图建立后不再重复检查。</summary>
        private readonly byte[] connections;
        /// <summary>查找路线时复用的距离和等待列表，供同一种敌人共用。</summary>
        private readonly int[] distance,queue;
        /// <summary>地图障碍信息，以及敌人当前追踪的目标位置。</summary>
        private readonly ObstacleBounds[] obstacles;
        /// <summary>把障碍范围按敌人体型向外扩展，便于检查敌人身体能否通过。</summary>
        private readonly struct ObstacleBounds
        {
            public readonly double X,Y,HalfX,HalfY,MinX,MaxX,MinY,MaxY;
            public ObstacleBounds(ArcadeObstacleDefinition obstacle,float bodyRadius)
            {
                X=obstacle.Center.x;Y=obstacle.Center.y;
                HalfX=obstacle.HalfExtents.x+bodyRadius-.00001;HalfY=obstacle.HalfExtents.y+bodyRadius-.00001;
                MinX=X-HalfX;MaxX=X+HalfX;MinY=Y-HalfY;MaxY=Y+HalfY;
            }
        }
        private int goal=-1;
        /// <summary>创建路线网格并检查各格和相邻格是否可通行。</summary>
        public SurvivorNavigation(float halfWidth,float halfHeight,float bodyRadius,IReadOnlyList<ArcadeObstacleDefinition> blocking)
        {
            width=halfWidth;height=halfHeight;radius=bodyRadius;
            obstacles=new ObstacleBounds[blocking.Count];
            for(int i=0;i<obstacles.Length;i++)obstacles[i]=new ObstacleBounds(blocking[i],radius);
            columns=Mathf.FloorToInt((width-radius)*2/Cell)+1;rows=Mathf.FloorToInt((height-radius)*2/Cell)+1;
            walkable=new bool[columns*rows];distance=new int[walkable.Length];queue=new int[walkable.Length];connections=new byte[walkable.Length];
            for(int i=0;i<walkable.Length;i++)walkable[i]=Clear(Point(i));
            for(int i=0;i<walkable.Length;i++)
            {
                if(i%columns+1<columns)Connect(i,i+1,2,1);
                if(i/columns+1<rows)Connect(i,i+columns,8,4);
            }
        }
        /// <summary>检查两个相邻格之间是否能直线通行，并记录两个方向的结果。</summary>
        private void Connect(int a,int b,byte forward,byte backward)
        {
            if(!walkable[a]||!walkable[b]||!CanTravel(Point(a),Point(b)))return;
            connections[a]|=forward;connections[b]|=backward;
        }
        private Vector2 Point(int i)=>new Vector2(-width+radius+i%columns*Cell,-height+radius+i/columns*Cell);
        private bool Clear(Vector2 p)
        {
            if(Mathf.Abs(p.x)>width-radius+.001f||Mathf.Abs(p.y)>height-radius+.001f)return false;
            for(int i=0;i<obstacles.Length;i++){var o=obstacles[i];if(Math.Abs((double)p.x-o.X)<o.HalfX&&Math.Abs((double)p.y-o.Y)<o.HalfY)return false;}
            return true;
        }
        /// <summary>检查两点之间的直线路径是否穿过障碍；贴着障碍边缘移动允许通过。</summary>
        public bool CanTravel(Vector2 a,Vector2 b)
        {
            if(!Clear(a)||!Clear(b))return false;
            // 使用与路径检查相同的坐标计算范围，避免浮点取整让边缘障碍被漏掉。
            double dx=b.x-a.x,dy=b.y-a.y,endX=a.x+dx,endY=a.y+dy;
            double minX=Math.Min(Math.Min(a.x,b.x),endX),maxX=Math.Max(Math.Max(a.x,b.x),endX);
            double minY=Math.Min(Math.Min(a.y,b.y),endY),maxY=Math.Max(Math.Max(a.y,b.y),endY);
            for(int i=0;i<obstacles.Length;i++)
            {
                var obstacle=obstacles[i];
                // 只跳过与路径范围完全不相交的障碍，贴边情况仍继续精确检查。
                if(maxX<obstacle.MinX||minX>obstacle.MaxX||maxY<obstacle.MinY||minY>obstacle.MaxY)continue;
                double enter=0,exit=1;
                if(Slab(a.x,dx,obstacle.MinX,obstacle.MaxX,ref enter,ref exit)&&
                   Slab(a.y,dy,obstacle.MinY,obstacle.MaxY,ref enter,ref exit)&&enter<exit)return false;
            }
            return true;
        }
        private static bool Slab(double origin,double delta,double minimum,double maximum,ref double enter,ref double exit)
        {
            if(Math.Abs(delta)<1e-12)return origin>minimum&&origin<maximum;
            double first=(minimum-origin)/delta,last=(maximum-origin)/delta;
            if(first>last){double swap=first;first=last;last=swap;}
            enter=Math.Max(enter,first);exit=Math.Min(exit,last);return enter<exit;
        }
        private int Nearest(Vector2 p,bool reachable)
        {
            int found=-1;float best=float.MaxValue;
            int x=Mathf.Clamp(Mathf.RoundToInt((p.x+width-radius)/Cell),0,columns-1),y=Mathf.Clamp(Mathf.RoundToInt((p.y+height-radius)/Cell),0,rows-1);
            // 先检查目标附近九个格子；附近没有可用位置时再检查整张地图。
            for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++){int xx=x+dx,yy=y+dy;if(xx>=0&&xx<columns&&yy>=0&&yy<rows)Consider(yy*columns+xx,p,reachable,ref found,ref best);}
            if(found>=0)return found;
            for(int i=0;i<walkable.Length;i++)Consider(i,p,reachable,ref found,ref best);
            return found;
        }
        private void Consider(int i,Vector2 p,bool reachable,ref int found,ref float best)
        {
            if(!walkable[i]||reachable&&distance[i]<0)return;
            float d=(Point(i)-p).sqrMagnitude;if(d>=best||reachable&&!CanTravel(p,Point(i)))return;best=d;found=i;
        }
        /// <summary>目标进入新的地图格时重新计算路线，其余情况沿用已有路线。</summary>
        public void SetTarget(Vector2 target)
        {
            int next=Nearest(target,false);if(next==goal)return;goal=next;Array.Fill(distance,-1);if(goal<0)return;
            int head=0,tail=0;queue[tail++]=goal;distance[goal]=0;
            while(head<tail){int at=queue[head++];byte links=connections[at];
                if((links&1)!=0)Visit(at,at-1,ref tail);if((links&2)!=0)Visit(at,at+1,ref tail);
                if((links&4)!=0)Visit(at,at-columns,ref tail);if((links&8)!=0)Visit(at,at+columns,ref tail);}
        }
        private void Visit(int from,int to,ref int tail){if(distance[to]>=0)return;distance[to]=distance[from]+1;queue[tail++]=to;}
        /// <summary>检查位置是否能通过没有障碍的路线到达目标，而非只检查当前位置。</summary>
        public bool IsReachable(Vector2 position)=>goal>=0&&Clear(position)&&Nearest(position,true)>=0;
        /// <summary>沿路线向目标移动；直线路径畅通时直接前往目标。</summary>
        public Vector2 Move(Vector2 position,Vector2 target,float amount)
        {
            if(amount<=0||goal<0)return position;if(CanTravel(position,target))return Vector2.MoveTowards(position,target,amount);
            int x=Mathf.Clamp(Mathf.RoundToInt((position.x+width-radius)/Cell),0,columns-1),y=Mathf.Clamp(Mathf.RoundToInt((position.y+height-radius)/Cell),0,rows-1);
            int best=-1;float score=float.MaxValue;
            for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++){int xx=x+dx,yy=y+dy;if(xx<0||xx>=columns||yy<0||yy>=rows)continue;int at=yy*columns+xx;if(distance[at]<0||!walkable[at])continue;float candidate=distance[at]*Cell*1.01f+Vector2.Distance(position,Point(at));if(candidate>=score||!CanTravel(position,Point(at)))continue;best=at;score=candidate;}
            if(best<0)best=Nearest(position,true);return best<0?position:Vector2.MoveTowards(position,Point(best),amount);
        }
    }
}
