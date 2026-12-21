using System;
using System.Collections.Generic;

namespace Game
{
    /// <summary>一只即将进入画面的敌人及其地图位置。</summary>
    public readonly struct SurvivorActivationRequest
    {
        /// <summary>本次生成请求的唯一编号，防止旧请求影响新一局。</summary>
        public readonly long Id;
        /// <summary>敌人所属地图区域。</summary>
        public readonly int Region;
        public readonly string EnemyId;
        public readonly float X, Y, Speed;
        internal SurvivorActivationRequest(long id, int region, string enemyId, float x, float y, float speed)
        { Id=id; Region=region; EnemyId=enemyId; X=x; Y=y; Speed=speed; }
    }

    /// <summary>合并记录远处敌人的数量，敌人进入画面附近时再逐个创建。</summary>
    public sealed class SurvivorHordeState
    {
        /// <summary>同一地区、位置、种类和速度的远处敌人可以合并计数。</summary>
        private sealed class Group
        {
            public int Region;
            public string EnemyId;
            public float X,Y,Speed;
            public long Count;
            public readonly List<SurvivorActivationRequest> Pending=new List<SurvivorActivationRequest>();
        }
        /// <summary>按固定顺序保存敌群，确保每次生成选择顺序一致。</summary>
        private readonly List<Group> groups=new List<Group>();
        private readonly Dictionary<long,Group> reservations=new Dictionary<long,Group>();
        private long nextId;
        /// <summary>当前记录的远处敌人总数；创建实体成功前不会扣减。</summary>
        public long TotalCount { get; private set; }
        public int GroupCount=>groups.Count;

        /// <summary>把敌人数量加入对应敌群；参数无效或总数溢出时不会修改记录。</summary>
        public void Add(int region,string enemyId,float x,float y,float speed,long count)
        {
            if(string.IsNullOrWhiteSpace(enemyId)||!Finite(x)||!Finite(y)||!Finite(speed)||speed<0||count<=0)
                throw new ArgumentException("远场敌群参数无效");
            long total=checked(TotalCount+count);
            foreach(var g in groups)
                if(g.Region==region&&g.EnemyId==enemyId&&g.X==x&&g.Y==y&&g.Speed==speed)
                {g.Count=checked(g.Count+count);TotalCount=total;return;}
            groups.Add(new Group{Region=region,EnemyId=enemyId,X=x,Y=y,Speed=speed,Count=count});
            TotalCount=total;
        }

        /// <summary>找出指定画面范围内需要创建的敌人。</summary>
        public SurvivorActivationRequest[] Reserve(float minX,float minY,float maxX,float maxY,int budget)
        {
            var output=new List<SurvivorActivationRequest>();
            Reserve(minX,minY,maxX,maxY,budget,output);
            return output.ToArray();
        }

        /// <summary>准备画面范围内的敌人生成请求；请求未完成前重复调用会返回同一批请求。</summary>
        public void Reserve(float minX,float minY,float maxX,float maxY,int budget,List<SurvivorActivationRequest> output)
        {
            if(output==null)throw new ArgumentNullException(nameof(output));
            if(!Finite(minX)||!Finite(minY)||!Finite(maxX)||!Finite(maxY)||maxX<minX||maxY<minY||budget<0)
                throw new ArgumentException("远场展开范围或预算无效");
            output.Clear();
            foreach(var g in groups)
            {
                if(output.Count>=budget)break;
                if(g.X<minX||g.X>maxX||g.Y<minY||g.Y>maxY)continue;
                int take=(int)Math.Min(g.Count,budget-output.Count);
                // 先确认请求编号还有足够余量，再创建这一批请求。
                checked { _=nextId+Math.Max(0,take-g.Pending.Count); }
                for(int i=0;i<take;i++)
                {
                    if(i==g.Pending.Count)
                    {
                        var request=new SurvivorActivationRequest(++nextId,g.Region,g.EnemyId,g.X,g.Y,g.Speed);
                        g.Pending.Add(request);reservations.Add(request.Id,g);
                    }
                    output.Add(g.Pending[i]);
                }
            }
        }

        /// <summary>敌人实体创建成功后确认请求，并从远处敌群中减去一只。</summary>
        public bool Commit(long id)
        {
            if(!reservations.TryGetValue(id,out var group))return false;
            reservations.Remove(id);
            for(int i=0;i<group.Pending.Count;i++)if(group.Pending[i].Id==id){group.Pending.RemoveAt(i);break;}
            group.Count--;TotalCount--;
            if(group.Count==0)groups.Remove(group);
            return true;
        }

        /// <summary>生成失败时取消请求并把敌群排到末尾，让其他敌群先尝试。</summary>
        public void Defer(long id)
        {
            if(!reservations.TryGetValue(id,out var group))return;
            reservations.Remove(id);
            for(int i=0;i<group.Pending.Count;i++)if(group.Pending[i].Id==id){group.Pending.RemoveAt(i);break;}
            groups.Remove(group);groups.Add(group);
        }

        /// <summary>统计指定画面范围内还有多少只未创建的敌人。</summary>
        public long CountInBounds(float minX,float minY,float maxX,float maxY)
        {
            long count=0;foreach(var group in groups)
                if(group.X>=minX&&group.X<=maxX&&group.Y>=minY&&group.Y<=maxY)count=checked(count+group.Count);
            return count;
        }

        /// <summary>按敌群推进远处敌人的位置，移动方式由调用方提供。</summary>
        public void Advance(float seconds,Func<int,string,float,float,float,(float X,float Y)> move)
        {
            if(!Finite(seconds)||seconds<0)throw new ArgumentOutOfRangeException(nameof(seconds));
            if(move==null)throw new ArgumentNullException(nameof(move));
            if(seconds==0)return;
            foreach(var g in groups)
            {
                float distance=g.Speed*seconds;
                if(!Finite(distance))throw new ArgumentOutOfRangeException(nameof(seconds));
                var next=move(g.Region,g.EnemyId,g.X,g.Y,distance);
                double dx=(double)next.X-g.X,dy=(double)next.Y-g.Y;
                if(!Finite(next.X)||!Finite(next.Y)||dx*dx+dy*dy>(double)distance*distance+0.0001)
                    throw new InvalidOperationException("远场导航返回非法位置或超出步长");
                if(g.X==next.X&&g.Y==next.Y)continue;
                // 敌群移动后，原位置的生成请求失效；稍后到达的确认不会扣减人数。
                foreach(var ticket in g.Pending)reservations.Remove(ticket.Id);
                g.Pending.Clear();g.X=next.X;g.Y=next.Y;
            }
        }

        /// <summary>清除本局敌群；编号继续递增，避免旧请求被误认为新请求。</summary>
        public void Clear(){groups.Clear();reservations.Clear();TotalCount=0;}
        private static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    }
}
