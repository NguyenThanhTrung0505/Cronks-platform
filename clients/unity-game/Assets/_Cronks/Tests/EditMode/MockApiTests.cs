using System.Threading.Tasks;
using Cronks.Auth;
using Cronks.Network;
using NUnit.Framework;

namespace Cronks.Tests
{
    /// <summary>
    /// Gọi thật tới Prism. Cần chạy trước:
    /// docker compose --profile mock up -d mock-api
    /// </summary>
    [Category("MockApi")]
    [Explicit("Cần Mock API đang chạy ở cổng 4010")]
    public class MockApiTests
    {
        [Test]
        public async Task LoginMeRefreshLogout()
        {
            var store = new MemoryTokenStore();
            var api = new ApiClient(
                new UnityWebRequestTransport(),
                new TokenSession(store),
                "http://localhost:4010");
            var auth = new AuthService(api);

            UserSummary user = await auth.LoginAsync("player01", "x", true);
            Assert.AreEqual("player01", user.username);
            Assert.IsNotEmpty(store.Value);

            Assert.IsNotNull(await auth.RestoreAsync());
            await api.RefreshAsync();
            await auth.LogoutAsync();
            Assert.IsFalse(auth.HasSession);
        }

        [Test]
        public async Task UnreachableServer_IsNetworkError()
        {
            HttpResponse response = await new UnityWebRequestTransport().SendAsync(
                new HttpRequest
                {
                    Method = "GET",
                    Url = "http://localhost:1/",
                    TimeoutSeconds = 5
                },
                default);
            Assert.AreEqual(0, response.StatusCode);
        }
    }
}
