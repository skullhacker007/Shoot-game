using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Conquerror.Interaction.UI
{
    public class InteractionPromptUI : MonoBehaviour
    {
        [SerializeField] Interactor interactor;
        [SerializeField] GameObject promptRoot;
        [SerializeField] TMP_Text label;
        [SerializeField] GameObject progressRoot;
        [SerializeField] Image progressFill;
        [SerializeField] string format = "[{0}] {1}";
        [SerializeField] bool buildDefaultUI = true;
        [SerializeField] bool showCrosshair = true;
        [SerializeField] Color textColor = Color.white;
        [SerializeField, Min(8f)] float fontSize = 30f;

        string lastPrompt;
        string lastLabel;
        float lastProgress = -1f;
        Sprite ringSprite;

        void Awake()
        {
            if (interactor == null) interactor = FindFirstObjectByType<Interactor>();
            if (label == null && buildDefaultUI) BuildDefaultUI();
            Refresh(null);
            ApplyProgress(0f);
        }

        void OnDestroy()
        {
            RingSprite.Destroy(ringSprite);
            ringSprite = null;
        }

        float nextInteractorSearchTime;

        void Update()
        {
            if (Time.timeScale <= 0f) return;
            if (interactor == null)
            {
                if (Time.unscaledTime < nextInteractorSearchTime) return;
                nextInteractorSearchTime = Time.unscaledTime + 0.5f;
                interactor = FindFirstObjectByType<Interactor>();
                if (interactor == null) return;
            }

            IInteractable target = interactor.Focused;
            string prompt = target != null ? target.GetPrompt(interactor) : null;
            string keyLabel = interactor.InteractLabel;

            if (!string.Equals(prompt, lastPrompt) || !string.Equals(keyLabel, lastLabel))
            {
                lastPrompt = prompt;
                lastLabel = keyLabel;
                Refresh(prompt);
            }

            float progress = interactor.HoldProgress;
            if (!Mathf.Approximately(progress, lastProgress))
            {
                lastProgress = progress;
                ApplyProgress(progress);
            }
        }

        void Refresh(string prompt)
        {
            bool visible = !string.IsNullOrEmpty(prompt);
            if (promptRoot != null) promptRoot.SetActive(visible);
            if (label != null) label.text = visible ? string.Format(format, interactor != null ? interactor.InteractLabel : "E", prompt) : string.Empty;
        }

        void ApplyProgress(float progress)
        {
            if (progressRoot != null) progressRoot.SetActive(progress > 0f);
            if (progressFill != null) progressFill.fillAmount = progress;
        }

        void BuildDefaultUI()
        {
            GameObject canvasObject = new GameObject("InteractionPromptCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            promptRoot = new GameObject("Prompt", typeof(RectTransform));
            RectTransform promptRect = promptRoot.GetComponent<RectTransform>();
            promptRect.SetParent(canvasObject.transform, false);
            promptRect.anchorMin = new Vector2(0.5f, 0.5f);
            promptRect.anchorMax = new Vector2(0.5f, 0.5f);
            promptRect.pivot = new Vector2(0.5f, 1f);
            promptRect.anchoredPosition = new Vector2(0f, -70f);
            promptRect.sizeDelta = new Vector2(900f, 60f);

            GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.SetParent(promptRect, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            TextMeshProUGUI text = labelObject.GetComponent<TextMeshProUGUI>();
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = fontSize;
            text.color = textColor;
            text.raycastTarget = false;
            label = text;

            progressRoot = new GameObject("HoldProgress", typeof(RectTransform));
            RectTransform ringRect = progressRoot.GetComponent<RectTransform>();
            ringRect.SetParent(canvasObject.transform, false);
            ringRect.anchorMin = new Vector2(0.5f, 0.5f);
            ringRect.anchorMax = new Vector2(0.5f, 0.5f);
            ringRect.pivot = new Vector2(0.5f, 0.5f);
            ringRect.anchoredPosition = Vector2.zero;
            ringRect.sizeDelta = new Vector2(96f, 96f);

            Image background = CreateRingImage("Background", ringRect);
            background.color = new Color(1f, 1f, 1f, 0.25f);

            progressFill = CreateRingImage("Fill", ringRect);
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Radial360;
            progressFill.fillOrigin = (int)Image.Origin360.Top;
            progressFill.fillClockwise = true;
            progressFill.fillAmount = 0f;

            if (showCrosshair)
            {
                GameObject dot = new GameObject("Crosshair", typeof(RectTransform), typeof(Image));
                RectTransform dotRect = dot.GetComponent<RectTransform>();
                dotRect.SetParent(canvasObject.transform, false);
                dotRect.anchorMin = new Vector2(0.5f, 0.5f);
                dotRect.anchorMax = new Vector2(0.5f, 0.5f);
                dotRect.pivot = new Vector2(0.5f, 0.5f);
                dotRect.anchoredPosition = Vector2.zero;
                dotRect.sizeDelta = new Vector2(6f, 6f);
                Image dotImage = dot.GetComponent<Image>();
                dotImage.color = new Color(1f, 1f, 1f, 0.8f);
                dotImage.raycastTarget = false;
            }
        }

        Image CreateRingImage(string name, RectTransform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Image image = go.GetComponent<Image>();
            if (ringSprite == null) ringSprite = RingSprite.Create();
            image.sprite = ringSprite;
            image.raycastTarget = false;
            return image;
        }
    }
}
