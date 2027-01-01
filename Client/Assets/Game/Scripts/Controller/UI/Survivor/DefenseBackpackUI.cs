using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    public class DefenseBackpackUI : BaseUI
    {
        public TextMeshProUGUI MaterialsText;
        public Button BtnClose;
        public TextMeshProUGUI UsageText;
        public CustomListView Grid;
        public Button BtnQuick1;
        public TextMeshProUGUI QuickText1;
        public GameObject QuickHeld1;
        public Button BtnQuick2;
        public TextMeshProUGUI QuickText2;
        public GameObject QuickHeld2;
        public TextMeshProUGUI SelectionText;
        public Button BtnSwap;
        public Button BtnDrop;
    }
}
