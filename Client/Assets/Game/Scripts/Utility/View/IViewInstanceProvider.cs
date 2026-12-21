using QFramework;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// 提供创建和释放画面对象的接口。
    /// </summary>
    public interface IViewInstanceProvider : IUtility
    {
        T Instantiate<T>(T prefab, Transform parent, Vector3 position, Quaternion rotation) where T : Component;
        void Release(GameObject instance);
    }
}
