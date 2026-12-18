using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using UnityEngine.Networking;

namespace WormArena.Utilities
{
    public struct HttpResult { public long code; public string text; public bool Ok => code >= 200 && code < 300; }

    /// <summary>Tiny awaitable wrapper around UnityWebRequest (works headless on the dedicated server).</summary>
    public static class Http
    {
        public static Task<HttpResult> Send(string method, string url, string body = null,
            Dictionary<string, string> headers = null, int timeoutSeconds = 15)
        {
            var tcs = new TaskCompletionSource<HttpResult>();
            var req = new UnityWebRequest(url, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = timeoutSeconds };
            if (body != null)
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                req.SetRequestHeader("Content-Type", "application/json");
            }
            if (headers != null) foreach (var kv in headers) req.SetRequestHeader(kv.Key, kv.Value);
            var op = req.SendWebRequest();
            op.completed += _ =>
            {
                tcs.TrySetResult(new HttpResult { code = req.responseCode, text = req.downloadHandler?.text ?? "" });
                req.Dispose();
            };
            return tcs.Task;
        }
    }
}
