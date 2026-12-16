using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Conquerror.Interaction.Demo
{
    public class DemoToast : MonoBehaviour
    {
        [SerializeField, Min(0.5f)] float duration = 3f;

        TextMeshProUGUI text;
        float hideAt;

        void Awake()
        {
            Build();
        }

        void Update()
        {
            if (text != null && text.gameObject.activeSelf && Time.time >= hideAt) text.gameObject.SetActive(false);
        }

        public void Show(string message)
        {
            if (text == null) Build();
            text.text = message;
            text.gameObject.SetActive(true);
            hideAt = Time.time + duration;
        }

        void Build()
        {
            if (text != null) return;

            GameObject canvasObject = new GameObject("DemoToastCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 101;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject textObject = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.SetParent(canvasObject.transform, false);
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -40f);
            rect.sizeDelta = new Vector2(1400f, 80f);

            text = textObject.GetComponent<TextMeshProUGUI>();
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = 34f;
            text.color = new Color(1f, 0.92f, 0.6f, 1f);
            text.raycastTarget = false;
            textObject.SetActive(false);
        }
    }
}
