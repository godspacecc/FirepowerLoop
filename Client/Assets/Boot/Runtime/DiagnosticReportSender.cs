using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using SharedBoot;

namespace Boot
{
    /// <summary>诊断记录上传的当前状态。</summary>
    public enum DiagnosticUploadStatus
    {
        /// <summary>配置有效，可以发送诊断记录。</summary>
        Ready,
        /// <summary>正在读取配置或整理待发送记录。</summary>
        Loading,
        /// <summary>正在向服务器发送诊断记录。</summary>
        Sending,
        /// <summary>所有待发送记录均已发送并确认。</summary>
        Completed,
        /// <summary>当前没有待发送记录。</summary>
        Empty,
        /// <summary>诊断地址或配置无效。</summary>
        ConfigurationInvalid,
        /// <summary>无法连接到诊断服务器。</summary>
        ConnectionFailed,
        /// <summary>等待诊断服务器响应超时。</summary>
        TimedOut,
        /// <summary>诊断服务器返回失败状态。</summary>
        HttpFailed,
        /// <summary>读取或保存待发送记录失败。</summary>
        StorageFailed,
        /// <summary>发送任务已取消。</summary>
        Cancelled
    }

    /// <summary>
    /// 收集启动和游戏运行期间的程序错误统计，并按配置发送到诊断服务器。
    /// 日志线程只暂存有限的错误信息；不发送完整日志，也不依赖界面。
    /// </summary>
    public static class DiagnosticReportSender
    {
        /// <summary>最多暂存的运行错误数量。</summary>
        private const int MaxSnapshots = 256;
        /// <summary>等待主线程写入诊断队列的运行错误。</summary>
        private static readonly ConcurrentQueue<RuntimeSnapshot> snapshots = new ConcurrentQueue<RuntimeSnapshot>();
        /// <summary>本地诊断队列；首次使用时创建。</summary>
        private static DiagnosticReportStore store;
        /// <summary>等待处理的错误数量。</summary>
        private static int snapshotCount;
        /// <summary>启动流程是否负责定时处理并发送诊断记录。</summary>
        private static bool bootOwned;
        /// <summary>游戏是否已注册；启动流程结束后据此接管发送。</summary>
        private static bool gameCandidate;
        /// <summary>游戏是否负责定时处理并发送诊断记录。</summary>
        private static bool gameOwned;
        /// <summary>是否正在发送诊断记录。</summary>
        private static bool sending;
        /// <summary>诊断配置是否已读取。</summary>
        private static bool configLoaded;
        /// <summary>解析出的诊断服务器地址。</summary>
        private static string reportUrl;
        /// <summary>本次运行读取的诊断配置；读取完成前不能刷新服务器地址。</summary>
        private static string configJson;
        /// <summary>配置文件中的默认联机地址；没有已保存地址时使用。</summary>
        private static string defaultGameGateEndpoint;
        /// <summary>允许自动重试发送的最早时间。</summary>
        private static DateTime nextAttemptUtc;
        /// <summary>连续发送失败次数，用于计算重试间隔。</summary>
        private static int failures;
        /// <summary>地址或负责流程变化时递增，防止旧请求更新新状态。</summary>
        private static int lease;
        /// <summary>当前正在发送的网络请求。</summary>
        private static UnityWebRequest activeRequest;

        /// <summary>是否正在发送待上传记录。</summary>
        public static bool IsUploading => sending;
        /// <summary>当前诊断发送状态。</summary>
        public static DiagnosticUploadStatus Status { get; private set; }
        /// <summary>最近一次请求开始的 UTC 时间；尚未发送时为初始值。</summary>
        public static DateTime LastAttemptUtc { get; private set; }
        /// <summary>最近一次请求收到的状态码；为零表示没有收到响应。</summary>
        public static long LastResponseCode { get; private set; }
        /// <summary>当前诊断服务器地址；配置无效时为空。</summary>
        public static string ReportUrl => reportUrl;
        /// <summary>下一次自动发送的最早时间。</summary>
        public static DateTime NextAttemptUtc => nextAttemptUtc;
        /// <summary>状态或请求结果更新时递增，供界面判断是否需要刷新。</summary>
        public static int StatusRevision { get; private set; }

