using System;
using Game.Network;
using UnityEngine;

namespace Game
{
    /// <summary>应用当前是否暂停。</summary>
    internal enum PauseState
    {
        /// <summary>应用当前处于暂停状态。</summary>
        Paused,
        /// <summary>应用当前没有暂停。</summary>
        Unpaused
    }

    internal interface IOnlineHeartbeatLifecycle
    {
        void UpdateHeartbeat();
        void NotifyApplicationResumed();
        void StopHeartbeatForNetworkLifecycle();
    }

    internal interface IOnlineApplicationLifecycleSource : IDisposable
    {
        event Action<bool> FocusChanged;
        event Action<PauseState> PauseStateChanged;
    }

    /// <summary>联机账号连接管理，负责应用暂停或恢复时维护连接。</summary>
    public sealed class OnlineAccountLifecycleController : IDisposable
    {
        private readonly IOnlineApplicationLifecycleSource applicationLifecycle;
        private INetworkRuntime runtime;
        private IOnlineHeartbeatLifecycle heartbeatLifecycle;
        private bool registered;
        private bool backgrounded;
        /// <summary>记录应用窗口是否有焦点；只有窗口和应用都恢复后才继续发送心跳。</summary>
        private bool hasFocus = true;
        /// <summary>记录系统报告的应用暂停状态，即使窗口仍有焦点也会单独处理。</summary>
        private bool isPaused;
        private bool disposed;

        public OnlineAccountLifecycleController()
            : this(new UnityOnlineApplicationLifecycleSource())
        {
        }

        internal OnlineAccountLifecycleController(IOnlineApplicationLifecycleSource applicationLifecycle)
        {
            this.applicationLifecycle = applicationLifecycle ?? throw new ArgumentNullException(nameof(applicationLifecycle));
        }

        internal void Initialize(INetworkRuntime networkRuntime, IOnlineHeartbeatLifecycle heartbeatLifecycle)
        {
            if (networkRuntime == null)
            {
                throw new ArgumentNullException(nameof(networkRuntime));
            }
            if (heartbeatLifecycle == null)
            {
                throw new ArgumentNullException(nameof(heartbeatLifecycle));
            }

            Unbind();
            disposed = false;
            runtime = networkRuntime;
            this.heartbeatLifecycle = heartbeatLifecycle;
            applicationLifecycle.FocusChanged += OnFocusChanged;
            applicationLifecycle.PauseStateChanged += OnPauseStateChanged;
            LifeCycle.RegisterUpdate(Update);
            registered = true;
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            try
            {
                Unbind();
            }
            finally
            {
                applicationLifecycle.Dispose();
            }
        }

        private void Unbind()
        {
            if (registered)
            {
                LifeCycle.UnregisterUpdate(Update);
                registered = false;
            }

            applicationLifecycle.FocusChanged -= OnFocusChanged;
            applicationLifecycle.PauseStateChanged -= OnPauseStateChanged;
            var heartbeat = heartbeatLifecycle;
            runtime = null;
            heartbeatLifecycle = null;
            backgrounded = false;
            hasFocus = true;
            isPaused = false;
            heartbeat?.StopHeartbeatForNetworkLifecycle();
        }

        private void Update()
        {
            runtime?.Update();
            heartbeatLifecycle?.UpdateHeartbeat();
        }

        private void OnFocusChanged(bool focused)
        {
            hasFocus = focused;
            if (!focused)
            {
                backgrounded = true;
                return;
            }

            ResumeIfNeeded();
        }

        private void OnPauseStateChanged(PauseState state)
        {
            isPaused = state == PauseState.Paused;
            if (state == PauseState.Paused)
            {
                backgrounded = true;
                return;
            }

            ResumeIfNeeded();
        }

        private void ResumeIfNeeded()
        {
            if (!backgrounded || !hasFocus || isPaused)
            {
                return;
            }

            backgrounded = false;
            heartbeatLifecycle?.NotifyApplicationResumed();
        }

        /// <summary>向联机账号流程转发 Unity 的窗口焦点和应用暂停状态。</summary>
        private sealed class UnityOnlineApplicationLifecycleSource : IOnlineApplicationLifecycleSource
        {
            public event Action<bool> FocusChanged;
            public event Action<PauseState> PauseStateChanged;

            public UnityOnlineApplicationLifecycleSource()
            {
                Application.focusChanged += OnFocusChanged;
                LifeCycle.RegisterApplicationPause(OnApplicationPause);
            }

            public void Dispose()
            {
                Application.focusChanged -= OnFocusChanged;
                LifeCycle.UnregisterApplicationPause(OnApplicationPause);
            }

            private void OnFocusChanged(bool focused)
            {
                FocusChanged?.Invoke(focused);
            }

            private void OnApplicationPause(bool paused)
            {
                PauseStateChanged?.Invoke(paused ? PauseState.Paused : PauseState.Unpaused);
            }
        }
    }
}
