using System.Threading.Tasks;
using Cronks.Auth;
using Cronks.Network;
using NUnit.Framework;

namespace Cronks.Tests
{
    public class AuthFlowTests
    {
        private FakeTransport http;
        private MemoryTokenStore store;
        private TokenSession session;
        private ApiClient api;
        private AuthService auth;
        private int expiredCount;

        [SetUp]
        public void SetUp()
        {
            http = new FakeTransport();
            store = new MemoryTokenStore();
            Create();
        }

        private void Create()
        {
            expiredCount = 0;
            session = new TokenSession(store);
            session.Expired += () => expiredCount++;
            api = new ApiClient(http, session, "http://test/api/v1/");
            auth = new AuthService(api);
        }

        private static Task<HttpResponse> Done(HttpResponse response) =>
            Task.FromResult(response);

        private static async Task<ApiException> Fails(Task task)
        {
            try
            {
                await task;
            }
            catch (ApiException e)
            {
                return e;
            }
            Assert.Fail("Phải ném ApiException");
            return null;
        }

        [TestCase("", "x")]
        [TestCase("ab", "x")]
        [TestCase("sai dinh dang", "x")]
        [TestCase("a@b", "x")]
        [TestCase("player01", "")]
        public void Validate_RejectsBadInput(string id, string password) =>
            Assert.IsNotNull(AuthService.Validate(id, password));

        [TestCase("player01")]
        [TestCase("  Player_01 ")]
        [TestCase("player@example.com")]
        public void Validate_AcceptsUsernameOrEmail(string id) =>
            Assert.IsNull(AuthService.Validate(id, "x"));

        [Test]
        public async Task Login_SendsContractBody_AndKeepsTokenInMemoryOnly()
        {
            http.Handler = _ => Done(FakeTransport.Tokens("a1", "r1"));

            UserSummary user = await auth.LoginAsync(" Player01 ", "P@ss", false);

            HttpRequest sent = http.Requests[0];
            Assert.AreEqual("POST", sent.Method);
            Assert.AreEqual("http://test/api/v1/auth/login", sent.Url);
            Assert.AreEqual(
                "{\"identifier\":\"player01\",\"password\":\"P@ss\"}", sent.JsonBody);
            Assert.IsNull(sent.BearerToken);
            Assert.AreEqual("a1", session.AccessToken);
            Assert.AreEqual("player01", user.DisplayName);
            Assert.IsNull(store.Value);
        }

        [Test]
        public async Task Login_Remember_StoresRefreshTokenOnly()
        {
            http.Handler = _ => Done(FakeTransport.Tokens("a1", "r1"));
            await auth.LoginAsync("player01", "x", true);
            Assert.AreEqual("r1", store.Value);
        }

        [Test]
        public async Task Login_WrongPassword_ShowsServerMessage()
        {
            http.Handler = _ => Done(FakeTransport.Error(401, "Sai mật khẩu"));
            ApiException e = await Fails(auth.LoginAsync("player01", "x", true));
            Assert.AreEqual("Sai mật khẩu", e.Message);
            Assert.IsFalse(auth.HasSession);
            Assert.AreEqual(0, expiredCount);
        }

        [TestCase(0, null)]
        [TestCase(500, "{\"message\":\"SELECT * FROM users\"}")]
        [TestCase(502, "<html>bad gateway</html>")]
        [TestCase(200, "not json")]
        [TestCase(200, "{\"data\":{\"accessToken\":\"a1\"}}")]
        public async Task Login_BadResponse_FailsWithoutLeakingDetails(
            int status, string body)
        {
            http.Handler = _ => Done(FakeTransport.Reply(status, body));
            ApiException e = await Fails(auth.LoginAsync("player01", "x", true));
            Assert.AreEqual(status == 0, e.IsNetworkError);
            StringAssert.DoesNotContain("SELECT", e.Message);
            Assert.IsFalse(auth.HasSession);
        }

        [Test]
        public async Task Restore_RefreshesBeforeCallingMe()
        {
            store.Value = "r1";
            Create();
            http.Handler = r => Done(r.Url.EndsWith(ApiEndpoints.Refresh)
                ? FakeTransport.Tokens("a2", "r2")
                : FakeTransport.User());

            UserSummary user = await auth.RestoreAsync();

            Assert.AreEqual("player01", user.username);
            Assert.AreEqual("a2", http.Requests[1].BearerToken);
            Assert.AreEqual("r2", store.Value);
        }

