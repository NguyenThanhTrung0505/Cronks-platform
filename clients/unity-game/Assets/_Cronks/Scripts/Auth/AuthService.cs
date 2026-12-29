using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cronks.Network;

namespace Cronks.Auth
{
    public class AuthService
    {
        private const int MaxPasswordLength = 64;

        // Cùng quy tắc với loginBody của API Gateway.
        private static readonly Regex Username =
            new Regex("^[a-z0-9_]{3,32}$", RegexOptions.CultureInvariant);

        private static readonly Regex Email =
            new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant);

        private readonly ApiClient api;

        public UserSummary CurrentUser { get; private set; }
        public bool HasSession => api.Session.HasSession;

        public AuthService(ApiClient api)
        {
            this.api = api;
            api.Session.Expired += () => CurrentUser = null;
        }

        /// <returns>Thông báo lỗi, hoặc null nếu hợp lệ.</returns>
        public static string Validate(string identifier, string password)
        {
            string id = Normalize(identifier);
            if (id.Length == 0)
                return "Vui lòng nhập email hoặc username.";
            if (id.Length > 254 || !(Username.IsMatch(id) || Email.IsMatch(id)))
                return "Email hoặc username không đúng định dạng.";
            if (string.IsNullOrEmpty(password))
                return "Vui lòng nhập mật khẩu.";
            if (password.Length > MaxPasswordLength)
                return "Mật khẩu không hợp lệ.";
            return null;
        }

        public async Task<UserSummary> LoginAsync(
            string identifier,
            string password,
            bool remember,
            CancellationToken cancellation = default)
        {
            var request = new LoginRequest
            {
                identifier = Normalize(identifier),
                password = password
            };

            AuthTokens tokens = await api.PostPublicAsync<AuthTokens>(
                ApiEndpoints.Login, request, cancellation);

            api.Session.Begin(tokens, remember);
            CurrentUser = tokens.user;
            return CurrentUser;
        }

        /// <summary>
        /// Khôi phục phiên đã ghi nhớ. Trả null nếu không có phiên hoặc phiên đã
        /// hết hạn, ném ApiException nếu chưa kiểm tra được (ví dụ mất mạng).
        /// </summary>
        public async Task<UserSummary> RestoreAsync(
            CancellationToken cancellation = default)
        {
            if (!HasSession)
                return null;

            try
            {
                CurrentUser = await api.GetAsync<UserSummary>(
                    ApiEndpoints.Me, cancellation);
                return CurrentUser;
            }
            catch (ApiException e) when (e.StatusCode == 401)
            {
                return null;
            }
        }

        /// <summary>
        /// Xóa phiên trên máy ngay, sau đó báo máy chủ thu hồi refresh token.
        /// Lỗi mạng không ngăn người chơi đăng xuất.
        /// </summary>
        public async Task LogoutAsync()
        {
            string refreshToken = api.Session.RefreshToken;
            string accessToken = api.Session.AccessToken;

            CurrentUser = null;
            api.Session.Clear();

            if (string.IsNullOrEmpty(refreshToken) || string.IsNullOrEmpty(accessToken))
                return;

            try
            {
                await api.RevokeAsync(refreshToken, accessToken);
            }
            catch (ApiException e)
            {
                UnityEngine.Debug.LogWarning(
                    $"Chưa thu hồi được phiên trên máy chủ (HTTP {e.StatusCode}).");
            }
        }

        private static string Normalize(string identifier) =>
            (identifier ?? string.Empty).Trim().ToLowerInvariant();
    }
}
