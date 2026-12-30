using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    public class DefenseMapSelectUI : BaseUI
    {
        public TextMeshProUGUI ModeText;
        public TextMeshProUGUI TitleText;
        public TextMeshProUGUI AvailableTitle;
        public TextMeshProUGUI CurrentTitle;
        public TextMeshProUGUI NameText;
        public TextMeshProUGUI DescriptionText;
        public Image PreviewImage;
        public CustomListView Entries;
        public ScrollRect Scroll;
        public Button BtnBack;
        public TextMeshProUGUI BackLabel;
        public Button BtnStart;
        public TextMeshProUGUI StartLabel;
    }
}
