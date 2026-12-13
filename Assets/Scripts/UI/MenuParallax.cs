using UnityEngine;
using UnityEngine.InputSystem;

public class MenuParallax : MonoBehaviour
{
    [System.Serializable]
    public class ParallaxLayer
    {
        public RectTransform rectTransform;
        public float strength;

        [HideInInspector]
        public Vector2 initialPosition;
    }

    [SerializeField] ParallaxLayer[] layers;
    [SerializeField] float smoothSpeed = 5f;

    void Awake()
    {
        CacheInitialPositions();
    }

    /// <summary>Runtime bind used by Room / Settings when building the title parallax in code.</summary>
    public void Bind((RectTransform rect, float strength)[] next)
    {
        if (next == null || next.Length == 0)
        {
            layers = System.Array.Empty<ParallaxLayer>();
            return;
        }

        layers = new ParallaxLayer[next.Length];
        for (int i = 0; i < next.Length; i++)
        {
            layers[i] = new ParallaxLayer
            {
                rectTransform = next[i].rect,
                strength = next[i].strength
            };
        }

        CacheInitialPositions();
    }

    void CacheInitialPositions()
    {
        if (layers == null)
            return;

        for (int i = 0; i < layers.Length; i++)
        {
            if (layers[i] != null && layers[i].rectTransform != null)
                layers[i].initialPosition = layers[i].rectTransform.anchoredPosition;
        }
    }

    void Update()
    {
        if (layers == null || layers.Length == 0 || Mouse.current == null)
            return;

        Vector2 mousePosition = Mouse.current.position.ReadValue();
        Vector2 offset = new Vector2(
            mousePosition.x / Mathf.Max(1f, Screen.width) * 2f - 1f,
            mousePosition.y / Mathf.Max(1f, Screen.height) * 2f - 1f
        );

        float t = 1f - Mathf.Exp(-smoothSpeed * Time.unscaledDeltaTime);
        for (int i = 0; i < layers.Length; i++)
        {
            var layer = layers[i];
            if (layer == null || layer.rectTransform == null)
                continue;

            Vector2 target = layer.initialPosition - offset * layer.strength;
            layer.rectTransform.anchoredPosition = Vector2.Lerp(
                layer.rectTransform.anchoredPosition,
                target,
                t);
        }
    }
}