        /// <summary>更新发送状态，并让界面能发现变化。</summary>
        private static void SetStatus(DiagnosticUploadStatus value)
        {
            Status = value;
            StatusRevision++;
        }

        /// <summary>从线程日志回调暂存、等待写入队列的错误信息。</summary>
        private struct RuntimeSnapshot
        {
            /// <summary>错误类型。</summary>
            public string Kind;
            /// <summary>发生错误时的代码位置记录。</summary>
            public string Stack;
            /// <summary>错误发生时间（UTC）。</summary>
            public DateTime Utc;
        }

        /// <summary>获取本地诊断队列；首次使用时在设备数据目录中创建。</summary>
        private static DiagnosticReportStore Store => store ?? (store = new DiagnosticReportStore(
            Path.Combine(Application.persistentDataPath, "Diagnostics", "queue.json")));

#if UNITY_INCLUDE_TESTS
        /// <summary>供测试确认当前由启动流程还是游戏驱动。</summary>
        public static string ActiveDriverForTests => bootOwned ? "Boot" : gameOwned ? "Game" : "None";

        /// <summary>测试时改用指定队列，避免读取设备数据或发送网络请求。</summary>
        public static void UseStoreForTests(DiagnosticReportStore isolatedStore)
        {
            CancelInFlight();
            store = isolatedStore;
            bootOwned = gameCandidate = gameOwned = sending = false;
            configLoaded = isolatedStore != null;
            reportUrl = null;
            configJson = null;
            defaultGameGateEndpoint = null;
            nextAttemptUtc = DateTime.MinValue;
            failures = 0;
            LastAttemptUtc = DateTime.MinValue;
            LastResponseCode = 0;
            SetStatus(DiagnosticUploadStatus.Ready);
            lease++;
            while (snapshots.TryDequeue(out _)) { }
            Interlocked.Exchange(ref snapshotCount, 0);
        }
#endif

        /// <summary>当前待发送的统计组数。</summary>
        public static int PendingGroups => Store.PendingGroups;

        /// <summary>立即发送待上传记录，不等待自动重试；无记录、配置未就绪或已有请求时不重复发送。</summary>
        /// <returns>是否已开始发送；未开始时可查看 <see cref="Status"/>。</returns>
        public static bool RequestUpload()
        {
            if (sending) return false;
            DrainSnapshots(MaxSnapshots);
            if (Store.PendingGroups == 0) { SetStatus(DiagnosticUploadStatus.Empty); return false; }
            if (!configLoaded) { SetStatus(DiagnosticUploadStatus.Loading); return false; }
            if (string.IsNullOrEmpty(reportUrl)) { SetStatus(DiagnosticUploadStatus.ConfigurationInvalid); return false; }
            nextAttemptUtc = DateTime.MinValue;
            SendAsync().Forget();
            return true;
        }

        /// <summary>由启动流程接管自动发送并读取诊断配置；主场景未就绪时仍可手动重试。</summary>
        public static void BeginBoot()
        {
            bootOwned = true;
            gameOwned = false;
            lease++;
            LoadConfigAsync().Forget();
        }

        /// <summary>游戏开始运行时调用；启动阶段已结束后，游戏立即接管自动发送。</summary>
        public static void RegisterGame()
        {
            gameCandidate = true;
            if (!bootOwned) { gameOwned = true; lease++; LoadConfigAsync().Forget(); }
        }

        /// <summary>主场景就绪后结束启动阶段，并将发送任务交给已注册的游戏。</summary>
        public static void MainReady()
        {
            if (!bootOwned) return;
            bootOwned = false;
            gameOwned = gameCandidate;
            lease++;
            CancelInFlight();
        }

        /// <summary>结束启动阶段；若游戏已注册则由游戏接管发送。</summary>
        public static void EndBoot()
        {
            if (!bootOwned) return;
            bootOwned = false;
            gameOwned = gameCandidate;
            lease++;
            CancelInFlight();
        }

