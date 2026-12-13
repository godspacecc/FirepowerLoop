using QFramework;
using TMPro;
using UnityEngine;

namespace Game
{
    /// <summary>红点显示组件，负责按红点状态显示标记和未读数量。</summary>
    public sealed class RedPointView : MonoBehaviour
    {
        /// <summary>关联的红点节点标识。</summary>
        [SerializeField] private string nodeId;
        /// <summary>红点标记的显示对象。</summary>
        [SerializeField] private GameObject markRoot;
        /// <summary>显示多个未读项数量的文本。</summary>
        [SerializeField] private TMP_Text countText;
        /// <summary>用于取消红点状态变化通知的对象。</summary>
        private IUnRegister unregister;

        /// <summary>红点系统中关联节点的标识。</summary>
        public string NodeId
        {
            get => nodeId;
            set => nodeId = value;
        }

        /// <summary>启用时读取当前状态并开始监听红点变化。</summary>
        private void OnEnable()
        {
            Apply(Game.Interface.GetSystem<RedPointSystem>().GetState(nodeId));
            unregister = Game.Interface.RegisterEvent<RedPointChangedEvent>(OnRedPointChanged);
        }

        /// <summary>停用时停止监听红点变化。</summary>
        private void OnDisable()
        {
            unregister?.UnRegister();
            unregister = null;
        }

        /// <summary>收到关联节点变化时更新对应显示。</summary>
        private void OnRedPointChanged(RedPointChangedEvent e)
        {
            if (e.Id == nodeId)
            {
                Apply(new RedPointState(e.Id, e.Active, e.Count));
            }
        }

        /// <summary>按红点状态更新标记和数量。</summary>
        private void Apply(RedPointState state)
        {
            if (markRoot != null)
            {
                markRoot.SetActive(state.Active);
            }

            if (countText != null)
            {
                countText.gameObject.SetActive(state.Active && state.Count > 1);
                countText.text = state.Count > 1 ? state.Count.ToString() : string.Empty;
            }
        }
    }
}
