using System;
using System.Collections.Generic;
using System.Linq;


#if DOTNET
using LayoutConfig = ET.ArcadeRoundLayoutConfig;
#else
using LayoutConfig = global::ArcadeRoundLayoutConfig;
#endif
using FirepowerLoop.MapGeometry;
namespace FirepowerLoop.Arcade
{
    /// <summary>地图上的矩形阻挡区域；中心和半尺寸与主题地标使用相同单位。</summary>
    public readonly struct ArcadeLayoutObstacle
    {
        public ArcadeLayoutObstacle(float x,float y,float halfWidth,float halfHeight,bool blocksProjectiles=true)
        { X=x;Y=y;HalfWidth=halfWidth;HalfHeight=halfHeight;BlocksProjectiles=blocksProjectiles; }
        /// <summary>实体遮挡弹丸；水面等仅行走阻挡不遮挡弹丸。</summary>
        public bool BlocksProjectiles { get; }
        public float X { get; }
        public float Y { get; }
        public float HalfWidth { get; }
        public float HalfHeight { get; }
    }
    /// <summary>保存每轮地图和特殊事件的配置；不引用 Unity 对象，也不保存对局状态。</summary>
#if DOTNET
    [ET.EnableClass]
#endif
    public sealed class ArcadeRoundLayoutParameters
    {
        /// <summary>普通场地按北、东、南、西各提供一个同去向出口。</summary>
        public const int ExitDirectionCount = 4;
        private ArcadeRoundLayoutParameters(LayoutConfig row,IEnumerable<MapPoint2D> barrels=null)
        {
            Id=row.Id;ThemeKey=row.ThemeKey;NameKey=row.NameKey;ArenaConfigNumber=row.ArenaConfigNumber;
            RoundNumber=row.RoundNumber;Version=row.Version;SpawnX=row.SpawnX;SpawnY=row.SpawnY;
            ExitX=row.ExitX;ExitY=row.ExitY;ExitSpacing=row.ExitSpacing;
            Obstacles=Array.AsReadOnly(row.Obstacles.Select((o,i)=>new ArcadeLayoutObstacle(o.CenterX,o.CenterY,o.HalfWidth,o.HalfHeight,!row.MovementOnlyObstacleIndices.Contains(i))).ToArray());
            Entries=Array.AsReadOnly(row.Entries.Select(e=>new MapPoint2D(e.X,e.Y)).ToArray());
            Barrels=Array.AsReadOnly((barrels??row.Barrels.Select(e=>new MapPoint2D(e.X,e.Y))).ToArray());
            BarrelDropSeconds=row.BarrelDropSeconds;BarrelPullRadius=row.BarrelPullRadius;
            BarrelPullSpeed=row.BarrelPullSpeed;BarrelHealth=row.BarrelHealth;
            WeaponSpawnPoints=Array.AsReadOnly(row.WeaponSpawnPoints.Select(e=>new MapPoint2D(e.X,e.Y)).ToArray());
            WeaponSpawnCount=row.WeaponSpawnCount;
            WeaponSpawnDelayMin=row.WeaponSpawnDelayMin;WeaponSpawnDelayMax=row.WeaponSpawnDelayMax;
            WeaponSpawnFirstDelayMin=row.WeaponSpawnFirstDelayMin;WeaponSpawnFirstDelayMax=row.WeaponSpawnFirstDelayMax;
            EntrySegmentSeconds=row.EntrySegmentSeconds;
            OutsideEntryDistance=row.OutsideEntryDistance;
            SpecialKind=row.SpecialKind;EventKind=row.EventKind;BossKind=row.BossKind;SpecialRatio=row.SpecialRatio;
            EnemyHealthScale=row.EnemyHealthScale;EnemySpeedScale=row.EnemySpeedScale;SkillPeriod=row.SkillPeriod;
            SkillWarning=row.SkillWarning;SkillMagnitude=row.SkillMagnitude;EventPeriod=row.EventPeriod;
            EventWarning=row.EventWarning;EventRadius=row.EventRadius;EventDamage=row.EventDamage;EventMoveSpeed=row.EventMoveSpeed;
        }
        public string Id { get; }
        public string ThemeKey { get; }
        public string NameKey { get; }
        public int ArenaConfigNumber { get; }
        public int RoundNumber { get; }
        public int Version { get; }
        public float SpawnX { get; }
        public float SpawnY { get; }
        public float ExitX { get; }
        public float ExitY { get; }
        public float ExitSpacing { get; }
        /// <summary>有固定入口的地图沿用入口坐标，其余主题保留四向出口。</summary>
        public int ExitCount => Entries.Count > 0 ? Entries.Count : ExitDirectionCount;
        /// <summary>敌人进入场地所需的时间只在对局活动时减少，不显示额外预警。</summary>
        public float EntrySegmentSeconds { get; }
        /// <summary>普通敌人场外起点距场地边界的米数；特殊地图为零。</summary>
        public float OutsideEntryDistance { get; }
        /// <summary>在入口通道外生成敌人，并保留通道方向；出生点不会移到场地内部。</summary>
        public MapPoint2D GetPassageSpawn(int index, int sequence, float halfWidth, float halfHeight, float approachDistance)
        {
            var entry = Entries[index];
            float lane = (sequence % 5 - 2) * .45f;
            float distance = Math.Min(4f, approachDistance * .67f);
            return Math.Abs(entry.X) > Math.Abs(entry.Y)
                ? new MapPoint2D(Math.Sign(entry.X) * (halfWidth + distance), entry.Y + lane)
                : new MapPoint2D(entry.X + lane, Math.Sign(entry.Y) * (halfHeight + distance));
        }
        /// <summary>规则与表现共用入口及四向落点。</summary>
        public MapPoint2D GetExitPosition(int direction, float halfWidth, float halfHeight, float playerRadius)
            => Entries.Count > 0 ? Entries[direction] : DirectionalExit(direction, ExitX, ExitY,
                halfWidth, halfHeight, playerRadius);