        /// <summary>游戏结束时调用；若游戏正在负责发送，则取消当前请求。</summary>
        public static void UnregisterGame()
        {
            gameCandidate = false;
            if (gameOwned) { gameOwned = false; lease++; CancelInFlight(); }
        }

        /// <summary>将启动错误码和阶段加入待发送统计，不保存错误详情。</summary>
        public static void RecordBoot(BootFailure failure)
        {
            if (failure == null) return;
            try
            {
                string code = failure.Code.ToString();
                string stage = failure.Stage.ToString();
                Store.TryAdd("Boot", "BootFailure", DiagnosticReportStore.Fingerprint("Boot", "BootFailure", code + "/" + stage),
                    Application.version, Application.platform.ToString(), code, stage);
            }
            catch { }
        }

        /// <summary>
        /// 只收集错误、异常和断言失败，在日志线程暂存代码位置记录供主线程写入。
        /// 该回调不访问 Unity、磁盘或网络。
        /// </summary>
        public static void CaptureRuntime(string stack, LogType type)
        {
            string kind = type switch
            {
                LogType.Error => "Error", LogType.Exception => "Exception", LogType.Assert => "Assert", _ => null
            };
            if (kind == null || Interlocked.Increment(ref snapshotCount) > MaxSnapshots)
            {
                Interlocked.Decrement(ref snapshotCount);
                return;
            }
            snapshots.Enqueue(new RuntimeSnapshot { Kind = kind, Stack = stack == null ? "" : stack.Substring(0, Math.Min(stack.Length, 4096)), Utc = DateTime.UtcNow });
        }

        /// <summary>由启动流程定期调用，处理错误并尝试自动发送。</summary>
        public static void TickBoot() { if (bootOwned) Tick(); }
        /// <summary>由游戏定期调用，处理错误并尝试自动发送。</summary>
        public static void TickGame() { if (gameOwned) Tick(); }

        /// <summary>写入暂存的运行错误，并在到达重试时间时开始发送。</summary>
        private static void Tick()
        {
            DrainSnapshots(32);
            if (configLoaded && !sending && !string.IsNullOrEmpty(reportUrl) && DateTime.UtcNow >= nextAttemptUtc && Store.PendingGroups > 0)
                SendAsync().Forget();
        }

        /// <summary>在主线程把暂存错误写入队列；手动发送前也会处理尚未写入的错误。</summary>
        private static void DrainSnapshots(int maximum)
        {
            for (int i = 0; i < maximum && snapshots.TryDequeue(out RuntimeSnapshot snapshot); i++)
            {
                Interlocked.Decrement(ref snapshotCount);
                try
                {
                    Store.TryAdd("Runtime", snapshot.Kind,
                        DiagnosticReportStore.Fingerprint("Runtime", snapshot.Kind, snapshot.Stack),
                        Application.version, Application.platform.ToString(), utc: snapshot.Utc);
                }
                catch { }
            }
        }

        /// <summary>清空待发送记录；清理成功后取消请求并丢弃尚未写入队列的错误。</summary>
        public static bool Clear()
        {
            bool cleared = Store.Clear();
            if (cleared)
            {
                lease++; CancelInFlight();
                while (snapshots.TryDequeue(out _)) Interlocked.Decrement(ref snapshotCount);
                SetStatus(DiagnosticUploadStatus.Empty);
            }
            return cleared;
        }

        /// <summary>取消当前网络请求；有任务正在发送时将状态标记为已取消。</summary>
        private static void CancelInFlight()
        {
            if (sending) SetStatus(DiagnosticUploadStatus.Cancelled);
            try { activeRequest?.Abort(); } catch { }
        }

        /// <summary>重新读取已保存的联机地址并更新诊断服务器地址；保留待发送记录。</summary>
        public static void RefreshGameGateEndpoint()
        {
            if (configJson == null) return;
            UseGameGateEndpoint(ReadGameGateEndpoint(Application.persistentDataPath, defaultGameGateEndpoint));
        }

