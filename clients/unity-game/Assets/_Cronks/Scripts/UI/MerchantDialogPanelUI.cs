using Cronks.Data;
using Cronks.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace Cronks.UI
{
    /// <summary>
    /// Panel hội thoại / gợi ý mẫu của NPC AI Merchant (Contract §10, GDD §17).
    /// Hiển thị dữ liệu mẫu rõ ràng trong OSD-15; sẽ nối API thật (/api/ai/merchant/*) ở OSD-20.
    /// </summary>
    public class MerchantDialogPanelUI : MonoBehaviour
    {
        [SerializeField] private NpcMerchantInteractable npcInteractable;
        [SerializeField] private FarmGameplayController gameplayController;
        [SerializeField] private Sprite merchantPortrait;

        private GameObject _backdropRoot;
        private Text _greetingText;
        private Text _contentText;
        private Button _recommendBtn;
        private Button _tipBtn;

        private void Awake()
        {
            if (npcInteractable == null)
            {
                npcInteractable = FindFirstObjectByType<NpcMerchantInteractable>();
            }
            if (gameplayController == null)
            {
                gameplayController = FindFirstObjectByType<FarmGameplayController>();
            }

            BuildDialog();
            _backdropRoot.SetActive(false);
        }

        private void OnEnable()
        {
            if (npcInteractable != null)
            {
                npcInteractable.OnNpcClicked += OpenDialog;
            }
        }

        private void OnDisable()
        {
            if (npcInteractable != null)
            {
                npcInteractable.OnNpcClicked -= OpenDialog;
            }
        }

        public void OpenDialog()
        {
            int level = gameplayController != null ? gameplayController.PlayerLevel : 1;
            int carrotSeeds = gameplayController != null ? gameplayController.CarrotSeeds : 0;
            int tomatoSeeds = gameplayController != null ? gameplayController.TomatoSeeds : 0;

            _greetingText.text =
                $"Xin chào Nông dân (Cấp {level})! Trong kho bạn đang có {carrotSeeds} hạt Cà rốt và {tomatoSeeds} hạt Cà chua.\n" +
                "Bạn muốn tôi gợi ý giống cây hay xem mẹo chăm sóc hôm nay?";

            ShowMockCropRecommendations();
            _backdropRoot.SetActive(true);
        }

        public void CloseDialog()
        {
            _backdropRoot.SetActive(false);
        }

        private static void SetFixedHeight(GameObject go, float height)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            le.flexibleHeight = 0f;
        }

        private void BuildDialog()
        {
            // Fullscreen backdrop chặn xuyên chạm xuống ô đất phía sau
            RectTransform backdrop = CronksUiFactory.CreatePanel("MerchantDialogBackdrop", transform, new Color(0f, 0f, 0f, 0.55f), true);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = Vector2.zero;
            backdrop.offsetMax = Vector2.zero;
            _backdropRoot = backdrop.gameObject;

            RectTransform card = CronksUiFactory.CreatePanel("MerchantDialogCard", backdrop, new Color(0.11f, 0.10f, 0.16f, 0.97f), true);
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(920f, 650f);

            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(24, 24, 20, 20);
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // 1. Header (cố định 46px)
            RectTransform headerRow = CronksUiFactory.CreatePanel("HeaderRow", card, Color.clear, false);
            SetFixedHeight(headerRow.gameObject, 46f);
            var hlg = headerRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            Text title = CronksUiFactory.CreateText("Title", headerRow, "THƯƠNG NHÂN AI (AI MERCHANT)", 24, new Color(0.98f, 0.86f, 0.42f), FontStyle.Bold);
            var titleLe = title.gameObject.AddComponent<LayoutElement>();
            titleLe.flexibleWidth = 1f;

            RectTransform badge = CronksUiFactory.CreatePanel("MockBadge", headerRow, new Color(0.42f, 0.28f, 0.65f, 1f), false);
            var badgeLe = badge.gameObject.AddComponent<LayoutElement>();
            badgeLe.minWidth = 210f;
            badgeLe.preferredWidth = 210f;
            badgeLe.flexibleWidth = 0f;
            Text badgeTxt = CronksUiFactory.CreateText("MockText", badge, "MOCK · Chờ OSD-20", 16, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
            badgeTxt.rectTransform.anchorMin = Vector2.zero;
            badgeTxt.rectTransform.anchorMax = Vector2.one;
            badgeTxt.rectTransform.offsetMin = Vector2.zero;
            badgeTxt.rectTransform.offsetMax = Vector2.zero;

            Button closeBtn = CronksUiFactory.CreateButton("CloseBtn", headerRow, "✕", new Color(0.45f, 0.18f, 0.18f, 1f), Color.white, 20, 44f, CloseDialog);
            var closeLe = closeBtn.GetComponent<LayoutElement>();
            closeLe.minWidth = 46f;
            closeLe.preferredWidth = 46f;
            closeLe.flexibleWidth = 0f;

            // 2. Greeting + Portrait Row (cố định 88px)
            RectTransform greetingRow = CronksUiFactory.CreatePanel("GreetingRow", card, Color.clear, false);
            SetFixedHeight(greetingRow.gameObject, 88f);
            var greetHlg = greetingRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            greetHlg.spacing = 16f;
            greetHlg.childAlignment = TextAnchor.MiddleLeft;
            greetHlg.childControlWidth = true;
            greetHlg.childControlHeight = true;
            greetHlg.childForceExpandWidth = false;
            greetHlg.childForceExpandHeight = true;

            if (merchantPortrait != null)
            {
                RectTransform portraitFrame = CronksUiFactory.CreatePanel("PortraitFrame", greetingRow, new Color(0.18f, 0.16f, 0.25f, 1f), false);
                var frameLe = portraitFrame.gameObject.AddComponent<LayoutElement>();
                frameLe.minWidth = 88f;
                frameLe.preferredWidth = 88f;
                frameLe.flexibleWidth = 0f;

                var portraitGo = new GameObject("PortraitImage", typeof(RectTransform), typeof(Image));
                portraitGo.transform.SetParent(portraitFrame, false);
                var pRect = portraitGo.GetComponent<RectTransform>();
                pRect.anchorMin = Vector2.zero;
                pRect.anchorMax = Vector2.one;
                pRect.offsetMin = new Vector2(4f, 4f);
                pRect.offsetMax = new Vector2(-4f, -4f);

                var pImg = portraitGo.GetComponent<Image>();
                pImg.sprite = merchantPortrait;
                pImg.preserveAspect = true;
                pImg.raycastTarget = false;
            }

            _greetingText = CronksUiFactory.CreateText("GreetingText", greetingRow, "", 19, new Color(0.92f, 0.92f, 0.96f), FontStyle.Normal, TextAnchor.MiddleLeft);
            var greetLe = _greetingText.gameObject.AddComponent<LayoutElement>();
            greetLe.flexibleWidth = 1f;

            // 3. Action tabs (cố định 48px)
            RectTransform tabRow = CronksUiFactory.CreatePanel("TabRow", card, Color.clear, false);
            SetFixedHeight(tabRow.gameObject, 48f);
            var tabHlg = tabRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            tabHlg.spacing = 12f;
            tabHlg.childControlWidth = true;
            tabHlg.childControlHeight = true;
            tabHlg.childForceExpandWidth = true;
            tabHlg.childForceExpandHeight = true;

            _recommendBtn = CronksUiFactory.CreateButton(
                "RecommendBtn",
                tabRow,
                "Gợi ý giống cây (crop_recommendation)",
                new Color(0.24f, 0.48f, 0.34f, 1f),
                Color.white,
                18,
                46f,
                ShowMockCropRecommendations);

            _tipBtn = CronksUiFactory.CreateButton(
                "TipBtn",
                tabRow,
                "Mẹo canh tác (farming_tip)",
                new Color(0.20f, 0.42f, 0.68f, 1f),
                Color.white,
                18,
                46f,
                ShowMockFarmingTip);

            // 4. Body content box (chiếm toàn bộ phần giữa)
            RectTransform contentBox = CronksUiFactory.CreatePanel("ContentBox", card, new Color(0.07f, 0.08f, 0.11f, 1f), false);
            var contentLe = contentBox.gameObject.AddComponent<LayoutElement>();
            contentLe.minHeight = 320f;
            contentLe.preferredHeight = 340f;
            contentLe.flexibleHeight = 1f;

            _contentText = CronksUiFactory.CreateText("ContentText", contentBox, "", 18, new Color(0.90f, 0.94f, 0.98f), FontStyle.Normal, TextAnchor.UpperLeft);
            _contentText.lineSpacing = 1.15f;
            _contentText.rectTransform.anchorMin = Vector2.zero;
            _contentText.rectTransform.anchorMax = Vector2.one;
            _contentText.rectTransform.offsetMin = new Vector2(18f, 14f);
            _contentText.rectTransform.offsetMax = new Vector2(-18f, -14f);

            // 5. Footer note (cố định 28px)
            Text footer = CronksUiFactory.CreateText(
                "FooterNote",
                card,
                "* Nguyên tắc Contract §10: AI chỉ đề xuất tham khảo qua Backend, không trực tiếp sửa kho/Coin hay tự ý gieo trồng.",
                15,
                new Color(0.74f, 0.76f, 0.84f),
                FontStyle.Italic);
            SetFixedHeight(footer.gameObject, 28f);
        }

        private void ShowMockCropRecommendations()
        {
            _contentText.text =
                "[DỮ LIỆU MẪU — crop_recommendation (tối đa 3 giống active)]\n\n" +
                "1. Cà rốt (crop_id: 1)  |  Điểm phù hợp: 92/100\n" +
                "   • Lý do: Sinh trưởng nhanh (30 phút), phù hợp ngưỡng cảm biến luống thật #01.\n" +
                "   • Sản lượng kỳ vọng: 2–4 nông sản/lượt.\n\n" +
                "2. Cà chua (crop_id: 2)  |  Điểm phù hợp: 85/100\n" +
                "   • Lý do: Nhu cầu thị trường ổn định, cấp độ hiện tại đã mở khóa (Lv2).\n" +
                "   • Sản lượng kỳ vọng: 3–5 nông sản/lượt.\n\n" +
                "3. Bắp (crop_id: 3)  |  Điểm phù hợp: 74/100\n" +
                "   • Lý do: Chu kỳ dài hơn (90 phút) nhưng sản lượng cao, phù hợp khi ít online.";
        }

        private void ShowMockFarmingTip()
        {
            string contextLine = "Chưa chọn ô đất cụ thể — mẹo tổng quát cho nông trại của bạn:";
            if (gameplayController != null && gameplayController.SelectedPlot != null && gameplayController.SelectedPlot.CurrentData != null)
            {
                VirtualPlotDto d = gameplayController.SelectedPlot.CurrentData;
                string mode = string.IsNullOrEmpty(d.physical_plot_id) ? "Chế độ Thường" : "IoT-Linked";
                contextLine = $"Đang xem Ô #{gameplayController.SelectedPlot.SlotIndex + 1} ({mode} — {d.status.ToApiString()}):";
            }

            _contentText.text =
                $"[DỮ LIỆU MẪU — farming_tip]\n\n{contextLine}\n\n" +
                "• Hãy tưới cây ảo định kỳ để tránh bị phạt khô (dry_penalty) làm giảm Health về 0.\n" +
                "• Với ô IoT-Linked, độ ẩm đất ngoài vườn thật tách biệt hoàn toàn với chỉ số Water ảo.\n" +
                "• Khi dữ liệu cảm biến bị STALE hoặc NO_DATA, hệ thống tạm dừng tác động IoT nhưng cây vẫn cần tưới ảo.\n" +
                "• Cây đã đến hạn thu hoạch (harvestable) vẫn có thể tưới để giữ Health trước khi thu hoạch.";
        }
    }
}