        /// <summary>把北侧出口依次旋转到四边。</summary>
        public static MapPoint2D DirectionalExit(int direction, float northX, float northY,
            float halfWidth, float halfHeight, float playerRadius)
        {
            if (direction < 0 || direction >= ExitDirectionCount) throw new ArgumentOutOfRangeException(nameof(direction));
            var point = direction switch
            {
                0 => new MapPoint2D(northX, northY),
                1 => new MapPoint2D(northY * halfWidth / halfHeight, -northX * halfHeight / halfWidth),
                2 => new MapPoint2D(-northX, -northY),
                _ => new MapPoint2D(-northY * halfWidth / halfHeight, northX * halfHeight / halfWidth)
            };
            return point;
        }
        public IReadOnlyList<ArcadeLayoutObstacle> Obstacles { get; }
        public IReadOnlyList<MapPoint2D> Entries { get; }
        /// <summary>预先配置的可射击木桶位置；列表顺序用来区分本张地图中的木桶。</summary>
        public IReadOnlyList<MapPoint2D> Barrels { get; }
        /// <summary>敌人带桶出生后，经过多久会放下木桶，单位为秒。</summary>
        public float BarrelDropSeconds { get; }
        /// <summary>玩家靠近到多远时，木桶开始吸取掉落物。</summary>
        public float BarrelPullRadius { get; }
        /// <summary>木桶吸取掉落物的速度。</summary>
        public float BarrelPullSpeed { get; }
        /// <summary>木桶被破坏前可以承受的伤害。</summary>
        public int BarrelHealth { get; }
        /// <summary>本图固定武器候选点；只在轮开始时抽取，场景表现不决定生成位置。</summary>
        public IReadOnlyList<MapPoint2D> WeaponSpawnPoints { get; }
        /// <summary>每轮分批投放数量，仍受地面物资总预算限制。</summary>
        public int WeaponSpawnCount { get; }
        /// <summary>首把投放之后，下一把出现前的活动战斗等待秒数范围。</summary>
        public float WeaponSpawnDelayMin { get; }
        public float WeaponSpawnDelayMax { get; }
        /// <summary>开战到首把空投的独立短等待范围，不随后续间隔延长。</summary>
        public float WeaponSpawnFirstDelayMin { get; }
        public float WeaponSpawnFirstDelayMax { get; }

        /// <summary>轮开始时只准备点位和计时，不立即创建可见掉落。</summary>
        public ArcadeWeaponSpawnSchedule CreateWeaponSpawnSchedule(Random random) => new ArcadeWeaponSpawnSchedule(
            ChooseWeaponSpawnPoints(WeaponSpawnCount,random.Next),WeaponSpawnFirstDelayMin,WeaponSpawnFirstDelayMax,
            WeaponSpawnDelayMin,WeaponSpawnDelayMax,random);

