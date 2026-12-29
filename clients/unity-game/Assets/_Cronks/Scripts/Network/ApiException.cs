using System;

namespace Cronks.Network
{
    /// <summary>
    /// Lỗi gọi API. Message là câu tiếng Việt có thể hiển thị cho người chơi.
    /// </summary>
    public class ApiException : Exception
    {
        /// <summary>Mã HTTP, bằng 0 khi không nhận được phản hồi.</summary>
        public long StatusCode { get; }

        public bool IsNetworkError => StatusCode == 0;

        public ApiException(long statusCode, string serverMessage = null)
            : base(Describe(statusCode, serverMessage))
        {
            StatusCode = statusCode;
        }

        private static string Describe(long statusCode, string serverMessage)
        {
            if (statusCode == 0)
                return "Không thể kết nối đến máy chủ. Hãy kiểm tra mạng và thử lại.";

            // Message của lỗi 5xx có thể lộ chi tiết nội bộ nên không hiển thị.
            if (statusCode >= 500)
                return "Máy chủ đang gặp sự cố. Vui lòng thử lại sau.";

            if (statusCode >= 400 && !string.IsNullOrWhiteSpace(serverMessage))
                return serverMessage;

            switch (statusCode)
            {
                case 400: return "Dữ liệu không hợp lệ.";
                case 401: return "Phiên đăng nhập không hợp lệ hoặc đã hết hạn.";
                case 403: return "Bạn không có quyền thực hiện thao tác này.";
                case 429: return "Quá nhiều yêu cầu. Vui lòng thử lại sau.";
                default: return "Không thể xử lý phản hồi từ máy chủ.";
            }
        }
    }
}