        [Test]
        public async Task Restore_RejectedToken_ClearsSession()
        {
            store.Value = "r1";
            Create();
            http.Handler = _ => Done(FakeTransport.Error(401, "Hết hạn"));

            Assert.IsNull(await auth.RestoreAsync());
            Assert.IsNull(store.Value);
            Assert.AreEqual(1, expiredCount);
        }

        [TestCase(0)]
        [TestCase(429)]
        [TestCase(503)]
        public async Task Restore_TemporaryFailure_KeepsSession(int status)
        {
            store.Value = "r1";
            Create();
            http.Handler = _ => Done(FakeTransport.Reply(status));

            await Fails(auth.RestoreAsync());
            Assert.AreEqual("r1", store.Value);
            Assert.AreEqual(0, expiredCount);
        }

        [Test]
        public async Task ParallelRequests_ShareOneRefresh()
        {
            http.Handler = _ => Done(FakeTransport.Tokens("a1", "r1"));
            await auth.LoginAsync("player01", "x", true);

            var refresh = new TaskCompletionSource<HttpResponse>();
            http.Handler = r =>
            {
                if (r.Url.EndsWith(ApiEndpoints.Refresh))
                    return refresh.Task;
                return Done(r.BearerToken == "a1"
                    ? FakeTransport.Reply(401)
                    : FakeTransport.User());
            };

            Task<UserSummary> first = api.GetAsync<UserSummary>(ApiEndpoints.Me);
            Task<UserSummary> second = api.GetAsync<UserSummary>(ApiEndpoints.Me);
            refresh.SetResult(FakeTransport.Tokens("a2", "r2"));
            await Task.WhenAll(first, second);

            Assert.AreEqual(1, http.Count(ApiEndpoints.Refresh));
            Assert.AreEqual("r2", store.Value);
        }

        [Test]
        public async Task StillUnauthorizedAfterRefresh_ExpiresOnce()
        {
            http.Handler = r => Done(r.Url.EndsWith(ApiEndpoints.Me)
                ? FakeTransport.Reply(401)
                : FakeTransport.Tokens("a1", "r1"));
            await auth.LoginAsync("player01", "x", true);

            await Fails(api.GetAsync<UserSummary>(ApiEndpoints.Me));

            Assert.AreEqual(1, http.Count(ApiEndpoints.Refresh));
            Assert.AreEqual(1, expiredCount);
            Assert.IsFalse(auth.HasSession);
        }

        [Test]
        public async Task LogoutDuringRefresh_DoesNotReviveSession()
        {
            http.Handler = _ => Done(FakeTransport.Tokens("a1", "r1"));
            await auth.LoginAsync("player01", "x", true);

            var refresh = new TaskCompletionSource<HttpResponse>();
            http.Handler = r =>
            {
                if (r.Url.EndsWith(ApiEndpoints.Refresh))
                    return refresh.Task;
                return Done(FakeTransport.Reply(
                    r.Url.EndsWith(ApiEndpoints.Logout) ? 204 : 401));
            };

            Task<UserSummary> pending = api.GetAsync<UserSummary>(ApiEndpoints.Me);
            await auth.LogoutAsync();
            refresh.SetResult(FakeTransport.Tokens("a2", "r2"));
            await Fails(pending);

            Assert.IsFalse(auth.HasSession);
            Assert.IsNull(store.Value);
        }

        [Test]
        public async Task Logout_RevokesOnServer_EvenIfServerFails()
        {
            http.Handler = _ => Done(FakeTransport.Tokens("a1", "r1"));
            await auth.LoginAsync("player01", "x", true);

            http.Handler = _ => Done(FakeTransport.Reply(0));
            await auth.LogoutAsync();

            HttpRequest sent = http.Requests[1];
            Assert.AreEqual("a1", sent.BearerToken);
            Assert.AreEqual("{\"refreshToken\":\"r1\"}", sent.JsonBody);
            Assert.IsNull(store.Value);
            Assert.IsNull(auth.CurrentUser);
        }

        [Test]
        public async Task WithoutSession_DoesNotCallServer()
        {
            ApiException e = await Fails(api.GetAsync<UserSummary>(ApiEndpoints.Me));
            Assert.AreEqual(401, e.StatusCode);
            Assert.IsEmpty(http.Requests);
        }
    }
}
