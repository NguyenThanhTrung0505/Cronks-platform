using UnityEngine;

namespace Cronks.Network
{
    public interface ITokenStore
    {
        string Load();
        void Save(string refreshToken);
        void Clear();
    }

    /// <summary>
    /// Lưu refresh token bằng PlayerPrefs, tách theo máy chủ để token của môi
    /// trường này không bị gửi sang môi trường khác.
    /// PlayerPrefs không mã hóa: trên Android dữ liệu nằm trong vùng riêng của
    /// ứng dụng, trên Windows nằm trong registry của người dùng. Muốn dùng Android
    /// Keystore thì viết thêm một ITokenStore khác.
    /// </summary>
    public class PlayerPrefsTokenStore : ITokenStore
    {
        private readonly string key;

        public PlayerPrefsTokenStore(string baseUrl)
        {
            key = "cronks.refreshToken@" + baseUrl.TrimEnd('/');
        }

        public string Load() => PlayerPrefs.GetString(key, null);

        public void Save(string refreshToken)
        {
            PlayerPrefs.SetString(key, refreshToken);
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }
}
