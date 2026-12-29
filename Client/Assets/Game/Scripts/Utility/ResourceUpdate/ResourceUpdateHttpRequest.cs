using System;
using UnityEngine.Networking;

namespace Game
{
    /// <summary>将资源更新请求的失败转换为可写入本地日志的诊断信息。</summary>
    internal static class ResourceUpdateHttpRequest
    {
        /// <summary>仅将请求结果明确为失败的等待异常转换成诊断。</summary>
        public static bool IsFailed(UnityWebRequest request)
        {
            return request.result == UnityWebRequest.Result.ConnectionError ||
                   request.result == UnityWebRequest.Result.ProtocolError ||
                   request.result == UnityWebRequest.Result.DataProcessingError;
        }

        /// <summary>从请求错误获取状态类别，避免记录响应正文。</summary>
        public static string FormatFailure(UnityWebRequest request, string url, string endpoint)
        {
            string result = request.result.ToString();
            string reason = request.error;
            if (!string.IsNullOrEmpty(reason) && reason.StartsWith("HTTP/"))
            {
                int separator = reason.IndexOf(' ');
                if (separator >= 0 && reason.Length >= separator + 4 &&
                    int.TryParse(reason.Substring(separator + 1, 3), out int code) && code >= 100 && code <= 599)
                {
                    result = $"HTTP {code} ({result})";
                }
            }
            else if (reason == "Request timeout" || reason == "Cannot connect to destination host" ||
                reason == "Cannot resolve destination host")
            {
                result += $" ({reason})";
            }

            return $"{GetLogAddress(url, endpoint)}，{result}";
        }

        /// <summary>常见 HTTP 地址保留主机和路径；无法可靠提取时只记录接口路径。</summary>
        public static string GetLogAddress(string url, string endpoint)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || url.IndexOf('\\') >= 0)
                return endpoint;

            int prefix = url.StartsWith("http://") ? 7 : url.StartsWith("https://") ? 8 : 0;
            if (prefix == 0)
                return endpoint;

            int query = url.IndexOf('?');
            int fragment = url.IndexOf('#');
            int end = url.Length;
            if (query >= 0 && query < end) end = query;
            if (fragment >= 0 && fragment < end) end = fragment;
            if (end <= prefix)
                return endpoint;

            string address = url.Substring(0, end);
            string remainder = address.Substring(prefix);
            int path = remainder.IndexOf('/');
            if (path <= 0 || remainder.Substring(0, path).IndexOf('@') >= 0)
                return endpoint;

            return address;
        }
    }
}
