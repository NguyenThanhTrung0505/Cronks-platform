using System;

namespace Cronks.Network
{
    // Tên field phải trùng JSON trong contracts/openapi.yaml vì JsonUtility
    // ánh xạ theo tên field.

    [Serializable]
    public class ApiEnvelope<T>
    {
        public string status;
        public int statusCode;
        public string message;
        public T data;
    }

    [Serializable]
    public class ApiErrorBody
    {
        public string status;
        public int statusCode;
        public string message;
    }

    [Serializable]
    public class LoginRequest
    {
        public string identifier;
        public string password;
    }

    [Serializable]
    public class RefreshRequest
    {
        public string refreshToken;
    }

    [Serializable]
    public class AuthTokens
    {
        public string accessToken;
        public string refreshToken;
        public int expiresIn;

        // /auth/refresh của Gateway không trả user.
        public UserSummary user;
    }

    [Serializable]
    public class UserSummary
    {
        public string id;
        public string username;
        public string email;
        public string role;
        public string status;
        public string fullName;

        public string DisplayName =>
            string.IsNullOrWhiteSpace(fullName) ? username : fullName;
    }
}
