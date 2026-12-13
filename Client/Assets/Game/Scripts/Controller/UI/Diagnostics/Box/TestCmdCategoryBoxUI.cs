using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>测试指令分类组件，负责显示指令列表中的一个分类。</summary>
    public class TestCmdCategoryBoxUI : BaseBoxUI
    {
        public Button BtnSelect;
        public GameObject SelectedRoot;
        public TextMeshProUGUI TextLabel;
    }
}
