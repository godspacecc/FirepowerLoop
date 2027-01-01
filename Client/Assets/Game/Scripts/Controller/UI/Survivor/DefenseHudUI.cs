using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    public class DefenseHudUI : BaseUI
    {
        public TextMeshProUGUI WaveText;
        public TextMeshProUGUI BaseText;
        public TextMeshProUGUI SupplyText;
        public TextMeshProUGUI PointText;
        public Button BtnBarricade;
        public TextMeshProUGUI BarricadeText;
        public Button BtnTurret;
        public TextMeshProUGUI TurretText;
        public Button BtnResearch;
        public TextMeshProUGUI ResearchText;
        public Button BtnUpgrade;
        public TextMeshProUGUI UpgradeText;
        public Button BtnCraft;
        public TextMeshProUGUI CraftText;
        public Button BtnUse;
        public TextMeshProUGUI UseText;
        public GameObject FacilityPanel;
        public Button BtnDemolish;
        public TextMeshProUGUI DemolishText;
        public Button BtnRebuildBase;
        public TextMeshProUGUI RebuildBaseText;
        public Button BtnCancelDemolition;
        public TextMeshProUGUI CancelDemolitionText;
        public Button BtnConfirmDemolition;
        public TextMeshProUGUI ConfirmDemolitionText;
        public Button BtnEvacuate;
        public TextMeshProUGUI EvacuateText;
        public Button BtnRepair;
        public TextMeshProUGUI RepairText;
        public Button BtnBuildMenu;
        public TextMeshProUGUI BuildMenuText;
        public Button BtnFixedBuildingMenu;
        public TextMeshProUGUI FixedBuildingMenuText;
        public CanvasGroup BuildViewport;
        public TextMeshProUGUI BarricadeCostText;
        public TextMeshProUGUI TurretCostText;
        public TextMeshProUGUI CraftCostText;
        public TextMeshProUGUI RebuildBaseCostText;
        public TextMeshProUGUI RifleAmmoText;
        public TextMeshProUGUI RifleAmmoHintText;
        public Button BtnSwapWeapon;
        public TextMeshProUGUI SwapWeaponText;
        public Button BtnRefillAmmo;
        public TextMeshProUGUI RefillAmmoText;
        public CustomListView MissionList;
        public Sprite RifleSlotSprite;
        public Sprite ShortSwordSlotSprite;
        public Sprite GreatswordSlotSprite;
        public Button BtnWeaponSlot1;
        public Sprite BowSlotSprite;
        public Sprite CrossbowSlotSprite;
        public Image WeaponSlot1Icon;
        public Button BtnWeaponSlot2;
        public Image WeaponSlot2Icon;
        /// <summary>两把随身武器的耐久数字和进度填充。</summary>
        public TextMeshProUGUI WeaponSlot1DurabilityText;
        public TextMeshProUGUI WeaponSlot2DurabilityText;
        public Image WeaponSlot1DurabilityFill;
        public Image WeaponSlot2DurabilityFill;
        public Button BtnFistSlot;
        public Button BtnBuildWorkshop;
        public TextMeshProUGUI WorkshopBuildText;
        public TextMeshProUGUI WorkshopBuildCostText;
        public Button BtnOpenWorkshop;
        public Button BtnBackpack;
    }
}
