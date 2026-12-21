using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 提供可拖拽列表的子项、内容区域和刷新入口。
    /// </summary>
    public interface IDraggableContainer
    {
        List<Transform> GetDraggableItems();
        Transform GetContentTransform();
    }
}
