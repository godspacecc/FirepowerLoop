using System;
using System.Linq;
using QFramework;

namespace Game
{
    /// <summary>处理据点工坊的武器提交、研究、打造及撤离确认。</summary>
    public sealed class DefenseWorkshopSystem : AbstractSystem
    {
        internal const string FacilityId = "weapon_workshop";
        private DefenseWorkshopModel Work => this.GetModel<DefenseWorkshopModel>();
        private DefenseWeaponCodexModel Progress => this.GetModel<DefenseWeaponCodexModel>();
        private DefenseGroundWeaponSystem Weapons => this.GetSystem<DefenseGroundWeaponSystem>();
        private DefenseSupplySystem Supplies => this.GetSystem<DefenseSupplySystem>();
        private DefenseWeaponCodexFileStore store;
        private DefenseWeaponCodexSaveData saved;

        protected override void OnInit() { }
        protected override void OnDeinit() => Stop();

        /// <summary>在开局固定存档归属，切换账号不会改变这一局的结算目标。</summary>
        internal void BeginRun(long playerId)
        {
            Stop();
            store = new DefenseWeaponCodexFileStore(playerId);
            if (!store.TryRead(out saved, out var error))
                Log.Warning($"[DefenseWorkshopSystem] {error}");
        }

        internal void Stop()
        {
            Work.Clear();
            Progress.Clear();
            store = null;
            saved = null;
        }

        internal void Discover(string weaponId) => Progress.Discovered.Add(weaponId);

        internal bool TryCommitEvacuation(out string error)
        {
            error = null;
            return store == null || store.TryCommit(Progress, out error);
        }

        internal bool KnowsRecipe(string weaponId) =>
            Progress.Researched.Contains(weaponId) || saved?.Researched.Contains(weaponId) == true;

        internal string ResearchWeaponId => Work.WeaponId;
        internal float ResearchRemainingSeconds => Work.RemainingSeconds;
        internal DefenseGroundWeaponDefinition HeldRecipe => Weapons.Recipe(Weapons.HeldWeaponId);

        internal DefenseGroundWeaponDefinition[] GetKnownRecipes() =>
            Weapons.Recipes.Where(recipe => KnowsRecipe(recipe.WeaponId)).ToArray();

        /// <summary>打开界面和执行操作共用实际交互范围及建筑完工检查。</summary>
        internal bool CanUse() => this.GetSystem<DefenseRunSystem>().CanUseCompletedBase &&
            !this.GetSystem<SurvivorSystem>().Snapshot.Paused;

        internal bool CanSubmit(string weaponId) =>
            weaponId != null && CanUse() && Work.WeaponId == null &&
            HeldRecipe?.WeaponId == weaponId && !KnowsRecipe(weaponId);

        internal bool TrySubmit(string weaponId)
        {
            if (!CanSubmit(weaponId)) return false;
            var recipe = HeldRecipe;
            if (!Weapons.TryHandInHeldWeapon(weaponId)) return false;
            Work.WeaponId = weaponId;
            Work.RemainingSeconds = recipe.WorkshopResearchSeconds;
            return true;
        }

        internal bool CanCraft(string weaponId)
        {
            var recipe = Weapons.Recipe(weaponId);
            return recipe != null && CanUse() && KnowsRecipe(weaponId) &&
                Supplies.Count(DefenseSupplySystem.BuildingMaterialId) >= recipe.WorkshopCraftMaterials;
        }

        internal bool TryCraft(string weaponId)
        {
            if (!CanCraft(weaponId)) return false;
            var recipe = Weapons.Recipe(weaponId);
            if (!Supplies.TrySpend(DefenseSupplySystem.BuildingMaterialId, recipe.WorkshopCraftMaterials))
                return false;
            Weapons.DropCraftedWeapon(weaponId, this.GetSystem<SurvivorPlayerSystem>().Position);
            return true;
        }

        /// <summary>离开主据点后研究继续，主据点被毁时中止未完成的研究。</summary>
        internal void Tick(float seconds)
        {
            if (Work.WeaponId == null) return;
            if (this.GetModel<DefenseRunModel>().BaseHealth <= 0)
            {
                Work.Clear();
                return;
            }
            Work.RemainingSeconds = Math.Max(0f, Work.RemainingSeconds - seconds);
            if (Work.RemainingSeconds > 0f) return;
            Progress.Researched.Add(Work.WeaponId);
            Work.Clear();
        }

    }
}
