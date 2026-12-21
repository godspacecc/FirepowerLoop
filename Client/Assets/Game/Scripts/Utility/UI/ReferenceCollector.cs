using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game
{
    /// <summary>
    /// 保存一个可在编辑器中配置的对象引用及其名称。
    /// </summary>
    [Serializable]
    public class ReferenceCollectorData
    {
        public string key;
        public Object gameObject;
        public string TypeName;
    }

    /// <summary>
    /// 按名称排序对象引用，确保编辑器中的列表顺序稳定。
    /// </summary>
    public sealed class ReferenceCollectorDataComparer : IComparer<ReferenceCollectorData>
    {
        public int Compare(ReferenceCollectorData x, ReferenceCollectorData y)
        {
            return string.Compare(x?.key, y?.key, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// 在编辑器中保存对象引用，并允许运行时按名称和类型取回对象。
    /// </summary>
    public class ReferenceCollector : MonoBehaviour, ISerializationCallbackReceiver
    {
        public List<ReferenceCollectorData> data = new List<ReferenceCollectorData>();

        private readonly Dictionary<string, Object> _dict = new Dictionary<string, Object>();

#if UNITY_EDITOR
        public void Add(string key, Object obj)
        {
            var serializedObject = new UnityEditor.SerializedObject(this);
            var dataProperty = serializedObject.FindProperty("data");

            var index = 0;
            for (; index < data.Count; index++)
            {
                if (data[index].key == key)
                {
                    break;
                }
            }

            if (index != data.Count)
            {
                var element = dataProperty.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("gameObject").objectReferenceValue = obj;
                element.FindPropertyRelative("TypeName").stringValue = ResolveTypeName(obj);
            }
            else
            {
                dataProperty.InsertArrayElementAtIndex(index);
                var element = dataProperty.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("key").stringValue = key;
                element.FindPropertyRelative("gameObject").objectReferenceValue = obj;
                element.FindPropertyRelative("TypeName").stringValue = ResolveTypeName(obj);
            }

            UnityEditor.EditorUtility.SetDirty(this);
            serializedObject.ApplyModifiedProperties();
            serializedObject.UpdateIfRequiredOrScript();
        }

        public void Remove(string key)
        {
            var serializedObject = new UnityEditor.SerializedObject(this);
            var dataProperty = serializedObject.FindProperty("data");

            var index = 0;
            for (; index < data.Count; index++)
            {
                if (data[index].key == key)
                {
                    break;
                }
            }

            if (index != data.Count)
            {
                dataProperty.DeleteArrayElementAtIndex(index);
            }

            UnityEditor.EditorUtility.SetDirty(this);
            serializedObject.ApplyModifiedProperties();
            serializedObject.UpdateIfRequiredOrScript();
        }

        public void Clear()
        {
            var serializedObject = new UnityEditor.SerializedObject(this);
            serializedObject.FindProperty("data").ClearArray();
            UnityEditor.EditorUtility.SetDirty(this);
            serializedObject.ApplyModifiedProperties();
            serializedObject.UpdateIfRequiredOrScript();
        }

        public void Sort()
        {
            data.Sort(new ReferenceCollectorDataComparer());
            UnityEditor.EditorUtility.SetDirty(this);
        }

        private static string ResolveTypeName(Object obj)
        {
            if (obj is GameObject)
            {
                return typeof(GameObject).FullName;
            }

            return obj != null ? obj.GetType().FullName : string.Empty;
        }
#endif

        public T Get<T>(string key) where T : class
        {
            return _dict.TryGetValue(key, out var value) ? value as T : null;
        }

        public Object GetObject(string key)
        {
            return _dict.TryGetValue(key, out var value) ? value : null;
        }

        public void OnBeforeSerialize()
        {
        }

        public void OnAfterDeserialize()
        {
            _dict.Clear();
            foreach (var item in data)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.key) || _dict.ContainsKey(item.key))
                {
                    continue;
                }

                _dict.Add(item.key, item.gameObject);
            }
        }
    }
}
