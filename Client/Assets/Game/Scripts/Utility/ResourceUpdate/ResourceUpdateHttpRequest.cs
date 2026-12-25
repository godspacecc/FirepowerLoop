using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.Networking;

namespace Game
{
    /// <summary>将资源更新请求的失败转换为可写入本地日志的诊断信息。</summary>
    internal static class ResourceUpdateHttpRequest
    {
        public static async UniTask<string> SendAsync(UnityWebRequest request, CancellationToken cancellationToken)
        {
            try
            {
                await request.SendWebRequest().WithCancellation(cancellationToken);
            }
            catch (UnityWebRequestException)
            {
                // 请求对象仍保留结果。异常消息可能含完整响应正文。
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (request.result == UnityWebRequest.Result.Success)
                return null;

            string result = request.responseCode > 0
                ? $"HTTP {request.responseCode} ({request.result})"
                : request.result.ToString();
            string reason = request.error;
            if (reason == "Request timeout" || reason == "Cannot connect to destination host" ||
                reason == "Cannot resolve destination host")
            {
                result += $" ({reason})";
            }

            return $"{GetLogAddress(request.url)}，{result}";
        }

        /// <summary>日志地址只保留协议、主机、端口和路径。</summary>
        public static string GetLogAddress(string url)
        {
            return Uri.TryCreate(url, UriKind.Absolute, out var uri)
                ? uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped)
                : "无有效请求地址";
        }
    }
}
