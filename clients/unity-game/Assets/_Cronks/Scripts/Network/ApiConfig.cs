using UnityEngine;

namespace Cronks.Network
{
    public enum ApiEnvironment
    {
        Mock,
        Gateway
    }

    /// <summary>
    /// Địa chỉ backend. Asset nằm tại Resources/ApiConfig, đổi Environment để
    /// chuyển giữa Prism Mock API và API Gateway mà không phải sửa code.
    /// </summary>
    [CreateAssetMenu(menuName = "Cronks/Api Config", fileName = "ApiConfig")]
    public class ApiConfig : ScriptableObject
    {
        private const string ResourcePath = "ApiConfig";

        [SerializeField] private ApiEnvironment environment = ApiEnvironment.Mock;

        [Tooltip("Prism mount ở gốc, không có /api/v1")]
        [SerializeField] private string mockUrl = "http://localhost:4010";

        [SerializeField] private string gatewayUrl = "http://localhost:3000/api/v1";

        [Min(1)]
        [SerializeField] private int timeoutSeconds = 15;

        public ApiEnvironment Environment => environment;
        public int TimeoutSeconds => timeoutSeconds;

        public string BaseUrl =>
            environment == ApiEnvironment.Mock ? mockUrl : gatewayUrl;

        public static ApiConfig Load()
        {
            ApiConfig config = Resources.Load<ApiConfig>(ResourcePath);
            if (config != null)
                return config;

            Debug.LogWarning(
                "Không tìm thấy Resources/ApiConfig, dùng cấu hình mặc định.");
            return CreateInstance<ApiConfig>();
        }
    }
}
