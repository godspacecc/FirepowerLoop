using System.Collections.Generic;
using Boot;
using QFramework;
using UnityEngine;
using YooAsset;

namespace Game
{
    /// <summary>主场景打开后，准备游戏、显示首页，并在退出时收尾。</summary>
    public class GameStart : MonoBehaviour
    {
        // 记下这次启动的游戏架构，退出时就用这一份。
        private IArchitecture architecture;

        private void Awake()
        {
            try
            {
                BootHost.ReportMainStage(BootMainStartupStage.InitializingGame);
                architecture = Game.Interface;
                Application.wantsToQuit += OnWantsToQuit;
            }
            catch (System.Exception exception)
            {
                ReportMainStartupFailure("准备游戏系统时出错。", exception);
            }
        }

        private void Start()
        {
            try
            {
                var package = YooAssets.TryGetPackage("DefaultPackage");
                if (package == null)
                {
                    ReportMainStartupFailure("找不到默认资源包（DefaultPackage）。");
                    return;
                }

                if (!BootHost.TryGetResourceInfo(out var startupInfo))
                {
                    ReportMainStartupFailure("没有收到启动页传来的资源信息。");
                    return;
                }

                ResourceLoader.Use(new YooAssetResourceLoader(package));
                LocalizationLanguages.ResetCache();
                architecture.GetUtility<LocalizationUtility>().InitializeConfiguredTables();
                architecture.GetSystem<ResourceUpdateSystem>()
                    .InitializeStartupInfo(startupInfo);
                MissingCharCollector.Init();
                BootHost.ReportMainStage(BootMainStartupStage.LoadingGameConfig);
                if (!DataLoader.Init())
                {
                    ReportMainStartupFailure("游戏配置读取失败，具体原因见配置加载日志。");
                    return;
                }

                architecture.GetSystem<SettingsSystem>().LoadAndApply();
                MobileRenderScaleRuntime.ApplyForCurrentPlatform();
                BootHost.ReportMainStage(BootMainStartupStage.PreparingStartUI);
                UIHelper.ShowUI<TestCmdButtonUICtrl>();
                UIHelper.ShowUI<FloatUICtrl>();
                var startCtrl = UIHelper.ShowUI<StartUICtrl>();
                if (!startCtrl.IsShow())
                {
                    ReportMainStartupFailure("游戏首页没有显示出来。");
                    return;
                }

                if (!BootHost.ReportReady())
                {
                    Log.Warning("[GameStart] 首页已显示，但 Boot 没有接收就绪通知。");
                }
            }
            catch (System.Exception exception)
            {
                ReportMainStartupFailure("启动游戏时出错。", exception);
            }
        }

        private void Update()
        {
            LifeCycle.Update();
        }

        private void FixedUpdate()
        {
            LifeCycle.FixedUpdate();
        }

        private void LateUpdate()
        {
            LifeCycle.LateUpdate();
        }

        /// <summary>确认退出后，先关闭游戏系统，再清掉剩下的回调。</summary>
        private void OnApplicationQuit()
        {
            Application.wantsToQuit -= OnWantsToQuit;
            try { architecture?.Deinit(); }
            catch (System.Exception exception) { Log.Error("[GameStart] 退出清理失败：" + exception); }
            finally { LifeCycle.Quit(); }
        }

        /// <summary>关窗口前先让幸存者系统保存本局，保存失败就留在游戏里。</summary>
        private bool OnWantsToQuit() => architecture.GetSystem<SurvivorSystem>().TryFinishForApplicationQuit();

        private void OnDestroy() => Application.wantsToQuit -= OnWantsToQuit;

        private void OnApplicationPause(bool pauseStatus)
        {
            LifeCycle.ApplicationPause(pauseStatus);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            LifeCycle.ApplicationFocus(hasFocus);
        }

        /// <summary>启动失败就停掉帧更新，并把原因告诉启动页。</summary>
        private void ReportMainStartupFailure(string message, System.Exception exception = null)
        {
            enabled = false;
            var fields = new Dictionary<string, string> { ["reason"] = message };
            if (exception == null)
            {
                Log.Error($"[GameStart] 启动失败：{message}");
            }
            else
            {
                Log.Error($"[GameStart] 启动失败：{message}\n{exception}");
                fields["exceptionType"] = exception.GetType().FullName;
                fields["hResult"] = exception.HResult.ToString();
            }

            BootHost.ReportFailure(fields);
        }
    }
}
