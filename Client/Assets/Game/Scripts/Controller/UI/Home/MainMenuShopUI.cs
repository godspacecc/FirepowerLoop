using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>主菜单商店界面，负责承载角色展示和商店操作控件。</summary>
    public class MainMenuShopUI : BaseUI
    {
        public TextMeshProUGUI BalanceText;
        public Button BtnBack;
        public Button BtnClose;
        public CustomListView Cards;
        public TextMeshProUGUI ErrorText;
    }
}
