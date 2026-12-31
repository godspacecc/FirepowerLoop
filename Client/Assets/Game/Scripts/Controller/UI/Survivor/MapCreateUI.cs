using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    public class MapCreateUI : BaseUI
    {
        public CustomListView ItemList;
        public TextMeshProUGUI TitleText;
        public TextMeshProUGUI CatalogText;
        public TextMeshProUGUI ItemNameText;
        public TextMeshProUGUI BlocksMovementText;
        public TextMeshProUGUI DestructibleText;
        public TextMeshProUGUI DurabilityText;
        public TextMeshProUGUI PlaceText;
        public Toggle BlocksMovementToggle;
        public Toggle DestructibleToggle;
        public GameObject DurabilityRow;
        public TMP_InputField DurabilityInput;
        public Button BtnClose;
        public Button BtnPlace;
        public TextMeshProUGUI ProjectPathLabel;
        public TextMeshProUGUI ProjectPathText;
    }
}