        /// <summary>根据当前配置刷新诊断服务器地址；地址变化时保留记录并取消旧请求。</summary>
        public static void UseGameGateEndpoint(string endpoint)
        {
            if (configJson == null) return;
            string nextUrl = ResolveReportUrl(configJson, endpoint);
            if (nextUrl == reportUrl)
            {
                // 地址无效且仍为空时，也要结束配置读取并标记配置错误。
                if (string.IsNullOrEmpty(nextUrl)) SetStatus(DiagnosticUploadStatus.ConfigurationInvalid);
                return;
            }
            reportUrl = nextUrl;
            lease++;
            CancelInFlight();
            failures = 0;
            nextAttemptUtc = DateTime.MinValue;
            LastResponseCode = 0;
            SetStatus(string.IsNullOrEmpty(reportUrl) ? DiagnosticUploadStatus.ConfigurationInvalid : DiagnosticUploadStatus.Ready);
        }

        /// <summary>读取已保存的联机地址；文件缺失时使用默认地址，内容无效时不设置地址。</summary>
        private static string ReadGameGateEndpoint(string persistentRoot, string fallback)
        {
            try
            {
                string path = Path.Combine(persistentRoot, "Online", "network-endpoint.json");
                if (!File.Exists(path)) return fallback;
                var saved = JsonUtility.FromJson<GameGateConfig>(File.ReadAllText(path));
                return saved != null && saved.version == 1 ? saved.gameGateEndpoint : null;
            }
            catch { return null; }
        }

