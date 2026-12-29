using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.Networking;

namespace Game
{
    /// <summary>
    /// 通过 UnityWebRequest 从公告服务器读取资源更新公告。
    /// </summary>
    public sealed class UnityWebRequestResourceUpdateNoticeClient :
        IResourceUpdateNoticeClient,
        ICancellableResourceUpdateNoticeClient
    {
        public async UniTask<ResourceUpdateNoticeResult> FetchAsync(ResourceUpdateNoticeRequest request)
        {
            return await FetchAsync(request, CancellationToken.None);
        }

        public async UniTask<ResourceUpdateNoticeResult> FetchAsync(
            ResourceUpdateNoticeRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(request.ResourceServer) ||
                string.IsNullOrWhiteSpace(request.Version))
            {
                return ResourceUpdateNoticeResult.NoNotice;
            }

            if (!Uri.TryCreate(request.ResourceServer, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                return ResourceUpdateNoticeResult.Fail("公告请求失败：http resource server url is invalid");
            }

            var url = $"{request.ResourceServer.TrimEnd('/')}/resource-update-notices.json?t={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
            using (var webRequest = UnityWebRequest.Get(url))
            {
                webRequest.timeout = Math.Max(1, request.TimeoutSeconds);
                var operation = webRequest.SendWebRequest();
                try
                {
                    await operation.WithCancellation(cancellationToken);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception) when (ResourceUpdateHttpRequest.IsFailed(webRequest)) { }

                cancellationToken.ThrowIfCancellationRequested();
                if (webRequest.result != UnityWebRequest.Result.Success)
                {
                    string failure = ResourceUpdateHttpRequest.FormatFailure(webRequest, url, "/resource-update-notices.json");
                    string message = $"资源更新公告请求失败：{failure}";
                    Log.Error(message);
                    return ResourceUpdateNoticeResult.Fail(message);
                }

                string logAddress = ResourceUpdateHttpRequest.GetLogAddress(url, "/resource-update-notices.json");
                var contentLength = webRequest.GetResponseHeader("Content-Length");
                if (long.TryParse(contentLength, out var length) && length > ResourceUpdateNoticeDocument.MaxBytes)
                {
                    return ResourceUpdateNoticeResult.Fail(
                        $"公告请求失败：http response too large url={logAddress} version={request.Version}");
                }

                var bytes = webRequest.downloadHandler?.data;
                if (bytes == null || bytes.Length == 0)
                {
                    return ResourceUpdateNoticeResult.Fail(
                        $"公告请求失败：http response empty url={logAddress} version={request.Version}");
                }

                if (bytes.Length > ResourceUpdateNoticeDocument.MaxBytes)
                {
                    return ResourceUpdateNoticeResult.Fail(
                        $"公告请求失败：http downloaded response too large url={logAddress} version={request.Version}");
                }

                var json = System.Text.Encoding.UTF8.GetString(bytes);
                var parse = ResourceUpdateNoticeDocument.TryParse(json, out var document);
                if (!parse.Success)
                {
                    return ResourceUpdateNoticeResult.Fail(
                        $"公告解析失败：parse url={logAddress} version={request.Version} error={parse.Error}");
                }

                var selected = ResourceUpdateNoticeDocument.Select(
                    document,
                    request.Version,
                    request.LanguageCode);
                return selected.Success
                    ? selected
                    : ResourceUpdateNoticeResult.Fail(
                        $"公告选择失败：select url={logAddress} version={request.Version} error={selected.Error}");
            }
        }
    }
}
