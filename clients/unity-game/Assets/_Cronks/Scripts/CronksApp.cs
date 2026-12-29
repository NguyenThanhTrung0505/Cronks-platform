using Cronks.Auth;
using Cronks.Network;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Cronks
{
    /// <summary>
    /// Điểm truy cập dùng chung cho mọi scene:
    /// <c>await CronksApp.Api.GetAsync&lt;T&gt;(ApiEndpoints.GameState)</c>.
    /// </summary>
    public static class CronksApp
    {
        public const string LoginScene = "LoginScene";
        public const string FarmScene = "FarmScene";

        private static ApiClient api;
        private static AuthService auth;

        public static ApiClient Api
        {
            get
            {
                Initialize();
                return api;
            }
        }

        public static AuthService Auth
        {
            get
            {
                Initialize();
                return auth;
            }
        }

        /// <summary>True khi quay về màn hình đăng nhập do phiên hết hạn.</summary>
        public static bool SessionExpired { get; set; }

        // Xóa trạng thái static giữa các lần Play khi tắt Domain Reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            api = null;
            auth = null;
            SessionExpired = false;
        }

        private static void Initialize()
        {
            if (api != null)
                return;

            ApiConfig config = ApiConfig.Load();
            var session = new TokenSession(new PlayerPrefsTokenStore(config.BaseUrl));
            session.Expired += ReturnToLogin;

            api = new ApiClient(
                new UnityWebRequestTransport(),
                session,
                config.BaseUrl,
                config.TimeoutSeconds);
            auth = new AuthService(api);
        }

        private static void ReturnToLogin()
        {
            // LoginScreen tự báo lỗi nếu phiên hết hạn ngay tại màn hình đăng nhập.
            if (SceneManager.GetActiveScene().name == LoginScene)
                return;

            SessionExpired = true;
            SceneManager.LoadScene(LoginScene);
        }
    }
}
