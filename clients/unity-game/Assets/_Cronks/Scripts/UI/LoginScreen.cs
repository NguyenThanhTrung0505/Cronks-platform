using System;
using System.Threading;
using System.Threading.Tasks;
using Cronks.Auth;
using Cronks.Network;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Cronks.UI
{
    [RequireComponent(typeof(UIDocument))]
    public class LoginScreen : MonoBehaviour
    {
        private VisualElement screen;
        private VisualElement loginForm;
        private VisualElement sessionPanel;
        private TextField identifier;
        private TextField password;
        private Toggle remember;
        private Label welcome;
        private Label message;

        private CancellationTokenSource lifetime;
        private bool busy;

        private void OnEnable()
        {
            lifetime = new CancellationTokenSource();

            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            screen = root.Q("screen");
            loginForm = root.Q("login-form");
            sessionPanel = root.Q("session-panel");
            identifier = root.Q<TextField>("identifier");
            password = root.Q<TextField>("password");
            remember = root.Q<Toggle>("remember");
            welcome = root.Q<Label>("welcome");
            message = root.Q<Label>("message");

            root.Q<Button>("login").clicked += Login;
            root.Q<Button>("continue").clicked += Continue;
            root.Q<Button>("switch-account").clicked += SwitchAccount;
            loginForm.RegisterCallback<NavigationSubmitEvent>(OnSubmit);

            ShowSession(false);
            if (CronksApp.Auth.HasSession)
                Restore();
            else if (CronksApp.SessionExpired)
                ShowMessage("Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.", true);

            CronksApp.SessionExpired = false;
        }

        private void OnDisable()
        {
            lifetime.Cancel();
            lifetime.Dispose();
        }

        private void OnSubmit(NavigationSubmitEvent evt)
        {
            // Nút và ô ghi nhớ tự xử lý phím Enter.
            if (evt.target is Button || evt.target is Toggle)
                return;
            Login();
        }

        private void Login()
        {
            string error = AuthService.Validate(identifier.value, password.value);
            if (error != null)
            {
                ShowMessage(error, true);
                return;
            }

            Run("Đang đăng nhập...", async cancellation =>
            {
                string secret = password.value;
                password.value = string.Empty;
                await CronksApp.Auth.LoginAsync(
                    identifier.value, secret, remember.value, cancellation);
                EnterFarm();
            });
        }

        private void Restore()
        {
            Run("Đang khôi phục phiên đăng nhập...", RestoreAsync);
        }

        private async Task RestoreAsync(CancellationToken cancellation)
        {
            // Hiện sẵn bảng này để khi mất mạng người chơi vẫn thử lại được.
            welcome.text = "Bạn đã đăng nhập trên thiết bị này";
            ShowSession(true);

            UserSummary user = await CronksApp.Auth.RestoreAsync(cancellation);
            if (user == null)
            {
                ShowSession(false);
                ShowMessage("Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.", true);
                return;
            }

            welcome.text = $"Chào mừng trở lại, {user.DisplayName}!";
            ShowMessage(string.Empty);
        }

        private void Continue()
        {
            if (CronksApp.Auth.CurrentUser != null)
                EnterFarm();
            else
                Restore();
        }

        private void SwitchAccount()
        {
            Run("Đang đăng xuất...", async _ =>
            {
                await CronksApp.Auth.LogoutAsync();
                if (this == null || !isActiveAndEnabled)
                    return;
                ShowSession(false);
                ShowMessage(string.Empty);
            });
        }

        // Chặn bấm lặp và gom việc hiển thị lỗi cho mọi thao tác gọi API.
        private async void Run(string status, Func<CancellationToken, Task> action)
        {
            if (busy)
                return;

            CancellationToken cancellation = lifetime.Token;
            SetBusy(true);
            ShowMessage(status);

            try
            {
                await action(cancellation);
            }
            catch (OperationCanceledException)
            {
                // Màn hình đã đóng.
            }
            catch (ApiException e)
            {
                if (!cancellation.IsCancellationRequested)
                    ShowMessage(e.Message, true);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (!cancellation.IsCancellationRequested)
                    ShowMessage("Đã xảy ra lỗi. Vui lòng thử lại.", true);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void SetBusy(bool value)
        {
            busy = value;
            screen.SetEnabled(!value);
        }

        private void ShowSession(bool visible)
        {
            sessionPanel.EnableInClassList("hidden", !visible);
            loginForm.EnableInClassList("hidden", visible);
        }

        private void ShowMessage(string text, bool isError = false)
        {
            message.text = text;
            message.EnableInClassList("message--error", isError);
        }

        private static void EnterFarm()
        {
            SceneManager.LoadScene(CronksApp.FarmScene);
        }
    }
}