        /// <summary>按调用方提供的随机数抽取不同的武器点位；不会修改地图配置或对局状态。</summary>
        public IReadOnlyList<MapPoint2D> ChooseWeaponSpawnPoints(int available,Func<int,int> next)
        {
            if(next==null)throw new ArgumentNullException(nameof(next));
            int count=Math.Min(WeaponSpawnCount,Math.Max(0,available));
            var points=WeaponSpawnPoints.ToArray();
            for(int index=0;index<count;index++)
            {
                int selected=index+next(points.Length-index);
                var point=points[index];points[index]=points[selected];points[selected]=point;
            }
            return Array.AsReadOnly(points.Take(count).ToArray());
        }
        public int SpecialKind { get; }
        public int EventKind { get; }
        public int BossKind { get; }
        public float SpecialRatio { get; }
        public float EnemyHealthScale { get; }
        public float EnemySpeedScale { get; }
        public float SkillPeriod { get; }
        public float SkillWarning { get; }
        public float SkillMagnitude { get; }
        public float EventPeriod { get; }
        public float EventWarning { get; }
        public float EventRadius { get; }
        public float EventDamage { get; }
        public float EventMoveSpeed { get; }
        /// <summary>读取地图配置并检查编号、版本、类型和值；发现无效配置时抛出错误说明。</summary>
        public static ArcadeRoundLayoutParameters FromConfig(LayoutConfig row)
        {
            if(row==null)throw new ArgumentNullException(nameof(row));
            if(row.MovementOnlyObstacleIndices.Any(i=>i<0||i>=row.Obstacles.Length)||
                row.MovementOnlyObstacleIndices.Distinct().Count()!=row.MovementOnlyObstacleIndices.Length)
                throw new ArgumentException("仅行走阻挡索引无效："+row.Id);
            var p=new ArcadeRoundLayoutParameters(row);
            var values=new[]{p.SpawnX,p.SpawnY,p.ExitX,p.ExitY,p.ExitSpacing,p.SpecialRatio,p.EnemyHealthScale,p.EnemySpeedScale,
                p.SkillPeriod,p.SkillWarning,p.SkillMagnitude,p.EventPeriod,p.EventWarning,p.EventRadius,p.EventDamage,p.EventMoveSpeed};
            if(values.Any(v=>!Finite(v)) || p.ArenaConfigNumber<1 || p.RoundNumber<1 || p.RoundNumber>4 || p.Version!=(p.ArenaConfigNumber==3?2:1) ||
                p.Id!="arena."+p.ArenaConfigNumber+".round."+p.RoundNumber || string.IsNullOrWhiteSpace(p.ThemeKey) ||
                string.IsNullOrWhiteSpace(p.NameKey) || p.ExitSpacing<=0 || p.Entries.Count==0 ||
                p.SpecialKind<0 || p.SpecialKind>19 || p.EventKind<0 || p.EventKind>10 || p.BossKind<0 || p.BossKind>4 ||
                p.SpecialRatio<0 || p.SpecialRatio>1 || p.EnemyHealthScale<=0 || p.EnemySpeedScale<=0 ||
                p.SkillPeriod<=0 || p.SkillWarning<=0 || p.SkillWarning>=p.SkillPeriod || p.SkillMagnitude<=0 ||
                p.EventPeriod<=0 || p.EventWarning<=0 || p.EventWarning>=p.EventPeriod || p.EventRadius<=0 || p.EventDamage<0 || p.EventDamage>1 || p.EventMoveSpeed<0 ||
                p.Obstacles.Any(o=>!Finite(o.X)||!Finite(o.Y)||!Finite(o.HalfWidth)||!Finite(o.HalfHeight)||o.HalfWidth<=0||o.HalfHeight<=0) ||
                p.Entries.Any(e=>!Finite(e.X)||!Finite(e.Y)) ||
                !Finite(p.OutsideEntryDistance)||p.OutsideEntryDistance<0 ||
                !Finite(p.EntrySegmentSeconds)||p.EntrySegmentSeconds<=0 ||
                p.WeaponSpawnCount<0 || p.WeaponSpawnCount>p.WeaponSpawnPoints.Count ||
                !Finite(p.WeaponSpawnDelayMin)||!Finite(p.WeaponSpawnDelayMax)||p.WeaponSpawnDelayMin<=0||p.WeaponSpawnDelayMax<p.WeaponSpawnDelayMin ||
                !Finite(p.WeaponSpawnFirstDelayMin)||!Finite(p.WeaponSpawnFirstDelayMax)||p.WeaponSpawnFirstDelayMin<=0||p.WeaponSpawnFirstDelayMax<p.WeaponSpawnFirstDelayMin ||
                p.WeaponSpawnPoints.Any(e=>!Finite(e.X)||!Finite(e.Y)||p.OverlapsWeaponLandmark(e)) ||
                p.Barrels.Any(e=>!Finite(e.X)||!Finite(e.Y)||p.OverlapsBarrelLandmark(e)))throw new ArgumentException("轮级布局参数无效："+p.Id);
            if(!Finite(p.BarrelDropSeconds)||p.BarrelDropSeconds<=0||!Finite(p.BarrelPullRadius)||p.BarrelPullRadius<=0||
                !Finite(p.BarrelPullSpeed)||p.BarrelPullSpeed<=0||p.BarrelHealth<=0)
                throw new ArgumentException("漩涡桶参数无效："+p.Id);
            return p;
        }
        /// <summary>武器点位不能重叠或占用出生、入口、出口、预置桶和实体障碍。</summary>
        private bool OverlapsWeaponLandmark(MapPoint2D point)
        {
            bool Near(MapPoint2D other,float distance)=>
                (point.X-other.X)*(point.X-other.X)+(point.Y-other.Y)*(point.Y-other.Y)<distance*distance;
            return Near(new MapPoint2D(SpawnX,SpawnY),3) || Entries.Any(e=>Near(e,2)) ||
                Enumerable.Range(0,ExitDirectionCount).Any(i=>Near(DirectionalExit(i,ExitX,ExitY,1,1,0),2)) ||
                Barrels.Any(e=>Near(e,1.5f)) || WeaponSpawnPoints.Count(e=>Near(e,2))>1 ||
                Obstacles.Any(o=>Math.Abs(point.X-o.X)<o.HalfWidth+1.1f&&Math.Abs(point.Y-o.Y)<o.HalfHeight+1.1f);
        }
        /// <summary>桶保留半米占地，不能占用出生点、全部出口或地图阻挡。</summary>
        private bool OverlapsBarrelLandmark(MapPoint2D barrel)
        {
            const float radius=.5f;
            if(Obstacles.Any(o=>Math.Abs(barrel.X-o.X)<o.HalfWidth+radius&&Math.Abs(barrel.Y-o.Y)<o.HalfHeight+radius))return true;
            var points=Enumerable.Range(0,ExitDirectionCount).Select(i=>DirectionalExit(i,ExitX,ExitY,1,1,0))
                .Append(new MapPoint2D(SpawnX,SpawnY));
            return points.Any(p=>Math.Abs(barrel.X-p.X)<radius*2&&Math.Abs(barrel.Y-p.Y)<radius*2) ||
                Barrels.Count(p=>Math.Abs(barrel.X-p.X)<radius*2&&Math.Abs(barrel.Y-p.Y)<radius*2)>1;
        }
        /// <summary>检查矩形场地边界，并按角色半径扩张障碍以判断真实行走位置。</summary>
        public bool IsWalkable(float x,float y,float radius,float halfWidth=19.5f,float halfHeight=19.5f)
        {
            if(!Finite(x)||!Finite(y)||!Finite(radius)||radius<0 || Math.Abs(x)+radius>halfWidth || Math.Abs(y)+radius>halfHeight)return false;
            return !Obstacles.Any(o=>Math.Abs(x-o.X)<o.HalfWidth+radius && Math.Abs(y-o.Y)<o.HalfHeight+radius);
        }
        /// <summary>目录加载时按两人并行直径检查出生、四向入口与所有可能出口的连通区域。</summary>
        public bool FitsArena(float halfWidth,float halfHeight,float playerRadius)
        {
            if(!Finite(halfWidth)||!Finite(halfHeight)||!Finite(playerRadius)||halfWidth<=5||halfHeight<=5||playerRadius<=0)return false;
            float clearance=playerRadius*2;
            var targets=new List<MapPoint2D>(Entries){new MapPoint2D(SpawnX,SpawnY)};
            targets.AddRange(Enumerable.Range(0,ExitCount).Select(i=>GetExitPosition(i,halfWidth,halfHeight,playerRadius)));
            targets.AddRange(Barrels);
            targets.AddRange(WeaponSpawnPoints);
            if(targets.Any(p=>!IsWalkable(p.X,p.Y,clearance,halfWidth,halfHeight)) ||
                Obstacles.Any(o=>Math.Abs(o.X)+o.HalfWidth>=halfWidth||Math.Abs(o.Y)+o.HalfHeight>=halfHeight))return false;
            // 加载地图时每半米检查一次通路是否连通；不用于角色逐帧移动。
            const float step=.5f;
            int columns=(int)(halfWidth*4)+1,rows=(int)(halfHeight*4)+1;
            int Index(float x,float y)=>(int)Math.Round((y+halfHeight)/step)*columns+(int)Math.Round((x+halfWidth)/step);
            var seen=new HashSet<int>();var pending=new Queue<int>();int start=Index(SpawnX,SpawnY);seen.Add(start);pending.Enqueue(start);
            var directions=new[]{new MapPoint2D(-1,0),new MapPoint2D(1,0),new MapPoint2D(0,-1),new MapPoint2D(0,1)};
            while(pending.Count>0)
            {
                int current=pending.Dequeue(),cx=current%columns,cy=current/columns;
                foreach(var delta in directions)
                {
                    int x=cx+(int)delta.X,y=cy+(int)delta.Y,index=y*columns+x;
                    if(x<0||y<0||x>=columns||y>=rows||seen.Contains(index)||!IsWalkable(x*step-halfWidth,y*step-halfHeight,clearance,halfWidth,halfHeight))continue;
                    seen.Add(index);pending.Enqueue(index);
                }
            }
            return targets.All(p=>seen.Contains(Index(p.X,p.Y)));
        }
        /// <summary>通道补桶只在出生点连通的地面随机取点；避开玩家及存活桶，无合法点时不放到原点。</summary>
        public bool TryChoosePassageBarrelPoint(float halfWidth,float halfHeight,float playerRadius,
            IEnumerable<MapPoint2D> occupied,Random random,out MapPoint2D point)
        {
            point=default;
            if(!Finite(halfWidth)||!Finite(halfHeight)||!Finite(playerRadius)||halfWidth<=0||halfHeight<=0||playerRadius<=0||random==null)return false;
            const float step=.5f;float clearance=playerRadius*2,spacing=clearance+.25f;
            int columns=(int)(halfWidth*4)+1,rows=(int)(halfHeight*4)+1;
            int sx=(int)Math.Round((SpawnX+halfWidth)/step),sy=(int)Math.Round((SpawnY+halfHeight)/step);
            if(!IsWalkable(sx*step-halfWidth,sy*step-halfHeight,clearance,halfWidth,halfHeight))return false;
            var blockers=occupied.ToArray();var candidates=new List<MapPoint2D>();
            var seen=new HashSet<int>();var pending=new Queue<int>();int start=sy*columns+sx;seen.Add(start);pending.Enqueue(start);
            var directions=new[]{new MapPoint2D(-1,0),new MapPoint2D(1,0),new MapPoint2D(0,-1),new MapPoint2D(0,1)};
            while(pending.Count>0)
            {
                int current=pending.Dequeue(),cx=current%columns,cy=current/columns;
                float px=cx*step-halfWidth,py=cy*step-halfHeight;
                if(blockers.All(p=>(p.X-px)*(p.X-px)+(p.Y-py)*(p.Y-py)>=spacing*spacing))candidates.Add(new MapPoint2D(px,py));
                foreach(var direction in directions)
                {
                    int x=cx+(int)direction.X,y=cy+(int)direction.Y,index=y*columns+x;
                    if(x<0||y<0||x>=columns||y>=rows||seen.Contains(index)||!IsWalkable(x*step-halfWidth,y*step-halfHeight,clearance,halfWidth,halfHeight))continue;
                    seen.Add(index);pending.Enqueue(index);
                }
            }
            if(candidates.Count==0)return false;
            point=candidates[random.Next(candidates.Count)];return true;
        }
        private static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    }

