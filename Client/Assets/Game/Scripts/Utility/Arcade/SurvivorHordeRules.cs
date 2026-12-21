using System;

namespace Game
{
    /// <summary>把地图划分为区域并在各区域安排初始敌群。</summary>
    public static class SurvivorHordeRules
    {
        /// <summary>在每个地图区域寻找一个可用出生点，并把敌人加入对应敌群。</summary>
        public static int Seed(SurvivorHordeState state,int columns,int rows,float halfWidth,float halfHeight,
            float playerX,float playerY,float safeDistance,int countPerGroup,int attemptsPerRegion,int seed,
            Func<float,float,bool> reachable,Func<int,(string EnemyId,float Speed)> selectEnemy)
        {
            if(state==null||reachable==null||selectEnemy==null)throw new ArgumentNullException();
            if(columns<=0||rows<=0||countPerGroup<=0||attemptsPerRegion<=0||!Positive(halfWidth)||!Positive(halfHeight)||
                !Finite(playerX)||!Finite(playerY)||!Finite(safeDistance)||safeDistance<0)
                throw new ArgumentException("地图敌群分布参数无效");
            int regions=checked(columns*rows),created=0;var random=new Random(seed);
            for(int region=0;region<regions;region++)
            {
                int column=region%columns,row=region/columns;
                for(int attempt=0;attempt<attemptsPerRegion;attempt++)
                {
                    float x=(float)(-halfWidth+(column+random.NextDouble())*(2d*halfWidth/columns));
                    float y=(float)(-halfHeight+(row+random.NextDouble())*(2d*halfHeight/rows));
                    double dx=(double)x-playerX,dy=(double)y-playerY;
                    if(dx*dx+dy*dy<(double)safeDistance*safeDistance||!reachable(x,y))continue;
                    var enemy=selectEnemy(region);
                    state.Add(region,enemy.EnemyId,x,y,enemy.Speed,countPerGroup);created++;break;
                }
            }
            return created;
        }

        /// <summary>判断地图区域是否位于最外圈。</summary>
        public static bool IsPeripheralRegion(int region,int columns,int rows)
        {
            if(columns<=0||rows<=0||region<0||region>=checked(columns*rows))throw new ArgumentOutOfRangeException();
            int x=region%columns,y=region/columns;
            return x==0||y==0||x==columns-1||y==rows-1;
        }
        private static bool Positive(float value)=>Finite(value)&&value>0;
        private static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    }
}
