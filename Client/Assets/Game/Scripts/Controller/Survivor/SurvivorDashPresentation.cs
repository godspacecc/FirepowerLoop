using System;
using UnityEngine;

namespace Game
{
    /// <summary>幸存者本地冲刺的纯视觉表现；规则层只提供当前位置、方向和剩余时间。</summary>
    internal sealed class SurvivorDashPresentation : IDisposable
    {
        // 仅控制视觉分段和丢包后的自动收尾，实际冲刺时长由规则层决定。
        private const float VisualDashSeconds = .28f, TailSeconds = .17f;
        private readonly Transform parent, template;
        private Entry entry;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        /// <summary>唯一槽位只归本机角色所有，不维护远端玩家表现。</summary>
        private sealed class Entry
        {
            public GameObject Root;
            public Transform Burst, Ribbons, Fragments, Dust;
            public Renderer[] Renderers;
            public Color[] Colors;
            public readonly MaterialPropertyBlock Block = new();
            public float Age, Remaining, ObservedRemaining;
            public bool ObservedActive;
        }

        public SurvivorDashPresentation(Transform parent, Transform template)
        { this.parent = parent; this.template = template; }

        /// <summary>由本地权威状态更新；重复快照不重新播放起步。</summary>
        public void Set(Vector2 position, Vector2 direction, float remaining, bool visible)
        {
            if (parent == null || template == null) return;
            if (!visible)
            {
                if (entry != null)
                {
                    entry.Root.SetActive(false);
                    entry.ObservedActive = false;
                    entry.ObservedRemaining = 0;
                }
                return;
            }

            bool active = remaining > 0;
            if (entry == null)
            {
                if (!active) return;
                var instance = UnityEngine.Object.Instantiate(template.gameObject, parent, false);
                instance.name = "Dash";
                entry = new Entry
                {
                    Root = instance,
                    Burst = instance.transform.Find("Burst"),
                    Ribbons = instance.transform.Find("Ribbons"),
                    Fragments = instance.transform.Find("Fragments"),
                    Dust = instance.transform.Find("Dust")
                };
                entry.Renderers = instance.GetComponentsInChildren<Renderer>(true);
                entry.Colors = new Color[entry.Renderers.Length];
                for (int i = 0; i < entry.Renderers.Length; i++)
                    entry.Colors[i] = entry.Renderers[i].sharedMaterial.GetColor(BaseColor);
            }

            bool starts = active && (!entry.ObservedActive || remaining > entry.ObservedRemaining + .04f);
            if (starts)
            {
                entry.Age = Mathf.Max(0, VisualDashSeconds - remaining);
                entry.Remaining = Mathf.Min(VisualDashSeconds, remaining);
                var forward = new Vector3(direction.x, 0, direction.y);
                entry.Root.transform.localRotation = Quaternion.LookRotation(
                    forward.sqrMagnitude > .001f ? forward.normalized : Vector3.forward);
                entry.Root.SetActive(true);
            }
            else if (!active && entry.ObservedActive)
            {
                entry.Age = Mathf.Max(entry.Age, VisualDashSeconds);
                entry.Remaining = 0;
            }

            entry.ObservedActive = active;
            entry.ObservedRemaining = remaining;
            Move(position, visible);
            Render(entry);
        }

        /// <summary>本机移动只挪动正在冲刺的视觉锚点，不触发新冲刺。</summary>
        public void Move(Vector2 position, bool visible)
        {
            if (entry == null || !entry.Root.activeSelf) return;
            if (!visible)
            {
                entry.Root.SetActive(false);
                entry.ObservedActive = false;
                return;
            }
            if (entry.Remaining > 0)
                entry.Root.transform.localPosition = new Vector3(position.x, .12f, position.y);
        }

        /// <summary>沿用既有生命周期推进；暂停零步长冻结，缺失快照也会自动结束。</summary>
        public void Tick(float seconds)
        {
            if (entry == null || seconds <= 0 || !entry.Root.activeSelf) return;
            entry.Age += seconds;
            entry.Remaining = Mathf.Max(0, entry.Remaining - seconds);
            Render(entry);
        }

        private static void Render(Entry e)
        {
            if (e.Age >= VisualDashSeconds + TailSeconds) { e.Root.SetActive(false); return; }
            float tail = 1 - Mathf.Clamp01((e.Age - VisualDashSeconds) / TailSeconds);
            e.Burst.gameObject.SetActive(e.Age < .085f);
            e.Burst.localScale = Vector3.one * Mathf.Lerp(.6f, 1.3f, Mathf.Clamp01(e.Age / .085f));
            e.Ribbons.localScale = new Vector3(1, 1, Mathf.Lerp(.18f, 1, Mathf.Clamp01(e.Age / .07f)));
            e.Ribbons.gameObject.SetActive(e.Age < VisualDashSeconds);
            e.Fragments.gameObject.SetActive(e.Age >= VisualDashSeconds);
            e.Fragments.localScale = new Vector3(1, 1, Mathf.Lerp(.45f, 1, tail));
            e.Fragments.localPosition = Vector3.back * (1.1f + (1 - tail) * .4f);
            e.Dust.localPosition = Vector3.back * (.1f + e.Age * 1.7f);
            e.Dust.localScale = Vector3.one * (.65f + e.Age * 1.4f);
            for (int i = 0; i < e.Renderers.Length; i++)
            {
                var renderer = e.Renderers[i];
                var color = e.Colors[i];
                float alpha = renderer.transform == e.Burst ? 1 - Mathf.Clamp01(e.Age / .085f) : tail;
                color.a *= alpha;
                e.Block.SetColor(BaseColor, color);
                renderer.SetPropertyBlock(e.Block);
            }
        }

        /// <summary>清理唯一表现对象，不能留下悬空尾迹。</summary>
        public void Remove()
        {
            if (entry == null) return;
            Destroy(entry.Root);
            entry = null;
        }

        private static void Destroy(GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(go);
            else UnityEngine.Object.DestroyImmediate(go);
        }

        public void Dispose() => Remove();
    }
}
