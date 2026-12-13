using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Game
{
    /// <summary>测试指令条目组件，负责显示一条可执行指令。</summary>
    public class TestCmdEntryBoxUI : BaseBoxUI
    {
        public Button BtnSelect;
        public GameObject SelectedRoot;
        public TextMeshProUGUI TextCommand;
    }
}
