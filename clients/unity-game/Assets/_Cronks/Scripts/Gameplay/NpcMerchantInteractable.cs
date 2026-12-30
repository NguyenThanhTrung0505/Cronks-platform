using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Cronks.Gameplay
{
    /// <summary>
    /// NPC Thương nhân AI (placeholder cho OSD-15, chờ nối API thật ở OSD-20).
    /// Bắt chạm/click bằng New Input System + Physics2D.OverlapPoint, chặn xuyên chạm khi bấm trên UI.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class NpcMerchantInteractable : MonoBehaviour
    {
        public event Action OnNpcClicked;

        [SerializeField] private Camera targetCamera;
        [SerializeField] private Sprite merchantSprite;
        [SerializeField] private int sortingOrder = 4;

        private BoxCollider2D _collider;
        private SpriteRenderer _spriteRenderer;

        private void Awake()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            _collider = GetComponent<BoxCollider2D>();

            EnsureVisual();

            if (_spriteRenderer != null && _spriteRenderer.sprite != null)
            {
                Bounds b = _spriteRenderer.sprite.bounds;
                _collider.size = new Vector2(Mathf.Max(1.0f, b.size.x), Mathf.Max(1.2f, b.size.y));
                _collider.offset = b.center;
            }
            else
            {
                _collider.size = new Vector2(1.2f, 1.4f);
                _collider.offset = Vector2.zero;
            }
        }

        private void Update()
        {
            Pointer pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null) return;

            Vector2 screenPos = pointer.position.ReadValue();
            Vector3 worldPos = targetCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -targetCamera.transform.position.z));
            Collider2D hit = Physics2D.OverlapPoint(new Vector2(worldPos.x, worldPos.y));

            if (hit != null && hit == _collider)
            {
                Debug.Log("[OSD-15] NPC AI Merchant clicked.");
                OnNpcClicked?.Invoke();
            }
        }

        private void EnsureVisual()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
            if (_spriteRenderer == null)
            {
                _spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            }

            _spriteRenderer.sortingOrder = sortingOrder;

            if (merchantSprite != null)
            {
                _spriteRenderer.sprite = merchantSprite;
                return;
            }

            if (_spriteRenderer.sprite != null) return;

            // Fallback placeholder 16x16 nếu chưa gán merchantSprite trong Inspector
            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color clear = new Color(0, 0, 0, 0);
            Color hat = new Color(0.92f, 0.76f, 0.28f, 1f);
            Color hatBand = new Color(0.68f, 0.24f, 0.16f, 1f);
            Color skin = new Color(0.96f, 0.80f, 0.64f, 1f);
            Color eye = new Color(0.12f, 0.12f, 0.16f, 1f);
            Color robe = new Color(0.36f, 0.22f, 0.62f, 1f);
            Color trim = new Color(0.96f, 0.82f, 0.30f, 1f);
            Color boots = new Color(0.28f, 0.18f, 0.12f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color c = clear;
                    if (y >= 13 && y <= 14 && x >= 4 && x <= 11) c = hat;
                    else if (y == 12 && x >= 2 && x <= 13) c = hatBand;
                    else if (y >= 9 && y <= 11 && x >= 5 && x <= 10) c = skin;
                    else if (y >= 3 && y <= 8 && x >= 4 && x <= 11) c = (x == 7 || x == 8) ? trim : robe;
                    else if (y >= 1 && y <= 2 && ((x >= 5 && x <= 6) || (x >= 9 && x <= 10))) c = boots;

                    if (y == 10 && (x == 6 || x == 9)) c = eye;
                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            _spriteRenderer.sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 14f);
        }
    }
}
