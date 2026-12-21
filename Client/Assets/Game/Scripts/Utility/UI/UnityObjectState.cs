using UnityEngine;

namespace Game
{
    /// <summary>
    /// 判断 Unity 对象是否为空或已经销毁。
    /// </summary>
    public static class UnityObjectState
    {
        public static bool IsMissing(Object target)
        {
            return target == null;
        }
    }
}
