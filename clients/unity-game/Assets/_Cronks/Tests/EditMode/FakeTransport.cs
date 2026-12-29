using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cronks.Network;

namespace Cronks.Tests
{
    internal class FakeTransport : IHttpTransport
    {
        public readonly List<HttpRequest> Requests = new List<HttpRequest>();
        public Func<HttpRequest, Task<HttpResponse>> Handler;

        public Task<HttpResponse> SendAsync(
            HttpRequest request, CancellationToken cancellation)
        {
            Requests.Add(request);
            return Handler(request);
        }

        public int Count(string path) =>
            Requests.FindAll(r => r.Url.EndsWith(path)).Count;

        public static HttpResponse Reply(long status, string body = null) =>
            new HttpResponse { StatusCode = status, Body = body };

        public static HttpResponse Tokens(string access, string refresh) =>
            Reply(200,
                "{\"status\":\"success\",\"statusCode\":200,\"message\":null,\"data\":{" +
                $"\"accessToken\":\"{access}\",\"refreshToken\":\"{refresh}\"," +
                "\"expiresIn\":900,\"user\":{\"username\":\"player01\",\"fullName\":null}}}");

        public static HttpResponse User() =>
            Reply(200,
                "{\"status\":\"success\",\"statusCode\":200,\"message\":\"OK\"," +
                "\"data\":{\"username\":\"player01\",\"role\":\"player\"}}");

        public static HttpResponse Error(long status, string message) =>
            Reply(status,
                $"{{\"status\":\"error\",\"statusCode\":{status},\"message\":\"{message}\"}}");
    }

    internal class MemoryTokenStore : ITokenStore
    {
        public string Value;
        public string Load() => Value;
        public void Save(string refreshToken) => Value = refreshToken;
        public void Clear() => Value = null;
    }
}
