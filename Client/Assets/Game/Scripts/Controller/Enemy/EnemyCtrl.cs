using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>敌人表现控制器，负责创建、更新和回收地图中的敌人。</summary>
    public sealed partial class EnemyCtrl : IController, IEnemyPresentationPort
    {
        internal const float ArcadeHealthBarRevealSeconds = 2.5f;
        private readonly IArchitecture architecture;
        private readonly Dictionary<string, PrefabCacheEntry> committedPrefabs = new Dictionary<string, PrefabCacheEntry>();
        private readonly Dictionary<string, PrefabCacheEntry> temporaryPrefabs = new Dictionary<string, PrefabCacheEntry>();
        private readonly Dictionary<string, LoadingState> loadingPrefabs = new Dictionary<string, LoadingState>();
        private readonly Dictionary<int, ArcadeEnemyPresentationEntry> arcadeEnemies = new Dictionary<int, ArcadeEnemyPresentationEntry>();
        private readonly List<ArcadeEnemyPresentationEntry> dyingArcadeEnemies = new List<ArcadeEnemyPresentationEntry>();
        private readonly Dictionary<string, Stack<EnemyView>> arcadeEnemyPool = new Dictionary<string, Stack<EnemyView>>(StringComparer.Ordinal);
        private Transform arcadeCandidateRoot;
        private long arcadeCandidateMapInstanceId;
        // 地图停用后暂停回调，恢复同一地图时继续。
        private bool mapFeedbackSuspended;
        private Transform arcadeRoot;
        private long arcadeMapInstanceId;
        private bool stagedArcade;
        private bool released;
        private bool stagedPrepared;
        private bool herdActivityPaused;
        /// <summary>只冻结本次新增牛撞轨迹及尸体寿命，恢复时继续剩余段，不重新播放。</summary>
        public void SetHerdActivityPaused(bool paused)=>herdActivityPaused=paused;
        /// <summary>手机最多44个、桌面最多88个活动尸体刚体；超额冻结最旧尸体但保留可见姿态。</summary>
        private readonly int corpseBudget = Application.isMobilePlatform ? 4 : 8;
        /// <summary>独立限制可见尸体数；冻结后不再占用物理预算，避免密集击杀时立即消失。</summary>
        private readonly int visibleCorpseBudget = Application.isMobilePlatform ? 12 : 24;
        private GameObject ragdollFloor;
        /// <summary>独立于尸体预算限制短时血雾；手机最多252粒，桌面504粒。</summary>
        private readonly int explosionDeathBudget = Application.isMobilePlatform ? 6 : 12;
        /// <summary>跟随当前地图创建、隐藏清空和释放，资源依赖借用预载敌人Prefab。</summary>
        private EnemyExplosionDeathPresentation explosionDeaths;
        /// <summary>地图持有翻土效果，演员回收不结束其寿命。</summary>
        private EnemyGroundEntryPresentation groundEntries;
        public EnemyCtrl(IArchitecture architecture)
        {
            this.architecture = architecture;
            LifeCycle.RegisterUpdate(OnUpdate);
            LifeCycle.RegisterLateUpdate(OnLateUpdate);
        }

        public IArchitecture GetArchitecture()
        {
            return architecture;
        }

        public async UniTask<MapControllerResult> PrepareMapAsync(MapPreparationContext context, CancellationToken cancellationToken)
        {
            if (stagedPrepared)
            {
                return MapControllerResult.Fail("敌人准备失败：已有候选敌人");
            }

            if (context?.Scene == null)
            {
                return MapControllerResult.Fail("敌人准备失败：缺少 MapContext");
            }

            stagedPrepared = true;
            try
            {
                return await PrepareArcadeAsync(context, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return FailPrepared("敌人准备失败：请求已取消");
            }
            catch (Exception ex)
            {
                return FailPrepared("敌人准备失败：" + ex.Message);
            }
        }

        public MapControllerResult CommitPreparedMap()
        {
            if (!stagedPrepared || !stagedArcade)
                return MapControllerResult.Fail("没有街机候选表现");
            if (arcadeCandidateRoot == null || arcadeCandidateMapInstanceId <= 0)
                return FailPrepared("敌人提交失败：街机候选上下文无效");
            ReleaseArcadePresentation();
            arcadeRoot = arcadeCandidateRoot;
            mapFeedbackSuspended = false;
            arcadeMapInstanceId = arcadeCandidateMapInstanceId;
            CreateRagdollFloor();
            arcadeCandidateRoot = null;
            arcadeCandidateMapInstanceId = 0;
            stagedArcade = false;
            stagedPrepared = false;
            PromoteTemporaryPrefabs();
            return MapControllerResult.Ok();
        }

        public void RollbackPreparedMap()
        {
            ReleaseStaged();
            ReleaseTemporaryPrefabs();
            arcadeCandidateRoot = null;
            arcadeCandidateMapInstanceId = 0;
            stagedArcade = false;
        }

        public void SetCurrentMapActive(bool activeState)
        {
            mapFeedbackSuspended = !activeState;
            if (!activeState)
            {
                explosionDeaths?.Clear();
                groundEntries?.Clear();
                foreach (var entry in dyingArcadeEnemies) RecycleArcadeEnemy(entry);
                dyingArcadeEnemies.Clear();
            }
            foreach (var entry in arcadeEnemies.Values)
                if (entry.View != null && entry.View.gameObject.activeSelf != activeState)
                    entry.View.gameObject.SetActive(activeState);
        }

        public void ReleaseCurrentMap()
        {
            ReleaseArcadePresentation();
        }

        public void ReleaseAll()
        {
            released = true;
            LifeCycle.UnregisterUpdate(OnUpdate);
            LifeCycle.UnregisterLateUpdate(OnLateUpdate);
            ReleaseStaged();
            ReleaseArcadePresentation();
            ReleaseTemporaryPrefabs();
            ReleaseCommittedPrefabs();
        }

        /// <summary>远场休眠不走死亡管线；池仅保留有限闲置实例，不限制活敌人数。</summary>
        /// <summary>由权威方向最后覆盖普通追踪；同帧完整状态保证唤醒恢复。</summary>
        /// <summary>只更新对应已显示实体，远场规则仍由System保留。</summary>
        public void SetSurvivorShield(int id,bool intact)
        { if(arcadeEnemies.TryGetValue(id,out var e))e.View?.SetSurvivorShield(intact); }
        public void SetSurvivorSpecial(int id,string kind,Vector3 direction,bool warning,float progress,float radius)
        { if(arcadeEnemies.TryGetValue(id,out var e))e.View?.SetSurvivorSpecial(kind,direction,warning,progress,radius); }

        public void SuspendEnemy(int runtimeId)
        {
            if(!arcadeEnemies.TryGetValue(runtimeId,out var entry))return;
            arcadeEnemies.Remove(runtimeId);RecycleArcadeEnemy(entry);
            // 限制的是每种模型的闲置缓存，完整权威敌人仍由幸存者系统保留。
            if(arcadeEnemyPool.TryGetValue(entry.ConfigId,out var pool))
                while(pool.Count>16)ReleaseArcadeView(pool.Pop());
        }

        /// <summary>在加载界面期间分帧准备首批实例，避免第一波在可操作画面里集中冷启动。</summary>
        public bool TryPrewarmEnemy(string configId,int desired,out bool complete,out string error)
        {
            complete=false;error=null;desired=Math.Max(0,Math.Min(16,desired));
            int count=arcadeEnemyPool.TryGetValue(configId,out var pool)?pool.Count:0;
            if(count>=desired){complete=true;return true;}
            // 仅在幸存者尚未开始活动时使用保留令牌，归还后不留在活跃表现字典。
            const int preparationId=int.MaxValue;
            if(arcadeEnemies.ContainsKey(preparationId)){error="角色预热身份冲突";return false;}
            // 现有池中先借出的对象不能增加缓存数量，暂借并在finally完整归还。
            var held=new Stack<EnemyView>();
            if(pool!=null)while(pool.Count>0)held.Push(pool.Pop());
            try
            {
                if(!TrySetEnemy(preparationId,configId,arcadeRoot!=null?arcadeRoot.position:Vector3.zero,Vector3.forward,1,1,out error))return false;
                if(arcadeEnemies.TryGetValue(preparationId,out var prepared)&&prepared.View!=null)
                    foreach(var animator in prepared.View.GetComponentsInChildren<Animator>())
                        if(animator.enabled&&animator.runtimeAnimatorController!=null)animator.Update(0);
                SuspendEnemy(preparationId);
            }
            catch(Exception exception)
            {
                if(arcadeEnemies.ContainsKey(preparationId))SuspendEnemy(preparationId);
                error="尸潮角色预热失败："+exception.Message;return false;
            }
            finally
            {
                if(!arcadeEnemyPool.TryGetValue(configId,out pool)){pool=new Stack<EnemyView>();arcadeEnemyPool.Add(configId,pool);}
                while(held.Count>0)pool.Push(held.Pop());
            }
            complete=pool.Count>=desired;return true;
        }

        /// <summary>创建或刷新真实 EnemyView；只更新表现，不注册 Unit、Combat 或 EnemySystem。</summary>
        public bool TrySetEnemy(int runtimeId, string configId, Vector3 position, Vector3 facing, int currentHealth, int maximumHealth, out string error, bool telegraph = false, int attackSequence = 0, bool persistentHealthBar = false)
        {
            error = null;
            if (runtimeId <= 0 || arcadeRoot == null || arcadeMapInstanceId <= 0)
            {
                error = "街机敌人表现不可用";
                return false;
            }

            arcadeEnemies.TryGetValue(runtimeId, out var current);
            if (current != null && !string.Equals(current.ConfigId, configId, StringComparison.Ordinal))
            {
                RecycleArcadeEnemy(current);
                groundEntries?.Interrupt(runtimeId);
                arcadeEnemies.Remove(runtimeId);
                current = null;
            }

            if (current == null)
            {
                if (!committedPrefabs.TryGetValue(configId, out var prefab) || prefab.Prefab == null || !ValidatePrefab(prefab.Prefab, out var prefabView, out error))
                {
                    error = error ?? $"街机敌人 Prefab 未预加载：{configId}";
                    return false;
                }

                var view = TakeArcadeEnemy(configId);
                if (view == null)
                    view = InstantiateInactive(this.GetUtility<IViewInstanceProvider>(), prefabView, arcadeRoot, position, Quaternion.identity);
                if (view == null)
                {
                    error = "街机敌人表现创建失败";
                    return false;
                }

                try
                {
                    view.BeginPresentationUse();
                    view.ConfigureRuntime(runtimeId, arcadeMapInstanceId);
                    if (!this.GetUtility<IRuntimeConfigProvider>().TryGetEnemy(configId, out var weaponConfig, out var weaponError))
                    {
                        ReleaseArcadeView(view);
                        error = weaponError ?? $"街机敌人配置不可用：{configId}";
                        return false;
                    }

                    if (!ValidatePresentationWeaponKind(view, weaponConfig, out var presentationError) || view.GetComponent<CharacterWeaponPresenter>() != null && !view.SetCombatWeapon(weaponConfig.WeaponId))
                    {
                        ReleaseArcadeView(view);
                        error = presentationError ?? $"街机敌人武器表现不可用：{configId}/{weaponConfig.WeaponId}";
                        return false;
                    }

                    view.SetPresentationVariant(runtimeId);
                    view.SetNavigationEnabled(false);
                    view.SetHealthBarVisible(persistentHealthBar);
                    view.gameObject.SetActive(true);
                    current = new ArcadeEnemyPresentationEntry(runtimeId, configId, view, currentHealth, position, attackSequence, persistentHealthBar);
                    arcadeEnemies.Add(runtimeId, current);
                }
                catch (Exception exception)
                {
                    ReleaseArcadeView(view);
                    error = $"街机敌人表现初始化失败：{configId} / {exception.Message}";
                    return false;
                }
            }

            if (current.PersistentHealthBar != persistentHealthBar)
            {
                current.PersistentHealthBar = persistentHealthBar;
                current.View.SetHealthBarVisible(ShouldShowArcadeHealthBar(current.PersistentHealthBar, current.HealthBarRevealRemaining));
            }

            var direction = facing;
            direction.y = 0f;
            current.View.transform.position = position;
            if (direction.sqrMagnitude > 0.0001f)
                current.View.transform.rotation = Quaternion.LookRotation(direction.normalized, arcadeRoot.up);
            if (currentHealth < current.LastHealth)
            {
                current.View.PlayHitFeedback();
                current.View.ShowDamage(current.LastHealth - currentHealth);
                current.HealthBarRevealRemaining = ArcadeHealthBarRevealSeconds;
                current.View.SetHealthBarVisible(true);
            }

            current.View.SetHealthDisplay(currentHealth, maximumHealth);
            current.View.SetTelegraphVisible(telegraph);
            if (attackSequence > 0 && attackSequence != current.LastAttackSequence)
                current.View.PlayAttackAnimation();
            current.LastHealth = currentHealth;
            current.LastPosition = position;
            current.LastAttackSequence = attackSequence;
            return true;
        }

        /// <summary>给存活敌人投影牛撞姿态，回池由EnemyView显式复位。</summary>
        public void SetHerdImpact(int runtimeId,FirepowerLoop.Arcade.ArcadeHerdImpactState state,Vector3 direction)
        {if(arcadeEnemies.TryGetValue(runtimeId,out var entry))entry.View?.SetHerdImpact(state,direction);}

        public void SetDockSeaEntry(int runtimeId,FirepowerLoop.Arcade.ArcadeDockSeaEntryState state,Vector3 forward,Vector3 up)
        {if(arcadeEnemies.TryGetValue(runtimeId,out var entry))entry.View?.SetDockSeaEntry(state,forward,up);}
        public void SetGroundEntry(int runtimeId,SurvivorGroundEntryState state,Vector3 forward,Vector3 up)
        {
            if(arcadeEnemies.TryGetValue(runtimeId,out var entry)&&arcadeRoot!=null)
            {
                entry.View?.SetGroundEntry(state,forward,up);
                groundEntries ??= new EnemyGroundEntryPresentation(arcadeRoot);
                groundEntries.Sync(runtimeId,entry.View,state,forward,up);
            }
        }

        /// <summary>把当前攻击阶段交给正式模型；异步未就绪时等待下一帧投影。</summary>
        public void SetMeleeAttack(int runtimeId,float duration,float remaining,float recovery,Vector3 direction)
        {if(arcadeEnemies.TryGetValue(runtimeId,out var entry))entry.View?.SetMeleeAttack(duration,remaining,recovery,direction);}

        /// <summary>敌人实例只消费状态，不自行计时伤害或创建异步资源。</summary>
        public void SetElementState(int runtimeId,bool fire,bool frost)
        {if(arcadeEnemies.TryGetValue(runtimeId,out var entry))entry.View?.SetElementState(fire,frost);}

        /// <summary>每帧均相对源比例投影，不能累乘；源Prefab与其它模式不受影响。</summary>
        public void SetPresentationScale(int runtimeId,Vector3 scale)
        {
            if(arcadeEnemies.TryGetValue(runtimeId,out var entry)&&entry.View!=null)
                entry.View.transform.localScale=Vector3.Scale(entry.OriginalScale,scale);
        }

        public void RemoveEnemy(int runtimeId, bool playDeath = false)
            => RemoveEnemy(runtimeId, playDeath, Vector3.zero, false);

        public void RemoveEnemy(int runtimeId, bool playDeath, Vector3 direction, bool explosive)
            => RemoveEnemy(runtimeId,playDeath,direction,explosive,false);

        /// <summary>从已确认的命中状态刷新附着火焰，不依靠画面距离猜测碰撞。</summary>
        public void SetEnemyBurning(int runtimeId,float remainingSeconds)
        {if(arcadeEnemies.TryGetValue(runtimeId,out var entry))entry.View?.SetFlameRemaining(remainingSeconds);}

        /// <summary>只借用当前已提交地图中的活动实例；回收或死亡的对象不作为附属物挂点。</summary>
        public bool TryGetEnemyPresentationRoot(int runtimeId,out Transform root)
        {
            root=null;
            if(arcadeRoot==null||arcadeMapInstanceId<=0||!arcadeEnemies.TryGetValue(runtimeId,out var entry)||entry.View==null||!entry.View.gameObject.activeInHierarchy)return false;
            root=entry.View.transform;return root.IsChildOf(arcadeRoot);
        }

        /// <summary>只克隆已有资源中的效果组，不创建额外敌人、单位或加载句柄。</summary>
        public bool TryCreateFlameFeedback(Transform parent,out EnemyFlameFeedback feedback)
        {
            feedback=null;if(parent==null)return false;
            foreach(var entry in committedPrefabs.Values)
            {
                var template=entry.Prefab!=null?entry.Prefab.GetComponentInChildren<EnemyFlameFeedback>(true):null;
                if(template==null)continue;
                feedback=UnityEngine.Object.Instantiate(template,parent,false);
                feedback.ResetForReuse();return true;
            }
            return false;
        }

        public void RemoveEnemy(int runtimeId,bool playDeath,Vector3 direction,bool explosive,bool flameKill)
            => RemoveEnemy(runtimeId,playDeath,direction,explosive,flameKill,0);

        /// <summary>仅接管当前地图子树内依赖完整的正式演员，复用原死亡路径；外部实例最终销毁而非混入Prefab池。</summary>
        public bool TryPlayExternalEnemyDeath(int runtimeId,EnemyView view,Vector3 direction,bool explosive,bool flameKill,int impactKind)
        {
            var reaction=view!=null?view.GetComponent<EnemyPhysicalReaction>():null;
            if(released||runtimeId<=0||arcadeRoot==null||arcadeMapInstanceId<=0||view==null||!view.transform.IsChildOf(arcadeRoot)||
                view.Animator==null||view.Animator.runtimeAnimatorController==null||reaction==null||!reaction.IsReady||
                explosive&&view.ExplosionDeathTemplate==null||flameKill&&view.GetComponentInChildren<EnemyFlameFeedback>(true)==null||
                arcadeEnemies.ContainsKey(runtimeId)||dyingArcadeEnemies.Exists(e=>e.RuntimeId==runtimeId))return false;
            var entry=new ArcadeEnemyPresentationEntry(runtimeId,string.Empty,view,0,view.transform.position,0,false){ExternalOwned=true};
            // 先通过完整校验，再一次性提交归属；原轮根销毁从此不再包含该演员。
            view.transform.SetParent(arcadeRoot,true);view.Animator.enabled=true;arcadeEnemies.Add(runtimeId,entry);
            RemoveEnemy(runtimeId,true,direction,explosive,flameKill,impactKind);return true;
        }

        /// <summary>力度只影响已裁决死亡的骨骼，不改变尸体与特效预算。</summary>
        public void RemoveEnemy(int runtimeId,bool playDeath,Vector3 direction,bool explosive,bool flameKill,int impactKind)
        {
            if (!arcadeEnemies.TryGetValue(runtimeId, out var entry))
                return;
            groundEntries?.Interrupt(runtimeId);
            arcadeEnemies.Remove(runtimeId);
            entry.View?.ResetElementFeedback();
            if (playDeath && entry.View != null)
            {
                if (explosive && arcadeRoot != null && entry.View.ExplosionDeathTemplate != null)
                {
                    if (explosionDeaths == null)
                        explosionDeaths = new EnemyExplosionDeathPresentation(arcadeRoot, entry.View.ExplosionDeathTemplate, explosionDeathBudget);
                    explosionDeaths.Play(entry.View.transform.position, direction);
                }
                entry.View.PlayFlameDeath(flameKill);
                while (dyingArcadeEnemies.Count >= visibleCorpseBudget)
                {
                    RecycleArcadeEnemy(dyingArcadeEnemies[0]);
                    dyingArcadeEnemies.RemoveAt(0);
                }
                int activePhysics = 0;
                foreach (var dying in dyingArcadeEnemies)
                    if (dying.View != null && dying.View.HasPendingDeathPhysics) activePhysics++;
                for (int i = 0; activePhysics >= corpseBudget && i < dyingArcadeEnemies.Count; i++)
                {
                    var dying = dyingArcadeEnemies[i].View;
                    if (dying == null || !dying.HasPendingDeathPhysics) continue;
                    dying.StopDeathSimulation();
                    activePhysics--;
                }
                if (entry.View.TryPlayPhysicalDeathWithImpact(direction, explosive, impactKind, out var durationSeconds) ||
                    entry.View.TryPlayDeathAnimation(out durationSeconds))
                {
                    entry.View.SetHealthBarVisible(false);
                    entry.View.SetTelegraphVisible(false);
                    entry.ReleaseTime = Time.time + durationSeconds;
                    dyingArcadeEnemies.Add(entry);
                    return;
                }
            }

            RecycleArcadeEnemy(entry);
        }

        public void ClearArcadeEnemies()
        {
            ClearEnchantPulses();
            explosionDeaths?.Clear();
            groundEntries?.Clear();
            var values = new List<ArcadeEnemyPresentationEntry>(arcadeEnemies.Values);
            arcadeEnemies.Clear();
            for (var i = 0; i < values.Count; i++)
                RecycleArcadeEnemy(values[i]);
            for (var i = 0; i < dyingArcadeEnemies.Count; i++)
                RecycleArcadeEnemy(dyingArcadeEnemies[i]);
            dyingArcadeEnemies.Clear();
        }

        /// <summary>街机地图候选阶段只预载会出现在波次中的敌人 Prefab，不创建正式战斗实体。</summary>
        private async UniTask<MapControllerResult> PrepareArcadeAsync(MapPreparationContext context, CancellationToken cancellationToken)
        {
            EnemyPhysicalReaction.ConfigureCollisionLayers();
            var provider = this.GetUtility<IRuntimeConfigProvider>();
            string catalogError = null;
            if (provider == null || !provider.TryGetArcadeCatalog(out var catalog, out catalogError))
                return FailPrepared("敌人准备失败：" + (catalogError ?? "街机配置不可用"));
            var enemyIds = new HashSet<string>(StringComparer.Ordinal);
            var survivorIds = new HashSet<string>(StringComparer.Ordinal);
            // 闯关与联机保持原集合；幸存者只准备自己的敌池。
            if (context.Mode != MapPreparationMode.Survivor)
            {
                foreach (var group in catalog.EnemyGroups)
                    foreach (var member in group.Members)
                        if (!string.IsNullOrWhiteSpace(member.EnemyId))
                            enemyIds.Add(member.EnemyId);
            }
            // 独立模式敌池同样属于入场准备，不能依赖它恰好出现在闯关敌群里。
            if(provider.HasSurvivorEnemyRoster)
            {
                if(!provider.TryGetSurvivorEnemyRoster(out var roster,out var rosterError))return FailPrepared(rosterError);
                foreach(var entry in roster.Entries){enemyIds.Add(entry.EnemyId);survivorIds.Add(entry.EnemyId);}
            }
            foreach (var enemyId in enemyIds)
            {
                if (!provider.TryGetEnemy(enemyId, out var config, out var configError))
                    return FailPrepared("敌人准备失败：" + configError);
                var prefabResult = await LoadEnemyPrefabAsync(config, cancellationToken);
                if (!prefabResult.Success)
                    return FailPrepared(prefabResult.Error);
                if (!ValidatePrefab(prefabResult.Prefab, out var readyView, out var prefabError))
                    return FailPrepared(prefabError);
                if(survivorIds.Contains(enemyId)&&!readyView.ValidateGroundEntry(out var groundError))return FailPrepared(groundError);
                if(survivorIds.Contains(enemyId)&&!readyView.ValidateElementFeedback(out var elementError))return FailPrepared(elementError);
                if(context.Mode==MapPreparationMode.Survivor&&survivorIds.Contains(enemyId))
                {
                    var hit=readyView.GetComponentInChildren<SurvivorHitFeedbackView>(true);
                    if(hit==null)return FailPrepared("幸存者丧尸缺少受击模板");
                    if(!hit.Validate(out var hitError))return FailPrepared(hitError);
                }
                if(survivorIds.Contains(enemyId)&&readyView.SurvivorEnchantRingTemplate==null)return FailPrepared("敌人准备失败：附魔标识模板缺失 "+config.Id);
            }

            arcadeCandidateRoot = context.Scene.DynamicObjectRoot;
            arcadeCandidateMapInstanceId = context.MapInstanceId;
            stagedArcade = true;
            return MapControllerResult.Ok();
        }

        private EnemyView TakeArcadeEnemy(string configId)
        {
            if (!arcadeEnemyPool.TryGetValue(configId, out var pool))
                return null;
            while (pool.Count > 0)
            {
                var view = pool.Pop();
                if (view != null)
                    return view;
            }

            return null;
        }

        private void RecycleArcadeEnemy(ArcadeEnemyPresentationEntry entry)
        {
            if(entry!=null)groundEntries?.Interrupt(entry.RuntimeId);
            if (entry?.View == null)
                return;
            entry.View.SetNavigationEnabled(false);
            entry.View.SetTelegraphVisible(false);
            entry.View.ResetPhysicalFeedback();
            entry.View.transform.localScale=entry.OriginalScale;
            entry.View.gameObject.SetActive(false);
            entry.View.ResetWeaponSelection();
            if(entry.ExternalOwned){ReleaseArcadeView(entry.View);return;}
            if (!arcadeEnemyPool.TryGetValue(entry.ConfigId, out var pool))
            {
                pool = new Stack<EnemyView>();
                arcadeEnemyPool.Add(entry.ConfigId, pool);
            }

            pool.Push(entry.View);
        }

        /// <summary>地图持有的纯表现地面，只与尸体层接触，不改变战斗几何或导航。</summary>
        private void CreateRagdollFloor()
        {
            int layer = LayerMask.NameToLayer(EnemyPhysicalReaction.FloorLayerName);
            if (arcadeRoot == null || layer < 0) return;
            ragdollFloor = new GameObject("EnemyRagdollFloor");
            ragdollFloor.layer = layer;
            ragdollFloor.transform.SetParent(arcadeRoot, false);
            var collider = ragdollFloor.AddComponent<BoxCollider>();
            collider.center = new Vector3(0, -.05f, 0);
            collider.size = new Vector3(200, .1f, 200);
        }

        private void ReleaseArcadePresentation()
        {
            ClearEnchantPulses();
            groundEntries?.Dispose();groundEntries=null;
            explosionDeaths?.Dispose();
            explosionDeaths = null;
            if (ragdollFloor != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(ragdollFloor);
                else UnityEngine.Object.DestroyImmediate(ragdollFloor);
                ragdollFloor = null;
            }
            foreach (var entry in arcadeEnemies.Values)
                ReleaseArcadeView(entry.View);
            arcadeEnemies.Clear();
            for (var i = 0; i < dyingArcadeEnemies.Count; i++)
                ReleaseArcadeView(dyingArcadeEnemies[i].View);
            dyingArcadeEnemies.Clear();
            foreach (var pool in arcadeEnemyPool.Values)
                while (pool.Count > 0)
                {
                    var view = pool.Pop();
                    ReleaseArcadeView(view);
                }

            arcadeEnemyPool.Clear();
            arcadeRoot = null;
            arcadeMapInstanceId = 0;
        }

        /// <summary>先释放表现实例持有的临时材质，再交给既有实例提供器销毁；支持重复释放。</summary>
        private void ReleaseArcadeView(EnemyView view)
        {
            if (view == null) return;
            view.ReleasePresentationResources();
            this.GetUtility<IViewInstanceProvider>().Release(view.gameObject);
        }

        private MapControllerResult FailPrepared(string error)
        {
            ReleaseStaged();
            ReleaseTemporaryPrefabs();
            arcadeCandidateRoot = null;
            arcadeCandidateMapInstanceId = 0;
            stagedArcade = false;
            return MapControllerResult.Fail(error);
        }

        /// <summary>
        /// 装配前核对本实例表现目录；表中 AttackKind 决定玩法，目录标志只验证表现与玩法一致。
        /// 旧非人形无共享 Presenter 时沿原路径，不在此创建实例或修改战斗状态。
        /// </summary>
        internal static bool ValidatePresentationWeaponKind(EnemyView view, EnemyConfigDefinition config, out string error)
        {
            error = null;
            if (view == null)
            {
                error = $"敌人 {config.Id} / 武器 {config.WeaponId}：候选实例缺失";
                return false;
            }

            var presenter = view.GetComponent<CharacterWeaponPresenter>();
            if (presenter == null)
                return true;
            var expected = config.AttackKind == global::EnemyAttackKind.Melee ? "近战" : config.AttackKind == global::EnemyAttackKind.Projectile ? "投射" : $"不支持的玩法类别 {config.AttackKind}";
            var prefix = $"敌人 {config.Id} / 武器 {config.WeaponId}：期望 {expected}";
            var catalog = presenter.Catalog;
            if (catalog == null)
            {
                error = prefix + "，实例缺少共享表现目录";
                return false;
            }

            if (!catalog.ValidateIdentities(out var catalogError))
            {
                error = prefix + "，目录身份校验失败：" + catalogError;
                return false;
            }

            var entry = catalog.Find(config.WeaponId);
            if (entry == null)
            {
                error = prefix + "，目录缺少该精确武器 ID";
                return false;
            }

            var actual = entry.IsProjectile ? "投射" : "近战";
            if ((config.AttackKind != global::EnemyAttackKind.Melee && config.AttackKind != global::EnemyAttackKind.Projectile) || entry.IsProjectile != (config.AttackKind == global::EnemyAttackKind.Projectile))
            {
                error = prefix + "，实际目录类别 " + actual;
                return false;
            }

            return true;
        }

        private async UniTask<PrefabLoadResult> LoadEnemyPrefabAsync(EnemyConfigDefinition config, CancellationToken cancellationToken)
        {
            if (committedPrefabs.TryGetValue(config.Id, out var committed) && committed.Prefab != null)
            {
                return PrefabLoadResult.Ok(committed.Prefab);
            }

            if (temporaryPrefabs.TryGetValue(config.Id, out var temporary) && temporary.Prefab != null)
            {
                return PrefabLoadResult.Ok(temporary.Prefab);
            }

            if (loadingPrefabs.ContainsKey(config.Id))
            {
                return PrefabLoadResult.Fail("敌人准备失败：敌人 Prefab 正在加载");
            }

            var state = new LoadingState();
            loadingPrefabs.Add(config.Id, state);
            state.Handle = ResourceLoader.LoadAssetAsync<GameObject>(config.PrefabAddress, asset =>
            {
                state.CallbackArrived = true;
                if (state.CancelledBeforeCallback || released)
                {
                    ReleaseHandleOnce(state);
                    loadingPrefabs.Remove(config.Id);
                    state.Completion.TrySetResult(null);
                    return;
                }

                state.Completion.TrySetResult(asset);
            });
            using var cancellationRegistration = cancellationToken.Register(() =>
            {
                state.CancelledBeforeCallback = !state.CallbackArrived;
                state.Completion.TrySetCanceled(cancellationToken);
            });
            GameObject prefab;
            try
            {
                prefab = await state.Completion.Task;
            }
            catch (OperationCanceledException)
            {
                if (state.CallbackArrived)
                {
                    loadingPrefabs.Remove(config.Id);
                }

                return PrefabLoadResult.Fail("敌人准备失败：请求已取消");
            }

            loadingPrefabs.Remove(config.Id);
            if (prefab == null)
            {
                ReleaseHandleOnce(state);
                return PrefabLoadResult.Fail("敌人准备失败：敌人 Prefab 加载失败");
            }

            if (cancellationToken.IsCancellationRequested || released)
            {
                ReleaseHandleOnce(state);
                return PrefabLoadResult.Fail("敌人准备失败：请求已取消");
            }

            temporaryPrefabs[config.Id] = new PrefabCacheEntry(prefab, state.Handle);
            return PrefabLoadResult.Ok(prefab);
        }

        private static void ReleaseHandleOnce(LoadingState state)
        {
            if (state.Handle.IsValid && !state.HandleReleased)
            {
                ResourceLoader.Release(state.Handle);
                state.HandleReleased = true;
            }
        }

        /// <summary>在禁用的临时父节点下创建实例，避免首次 OnEnable 先于武器和生命配置执行。</summary>
        private static EnemyView InstantiateInactive(IViewInstanceProvider instances, EnemyView prefab, Transform parent, Vector3 position, Quaternion rotation)
        {
            var staging = new GameObject("EnemyPresentationStaging");
            staging.SetActive(false);
            try
            {
                var view = instances?.Instantiate(prefab, staging.transform, position, rotation);
                if (view == null)
                    return null;
                if (view.gameObject.activeInHierarchy)
                {
                    instances.Release(view.gameObject);
                    throw new InvalidOperationException("敌人候选实例创建时意外激活");
                }

                view.gameObject.SetActive(false);
                view.transform.SetParent(parent, true);
                return view;
            }
            finally
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(staging);
                else
                    UnityEngine.Object.DestroyImmediate(staging);
            }
        }

        private static bool ValidatePrefab(GameObject prefab, out EnemyView view, out string error)
        {
            view = null;
            if (prefab == null)
            {
                error = "敌人准备失败：Prefab 为空";
                return false;
            }

            view = prefab.GetComponent<EnemyView>();
            if (view == null)
            {
                error = "敌人准备失败：Prefab 根缺少 EnemyView";
                return false;
            }

            if (prefab.GetComponent<Collider>() == null)
            {
                error = "敌人准备失败：Prefab 根缺少 Collider";
                return false;
            }

            if (prefab.GetComponent<UnityEngine.AI.NavMeshAgent>() == null)
            {
                error = "敌人准备失败：Prefab 根缺少 NavMeshAgent";
                return false;
            }

            if (!view.ValidateDamageNumbers(out error))
            {
                error = "敌人准备失败：" + error;
                return false;
            }

            error = null;
            return true;
        }

        private void PromoteTemporaryPrefabs()
        {
            foreach (var pair in temporaryPrefabs)
            {
                committedPrefabs[pair.Key] = pair.Value;
            }

            temporaryPrefabs.Clear();
        }

        private void ReleaseTemporaryPrefabs()
        {
            foreach (var pair in temporaryPrefabs)
            {
                if (pair.Value.Handle.IsValid)
                {
                    ResourceLoader.Release(pair.Value.Handle);
                }
            }

            temporaryPrefabs.Clear();
        }

        private void ReleaseCommittedPrefabs()
        {
            foreach (var pair in committedPrefabs)
            {
                if (pair.Value.Handle.IsValid)
                {
                    ResourceLoader.Release(pair.Value.Handle);
                }
            }

            committedPrefabs.Clear();
        }

        private void ReleaseStaged()
        {
            stagedPrepared = false;
        }

        private void OnUpdate()
        {
            if (mapFeedbackSuspended || arcadeRoot == null) return;
            TickArcadeFeedback(Time.deltaTime,Time.time);
        }
        /// <summary>统一表现步进；参数同时用于正式生命周期和有界隔离检查。</summary>
        private void TickArcadeFeedback(float seconds,float now)
        {
            // 幸存者升级暂停不一定切换AppState；同时遵守本模式暂停与既有活动门禁。
            var survivor=architecture.GetSystem<SurvivorSystem>().Snapshot;
            groundEntries?.Tick(seconds,herdActivityPaused||(survivor.Active&&survivor.Paused));
            explosionDeaths?.Tick(seconds);
            for (var i = dyingArcadeEnemies.Count - 1; i >= 0; i--)
            {
                var entry = dyingArcadeEnemies[i];
                if (entry.View == null)
                {
                    dyingArcadeEnemies.RemoveAt(i);
                    continue;
                }
                if(herdActivityPaused&&entry.View.IsHerdCorpse){entry.ReleaseTime+=seconds;continue;}
                entry.View?.TickCombatFeedback(seconds);
                entry.View?.SetCorpseFade(entry.ReleaseTime - now);
                if (entry.View != null && now < entry.ReleaseTime)
                    continue;
                RecycleArcadeEnemy(entry);
                dyingArcadeEnemies.RemoveAt(i);
            }

            var appState=architecture.GetModel<AppStateModel>();
            bool elementsPaused=herdActivityPaused||!survivor.Active||survivor.Paused||appState==null||appState.CurrentState.Value!=AppState.Playing||UIHelper.HasUIOpen;
            TickEnchantPulses(seconds,elementsPaused);
            foreach (var entry in arcadeEnemies.Values)
            {
                if (entry.View == null) continue;
                entry.View.TickSurvivorHitFeedback(elementsPaused?0:seconds);
                entry.View?.TickCombatFeedback(seconds);
                entry.View?.TickElementFeedback(elementsPaused?0:Mathf.Min(seconds,.05f));
                if (entry.View == null || entry.PersistentHealthBar)
                    continue;
                var before = entry.HealthBarRevealRemaining;
                entry.HealthBarRevealRemaining = AdvanceArcadeHealthBarReveal(before, seconds);
                if (before > 0f && entry.HealthBarRevealRemaining <= 0f)
                    entry.View.SetHealthBarVisible(false);
            }
        }

        private void OnLateUpdate()
        {
            if (mapFeedbackSuspended || arcadeRoot == null) return;
            foreach (var entry in arcadeEnemies.Values)
                if (entry.View != null) entry.View.LateTickCombatFeedback();
            // 死亡失衡阶段仍需在Animator后交接骨骼，即使此帧没有主相机也要完成。
            foreach (var entry in dyingArcadeEnemies)
                if (entry.View != null) entry.View.LateTickCombatFeedback();
            var camera = Camera.main;
            if (camera == null)
            {
                return;
            }

            foreach (var entry in arcadeEnemies.Values)
                if (entry.View != null) entry.View.FaceWorldHuds(camera.transform.position, camera.transform.up);
        }

        /// <summary>敌人表现条目，负责关联敌人类型与对应的外观资源。</summary>
        private sealed class ArcadeEnemyPresentationEntry
        {
            public ArcadeEnemyPresentationEntry(int runtimeId, string configId, EnemyView view, int health, Vector3 position, int attackSequence, bool persistentHealthBar)
            {
                RuntimeId = runtimeId;
                ConfigId = configId;
                View = view;
                OriginalScale = view!=null?view.transform.localScale:Vector3.one;
                LastHealth = health;
                LastPosition = position;
                LastAttackSequence = attackSequence;
                PersistentHealthBar = persistentHealthBar;
            }

            public int RuntimeId { get; }
            public string ConfigId { get; }
            public EnemyView View { get; }
            /// <summary>本次取出时的源比例，回池前恢复，避免污染后续闯关实例。</summary>
            public Vector3 OriginalScale { get; }
            public int LastHealth { get; set; }
            public Vector3 LastPosition { get; set; }
            public int LastAttackSequence { get; set; }
            /// <summary>外部演员只借用尸体管线，回收不进入原配置池。</summary>
            public bool ExternalOwned { get; set; }
            /// <summary>Boss 血条常驻；普通敌人只在受击计时窗口内显示。</summary>
            public bool PersistentHealthBar { get; set; }
            /// <summary>普通敌人血条剩余显示时间，单位秒；0 表示隐藏。</summary>
            public float HealthBarRevealRemaining { get; set; }
            /// <summary>街机规则实体已移除后，死亡表现允许保留到此游戏时间。</summary>
            public float ReleaseTime { get; set; }
        }

        internal static bool ShouldShowArcadeHealthBar(bool persistent, float revealRemainingSeconds) => persistent || revealRemainingSeconds > 0f;
        internal static float AdvanceArcadeHealthBarReveal(float remainingSeconds, float deltaTime) => Mathf.Max(0f, remainingSeconds - Mathf.Max(0f, deltaTime));
        private readonly struct PrefabCacheEntry
        {
            public PrefabCacheEntry(GameObject prefab, ResourceLoadHandle handle)
            {
                Prefab = prefab;
                Handle = handle;
            }

            public GameObject Prefab { get; }
            public ResourceLoadHandle Handle { get; }
        }

        /// <summary>敌人资源加载状态，负责记录敌人表现资源的加载结果。</summary>
        private sealed class LoadingState
        {
            public readonly UniTaskCompletionSource<GameObject> Completion = new UniTaskCompletionSource<GameObject>();
            public ResourceLoadHandle Handle;
            public bool HandleReleased;
            public bool CallbackArrived;
            public bool CancelledBeforeCallback;
        }

        private readonly struct PrefabLoadResult
        {
            private PrefabLoadResult(bool success, GameObject prefab, string error)
            {
                Success = success;
                Prefab = prefab;
                Error = error;
            }

            public bool Success { get; }
            public GameObject Prefab { get; }
            public string Error { get; }

            public static PrefabLoadResult Ok(GameObject prefab)
            {
                return new PrefabLoadResult(true, prefab, null);
            }

            public static PrefabLoadResult Fail(string error)
            {
                return new PrefabLoadResult(false, null, error);
            }
        }
    }
}
