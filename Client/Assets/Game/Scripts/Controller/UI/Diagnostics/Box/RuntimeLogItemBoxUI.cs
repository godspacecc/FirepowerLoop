using UnityEngine;
using TMPro;

namespace Game
{
    /// <summary>运行日志条目组件，负责显示一条日志记录。</summary>
    public class RuntimeLogItemBoxUI : BaseBoxUI
    {
        public TMP_Text TextType;
        public TMP_Text TextMessage;
        public TMP_Text TextTime;
    }
}