        /// <summary>检查诊断模式和服务器地址，只接受该模式允许的网络范围。</summary>
        private static string ResolveReportUrl(string json, string endpoint)
        {
            try
            {
                var config = JsonUtility.FromJson<DiagnosticConfig>(json);
                if (config == null) return null;
                if (config.mode == "LocalGameServer")
                {
                    if (string.IsNullOrWhiteSpace(endpoint) || endpoint != endpoint.Trim() ||
                        !Uri.TryCreate("tcp://" + endpoint, UriKind.Absolute, out Uri gate) ||
                        gate.Port < 1 || gate.Port > 65535 || gate.AbsolutePath != "/" ||
                        gate.UserInfo.Length != 0 || gate.Query.Length != 0 || gate.Fragment.Length != 0 ||
                        !IPAddress.TryParse(gate.Host, out IPAddress ip) || ip.AddressFamily != AddressFamily.InterNetwork)
                        return null;
                    byte[] bytes = ip.GetAddressBytes();
                    bool local = bytes[0] == 10 || bytes[0] == 127 ||
                        (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                        (bytes[0] == 192 && bytes[1] == 168);
                    return local ? "http://" + ip + ":31012/diagnostics/errors" : null;
                }
                if (!string.IsNullOrEmpty(config.mode) && config.mode != "Fixed") return null;
                if (!Uri.TryCreate(config.reportUrl, UriKind.Absolute, out Uri uri) ||
                    (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                    (uri.Scheme != Uri.UriSchemeHttps && !uri.IsLoopback)) return null;
                return uri.AbsoluteUri;
            }
            catch { return null; }
        }

        /// <summary>读取诊断地址配置；局域网模式还会读取默认联机地址。</summary>
        private static async UniTaskVoid LoadConfigAsync()
        {
            if (configLoaded) return;
            SetStatus(DiagnosticUploadStatus.Loading);
            try
            {
                string json = await ReadStreamingTextAsync("diagnosticConfig.json");
                var config = JsonUtility.FromJson<DiagnosticConfig>(json);
                if (config?.mode == "LocalGameServer")
                {
                    try
                    {
                        string networkJson = await ReadStreamingTextAsync("networkConfig.json");
                        defaultGameGateEndpoint = JsonUtility.FromJson<GameGateConfig>(networkJson)?.gameGateEndpoint;
                    }
                    catch (FileNotFoundException) { defaultGameGateEndpoint = "127.0.0.1:31011"; }
                }
                configJson = json;
                RefreshGameGateEndpoint();
            }
            catch { SetStatus(DiagnosticUploadStatus.ConfigurationInvalid); }
            finally { configLoaded = true; }
        }

        /// <summary>读取随应用发布的文本配置；需要请求读取的平台使用 UnityWebRequest。</summary>
        private static async UniTask<string> ReadStreamingTextAsync(string fileName)
        {
            string path = Path.Combine(Application.streamingAssetsPath, fileName);
            if (!path.Contains("://")) return File.ReadAllText(path);
            using (var request = UnityWebRequest.Get(path))
            {
                request.timeout = 5;
                await request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) throw new IOException("StreamingAssets read failed");
                return request.downloadHandler.text;
            }
        }

        /// <summary>分批发送待上报记录；成功后继续下一批，失败时保留记录并安排重试。</summary>
        private static async UniTaskVoid SendAsync()
        {
            if (sending) return;
            sending = true;
            int expectedLease = lease;
            int expectedGeneration = Store.Generation;
            SetStatus(DiagnosticUploadStatus.Sending);
            bool success = false;
            DiagnosticUploadStatus result = DiagnosticUploadStatus.StorageFailed;
            try
            {
                // 每批最多 20 组；成功后再发下一批，失败时保留本批供下次重试。
                while (expectedLease == lease && expectedGeneration == Store.Generation)
                {
                    DiagnosticBatch batch = Store.GetOrCreateBatch();
                    if (batch == null)
                    {
                        success = Store.PendingGroups == 0;
                        result = success ? DiagnosticUploadStatus.Completed : DiagnosticUploadStatus.StorageFailed;
                        break;
                    }
                    byte[] body = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(batch));
                    using (var request = BootDiagnosticUpload.Create(reportUrl, body))
                    {
                        activeRequest = request;
                        LastAttemptUtc = DateTime.UtcNow;
                        LastResponseCode = 0;
                        StatusRevision++;
                        // 请求失败时仍读取状态码，以区分服务器错误和网络连接问题。
                        try { await request.SendWebRequest(); } catch { }
                        if (expectedLease != lease || expectedGeneration != Store.Generation) break;
                        LastResponseCode = request.responseCode;
                        if (request.result != UnityWebRequest.Result.Success || request.responseCode != 200)
                        {
                            result = request.responseCode > 0 ? DiagnosticUploadStatus.HttpFailed :
                                (request.error?.IndexOf("tim", StringComparison.OrdinalIgnoreCase) >= 0
                                    ? DiagnosticUploadStatus.TimedOut : DiagnosticUploadStatus.ConnectionFailed);
                            break;
                        }
                    }
                    activeRequest = null;
                    if (!Store.Confirm(batch.batchId, expectedGeneration))
                    {
                        result = DiagnosticUploadStatus.StorageFailed;
                        break;
                    }
                }
            }
            catch { }
            finally
            {
                activeRequest = null;
                // 地址或负责发送的流程已变化时，不再更新旧请求的状态和重试时间。
                if (expectedLease == lease)
                {
                    if (success) { failures = 0; nextAttemptUtc = DateTime.UtcNow; }
                    else
                    {
                        failures = Math.Min(failures + 1, 6);
                        nextAttemptUtc = DateTime.UtcNow.AddSeconds(Math.Min(1800, 30 * (1 << (failures - 1))));
                    }
                    SetStatus(result);
                }
                sending = false;
                StatusRevision++;
            }
        }

        /// <summary>包内的诊断发送配置。</summary>
        [Serializable]
        private sealed class DiagnosticConfig
        {
            /// <summary>发送模式。</summary>
            public string mode;
            /// <summary>固定模式使用的诊断服务器地址。</summary>
            public string reportUrl;
        }

        /// <summary>包内的联机地址配置。</summary>
        [Serializable]
        private sealed class GameGateConfig
        {
            /// <summary>配置格式版本。</summary>
            public int version;
            /// <summary>联机服务器地址。</summary>
            public string gameGateEndpoint;
        }
    }
}
