using System;

namespace Cronks.Network
{
    /// <summary>
    /// Giữ JWT của phiên hiện tại. Access token chỉ nằm trong bộ nhớ, refresh
    /// token chỉ được ghi xuống máy khi người chơi chọn ghi nhớ đăng nhập.
    /// </summary>
    public class TokenSession
    {
        private readonly ITokenStore store;
        private bool remember;

        public string AccessToken { get; private set; }
        public string RefreshToken { get; private set; }

        /// <summary>Tăng khi bắt đầu hoặc kết thúc phiên, không tăng khi refresh.</summary>
        public int Version { get; private set; }

        public bool HasSession => !string.IsNullOrEmpty(RefreshToken);

        /// <summary>Phiên bị máy chủ từ chối, cần đăng nhập lại.</summary>
        public event Action Expired;

        public TokenSession(ITokenStore store)
        {
            this.store = store;
            RefreshToken = store.Load();
            remember = HasSession;
        }

        public void Begin(AuthTokens tokens, bool rememberLogin)
        {
            Validate(tokens);
            remember = rememberLogin;
            Version++;
            if (!remember)
                store.Clear();
            Apply(tokens);
        }

        public void Rotate(AuthTokens tokens)
        {
            Validate(tokens);
            Apply(tokens);
        }

        public void Clear()
        {
            AccessToken = null;
            RefreshToken = null;
            remember = false;
            Version++;
            store.Clear();
        }

        public void Expire()
        {
            Clear();
            Expired?.Invoke();
        }

        private void Apply(AuthTokens tokens)
        {
            AccessToken = tokens.accessToken;
            RefreshToken = tokens.refreshToken;
            if (remember)
                store.Save(RefreshToken);
        }

        private static void Validate(AuthTokens tokens)
        {
            if (string.IsNullOrEmpty(tokens?.accessToken) ||
                string.IsNullOrEmpty(tokens.refreshToken))
            {
                throw new ApiException(502);
            }
        }
    }
}
