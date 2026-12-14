using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>管理幸存者金币拾取飞行、到账文字和轻跳表现，不修改真实金币。</summary>
    internal sealed class SurvivorGoldFlightPresenter
    {
        /// <summary>同时显示的飞行金币上限。</summary>
        private const int GoldFlightLimit = 16;
        /// <summary>金币飞行和到账轻跳的持续时间。</summary>
        private const float GoldFlightSeconds = .55f, GoldPulseSeconds = .3f;
        /// <summary>金币表现使用的 HUD 视图。</summary>
        private readonly SurvivorHudUI ui;
        /// <summary>金币权威数据所属模型。</summary>
        private readonly SurvivorModel model;
        /// <summary>尚未飞抵余额文字的表现增量。</summary>
        private readonly List<GoldFlight> goldFlights = new(GoldFlightLimit);
        /// <summary>当前数字轻跳的经过时间。</summary>
        private float goldPulseAge = GoldPulseSeconds;
        /// <summary>原始文字尺寸，用于还原轻跳缩放。</summary>
        private readonly Vector3 goldTextScale;
        /// <summary>上次显示的权威金币数，用于识别新局重置。</summary>
        private long lastAuthoritativeGold;

        /// <summary>绑定金币显示和权威金币数据。</summary>
        public SurvivorGoldFlightPresenter(SurvivorHudUI ui, SurvivorModel model)
        {
            this.ui = ui;
            this.model = model;
            goldTextScale = ui.ScoreText.transform.localScale;
        }

        /// <summary>接收成功保存后的拾取通知；镜头外拾取从最近可见边缘飞入。</summary>
        public bool TryPlayGoldPickup(long amount, Vector2 screenPosition)
        {
            if (amount <= 0 || float.IsNaN(screenPosition.x) || float.IsNaN(screenPosition.y) ||
                float.IsInfinity(screenPosition.x) || float.IsInfinity(screenPosition.y)) return false;

            var rect = (RectTransform)ui.GoldFlightList.transform;
            var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPosition, camera, out var start)) return false;
            start.x = Mathf.Clamp(start.x, rect.rect.xMin + 24, rect.rect.xMax - 24);
            start.y = Mathf.Clamp(start.y, rect.rect.yMin + 24, rect.rect.yMax - 24);
            if (goldFlights.Count == GoldFlightLimit)
            {
                var last = goldFlights[goldFlights.Count - 1];
                if (last.Amount > long.MaxValue - amount) return false;
                last.Amount += amount;
            }
            else goldFlights.Add(new GoldFlight { Start = start, Amount = amount });

            RefreshGoldFlights();
            RefreshGoldNumber();
            return true;
        }

        /// <summary>推进金币飞行和到账轻跳；由 HUD 可见期回调按未缩放时间调用。</summary>
        public void Advance(float seconds)
        {
            if (goldFlights.Count == 0 && goldPulseAge >= GoldPulseSeconds) return;

            seconds = Mathf.Max(0, seconds);
            float arrivedAge = float.PositiveInfinity;
            for (int i = goldFlights.Count - 1; i >= 0; i--)
            {
                var flight = goldFlights[i];
                flight.Age += seconds;
                if (flight.Age >= GoldFlightSeconds)
                {
                    arrivedAge = Mathf.Min(arrivedAge, flight.Age - GoldFlightSeconds);
                    goldFlights.RemoveAt(i);
                }
            }

            goldPulseAge = float.IsPositiveInfinity(arrivedAge) ? goldPulseAge + seconds : arrivedAge;
            RefreshGoldFlights();
            RefreshGoldNumber();
            ui.ScoreText.transform.localScale = goldTextScale *
                (1 + .22f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(goldPulseAge / GoldPulseSeconds)));
        }

        /// <summary>列表复用元素时重设飞行位置、旋转、缩放和透明度。</summary>
        public void RefreshGoldFlight(Transform transform, int index)
        {
            var box = transform.GetComponent<ArcadeScoreFlightBoxUI>();
            var flight = goldFlights[index];
            var target = ui.ScoreText.rectTransform;
            var end = (Vector2)ui.GoldFlightList.transform.InverseTransformPoint(target.TransformPoint(target.rect.center));
            float t = Mathf.Clamp01(flight.Age / GoldFlightSeconds);
            var point = Vector2.Lerp(flight.Start, end, t * t * (3 - 2 * t));
            point.y += Mathf.Sin(Mathf.PI * t) * Mathf.Min(90, Vector2.Distance(flight.Start, end) * .2f);
            box.Motion.anchoredPosition = point;
            box.Motion.localRotation = Quaternion.Euler(0, 0, -20 + 200 * t);
            float size = Mathf.Lerp(1.15f, .45f, t * t);
            box.Motion.localScale = new Vector3(size * (.8f + .2f * Mathf.Abs(Mathf.Cos(t * Mathf.PI * 2))), size, 1);
            box.Opacity.alpha = 1 - Mathf.Clamp01((t - .9f) * 10);
        }

        /// <summary>暂扣飞行中的显示增量；真实余额保持来自模型。</summary>
        public void RefreshGoldNumber()
        {
            long gold = model.CollectedGold;
            if (gold < lastAuthoritativeGold) ClearGoldPickupFeedback();
            lastAuthoritativeGold = gold;
            foreach (var flight in goldFlights) gold -= System.Math.Min(gold, flight.Amount);
            ui.ScoreText.text = Texts.SurvivorHudScore(gold.ToString("N0"));
        }

        /// <summary>隐藏、卸载或地图结束时清空动画，不重播历史拾取。</summary>
        public void ClearGoldPickupFeedback()
        {
            goldFlights.Clear();
            goldPulseAge = GoldPulseSeconds;
            lastAuthoritativeGold = 0;
            if (ui == null) return;
            ui.GoldFlightList.ClearCells();
            ui.ScoreText.transform.localScale = goldTextScale;
        }

        /// <summary>保存单次拾取飞行的起点、增量与表现进度。</summary>
        private sealed class GoldFlight
        {
            /// <summary>飞行起点。</summary>
            public Vector2 Start;
            /// <summary>本次飞行显示的金币增量。</summary>
            public long Amount;
            /// <summary>飞行经过时间。</summary>
            public float Age;
        }

        /// <summary>刷新列表数量并复用现有飞行元素。</summary>
        private void RefreshGoldFlights()
        {
            ui.GoldFlightList.totalCount = goldFlights.Count;
            ui.GoldFlightList.RefreshCells();
        }
    }
}
