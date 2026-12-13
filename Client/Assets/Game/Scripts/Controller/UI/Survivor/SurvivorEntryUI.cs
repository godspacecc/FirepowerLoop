using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>幸存者入口界面，负责承载角色选择和开局操作。</summary>
    public class SurvivorEntryUI : BaseUI
    {
        public TextMeshProUGUI BalanceText;
        public Button BtnBack;
        public Button BtnClose;
        public Button BtnStart;
        public CustomListView Cards;
        public TextMeshProUGUI ErrorText;
    }
}