    /// <summary>每图独占的有限通道批次；前批实际生成一半后开启下一通道，旧通道继续生成。</summary>
#if DOTNET
    [ET.EnableClass]
#endif
    public sealed class ArcadePassageSchedule
    {
        /// <summary>各批不重复的真实通道、有限预算与已成功领取数量。</summary>
        private readonly int[] passages, budgets, spawned;
        /// <summary>各活动通道独立沿用敌群间隔，不在卡顿或预算解除后追赶连发。</summary>
        private readonly double[] cooldowns;
        private readonly float interval;
        /// <summary>已开启批数及轮询起点，少量空位也公平分给各活动通道。</summary>
        private int active, next;
        public int Current { get; private set; }
        public int RemainingCount { get; private set; }
        public ArcadePassageSchedule(float interval, int count, int total, Random random)
        {
            if(interval<=0||float.IsNaN(interval)||float.IsInfinity(interval)||count<=0||total<0||random==null)
                throw new ArgumentException("通道批次参数无效");
            this.interval=interval;RemainingCount=total;
            var order=Enumerable.Range(0,count).ToArray();
            for(int i=0;i<count;i++){int j=i+random.Next(count-i);int value=order[i];order[i]=order[j];order[j]=value;}
            int batches=Math.Min(count,total);
            passages=order.Take(batches).ToArray();budgets=new int[batches];spawned=new int[batches];cooldowns=new double[batches];
            for(int i=0;i<batches;i++)budgets[i]=total/batches+(i<total%batches?1:0);
            active=batches>0?1:0;Current=batches>0?passages[0]:-1;
        }
        /// <summary>只在活动战斗推进已开启通道；不以时间或击杀数解锁下一批。</summary>
        public int Advance(float seconds)
        {
            if(seconds<0||float.IsNaN(seconds)||float.IsInfinity(seconds))throw new ArgumentOutOfRangeException(nameof(seconds));
            for(int i=0;i<active;i++)cooldowns[i]=Math.Max(0,cooldowns[i]-seconds);
            return Current;
        }
        /// <summary>仅有存活空位时领取一次出生；半批向上取整，成功领取才消费总量和开启下一通道。</summary>
        public bool TryTake(out int passage)=>TryTake(out passage,out _);
        /// <summary>首只标记由本批有限预算决定，暂停或容量等待不会提前消费补桶机会。</summary>
        public bool TryTake(out int passage,out bool startsBatch)
        {
            passage=-1;startsBatch=false;
            for(int offset=0;offset<active;offset++)
            {
                int batch=(next+offset)%active;
                if(spawned[batch]>=budgets[batch]||cooldowns[batch]>0)continue;
                startsBatch=spawned[batch]==0;
                spawned[batch]++;RemainingCount--;cooldowns[batch]=interval;Current=passages[batch];passage=Current;
                if(batch==active-1&&active<budgets.Length&&spawned[batch]>=(budgets[batch]+1)/2)active++;
                next=(batch+1)%active;return true;
            }
            return false;
        }
    }

