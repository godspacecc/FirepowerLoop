using System;
using System.Collections.Generic;
using FirepowerLoop.Arcade;
using UnityEngine;

namespace Game
{
    /// <summary>武器与弹丸的本局状态所有者；由唯一战斗系统按既有阶段调用。</summary>
    internal sealed class SurvivorWeaponRuntime
    {
        internal readonly Dictionary<int,ArcadeProjectileRuntime> bullets=new();
        internal readonly List<int> expiredBullets=new();
        internal float fireClock;
        internal int fireSequence,rifleFacingTarget;
        internal Vector2 dronePosition,droneFacing=Vector2.up;
        internal float droneFireClock;
        internal readonly Dictionary<int,ModifierShot> modifierShots=new();
        internal readonly List<ArcadeProjectileRuntime> pendingSplitShots=new();
        internal readonly List<(int Id,float Fraction)> modifierHits=new();
        internal readonly List<int> blastCandidates=new();
        internal readonly List<ModifierBlast> modifierBlasts=new();
        internal int splitShotCount;
        internal float droneFlameElapsed,droneFlameFraction;
        internal bool droneFlameEmitting;
        internal readonly List<int> droneFlameCandidates=new();
        internal readonly List<ArcadeEnemyRuntime> droneFlameTargets=new();
        internal readonly List<MolotovFlight> molotovFlights=new();
        internal readonly List<MolotovZone> molotovZones=new();
        internal readonly List<int> molotovCandidates=new();
        internal float molotovClock;
        internal readonly List<SlimeBottleFlight> slimeBottleFlights=new();
        internal readonly List<SlimeBottleZone> slimeBottleZones=new();
        internal readonly List<int> slimeBottleCandidates=new();
        internal float slimeBottleClock;
        internal readonly List<int> missileTargets=new(),missileNeighbors=new();
        internal float missileRetry,missileAge;
        internal int missileSearchOffset;
        internal Vector2 missileImpact;
        internal SurvivorWeaponLevelDefinition armedMissile;

        private Action<float> tickWeapons;

        /// <summary>绑定战斗系统现有的武器阶段序列，不为各武器另注册Update。</summary>
        public void BindTick(Action<float> tick)=>tickWeapons=tick;

        /// <summary>武器阶段保持原相对顺序，由战斗系统在原阶段调用。</summary>
        public void Tick(float deltaTime)=>tickWeapons?.Invoke(deltaTime);

        /// <summary>在战斗帧的原时钟位置减少步枪冷却。</summary>
        public void AdvanceFrameClock(float deltaTime)=>fireClock-=deltaTime;

        /// <summary>释放当前局的弹丸、命中快照、冷却和所有武器缓存。</summary>
        public void Stop()
        {
            bullets.Clear();expiredBullets.Clear();fireClock=droneFireClock=0;fireSequence=rifleFacingTarget=0;
            dronePosition=Vector2.zero;droneFacing=Vector2.up;
            modifierShots.Clear();pendingSplitShots.Clear();modifierHits.Clear();blastCandidates.Clear();modifierBlasts.Clear();splitShotCount=0;
            droneFlameElapsed=droneFlameFraction=0;droneFlameEmitting=false;droneFlameCandidates.Clear();droneFlameTargets.Clear();
            molotovFlights.Clear();molotovZones.Clear();molotovCandidates.Clear();molotovClock=0;
            slimeBottleFlights.Clear();slimeBottleZones.Clear();slimeBottleCandidates.Clear();slimeBottleClock=0;
            missileTargets.Clear();missileNeighbors.Clear();missileRetry=missileAge=0;missileSearchOffset=0;missileImpact=Vector2.zero;armedMissile=null;
        }

        /// <summary>步枪发射时固定的强化快照；弹丸不读取之后选择的升级。</summary>
        internal sealed class ModifierShot
        {
            public bool Child,Triggered;
            public int SplitCount,SplitDamage,BlastDamage;
            public float BlastRadius;
            /// <summary>发射时固定的元素持续时间、每秒伤害与减速比例。</summary>
            public float FireSeconds,FrostSeconds,FrostSlowFraction;
            public double FireDamagePerSecond;
        }

        /// <summary>玩家强化爆炸只记录视觉寿命，伤害在触发帧已完成。</summary>
        internal sealed class ModifierBlast
        {
            public int Id;
            public Vector2 Position;
            public float Radius,Age;
        }

        /// <summary>投出时冻结落点及武器数值的火瓶飞行状态。</summary>
        internal sealed class MolotovFlight
        {
            public int Id;
            public Vector2 Origin,Target;
            public float Age;
            public SurvivorWeaponLevelDefinition Level;
        }

        /// <summary>火区持有位置、计时和生命周期伤害余数。</summary>
        internal sealed class MolotovZone
        {
            public int Id;
            public Vector2 Position;
            public float Age,Settled;
            public SurvivorWeaponLevelDefinition Level;
            public readonly Dictionary<int,float> Fractions=new();
        }

        /// <summary>投出时冻结落点及武器数值的黏液瓶飞行状态。</summary>
        internal sealed class SlimeBottleFlight
        {
            public int Id;
            public Vector2 Origin,Target;
            public float Age;
            public SurvivorWeaponLevelDefinition Level;
        }

        /// <summary>黏液区持有位置、计时及投掷时的缓速快照。</summary>
        internal sealed class SlimeBottleZone
        {
            public int Id;
            public Vector2 Position;
            public float Age,SlowFraction;
            public SurvivorWeaponLevelDefinition Level;
        }
    }
}