    /// <summary>客户端和服务端共用的武器刷新计时；每次最多生成一把，卡顿时不会连续补发。</summary>
#if DOTNET
    [ET.EnableClass]
#endif
    public sealed class ArcadeWeaponSpawnSchedule
    {
        /// <summary>本轮已抽取且不重复的候选点。</summary>
        private readonly IReadOnlyList<MapPoint2D> points;
        /// <summary>由对局系统提供的随机数，用于决定刷新间隔和武器种类。</summary>
        private readonly Random random;
        /// <summary>首把之后的投放间隔范围，避免两把都集中在开场。</summary>
        private readonly float delayMin,delayMax;
        /// <summary>下一个尚未交付的点位索引。</summary>
        private int next;
        public int RemainingCount=>points.Count-next;
        /// <summary>只由活动战斗步长推进；暂停和场景切换不调用推进。</summary>
        public float RemainingSeconds { get; private set; }

        /// <summary>首把和后续投放分别使用各自的等待范围；随机数和计时由创建者提供。</summary>
        internal ArcadeWeaponSpawnSchedule(IReadOnlyList<MapPoint2D> points,float firstDelayMin,float firstDelayMax,
            float delayMin,float delayMax,Random random)
        {
            this.points=points;this.delayMin=delayMin;this.delayMax=delayMax;this.random=random;
            RemainingSeconds=NextDelay(firstDelayMin,firstDelayMax);
        }
        /// <summary>在指定活动秒数范围内取一次随机等待，不追赶已错过的投放。</summary>
        private float NextDelay(float minimum,float maximum)=>minimum+(float)random.NextDouble()*(maximum-minimum);
        /// <summary>按当前武器池的权重抽取武器；画面代码不重新选择武器。</summary>
        public int NextWeaponRoll(int totalWeight)=>random.Next(totalWeight);

        /// <summary>场上空间不足时保留待生成的点位；有空位后只生成一把，再重新计时。</summary>
        public bool TryAdvance(float seconds,bool hasCapacity,out MapPoint2D point)
        {
            point=default;
            if(RemainingCount<=0||seconds<=0||float.IsNaN(seconds)||float.IsInfinity(seconds))return false;
            RemainingSeconds=Math.Max(0,RemainingSeconds-seconds);
            if(RemainingSeconds>0||!hasCapacity)return false;
            point=points[next++];
            RemainingSeconds=RemainingCount>0?NextDelay(delayMin,delayMax):0;
            return true;
        }
    }
}
