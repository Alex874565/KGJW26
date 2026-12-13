using UnityEngine;
using UnityEngine.InputSystem;

public class MenuParallax : MonoBehaviour
{
    [System.Serializable]
    private class ParallaxLayer
    {
        public RectTransform rectTransform;
        public float strength;

        [HideInInspector]
        public Vector2 initialPosition;
    }

    [SerializeField] private ParallaxLayer[] layers;
    [SerializeField] private float smoothSpeed = 5f;

    private void Awake()
    {
        foreach (var layer in layers)
        {
            layer.initialPosition = layer.rectTransform.anchoredPosition;
        }
    }

    private void Update()
    {
        if (Mouse.current == null)
            return;

        Vector2 mousePosition = Mouse.current.position.ReadValue();

        // Normalize mouse position between -1 and 1
        Vector2 offset = new Vector2(
            mousePosition.x / Screen.width * 2f - 1f,
            mousePosition.y / Screen.height * 2f - 1f
        );

        foreach (var layer in layers)
        {
            Vector2 targetPosition =
                layer.initialPosition - offset * layer.strength;

            layer.rectTransform.anchoredPosition = Vector2.Lerp(
                layer.rectTransform.anchoredPosition,
                targetPosition,
                1f - Mathf.Exp(-smoothSpeed * Time.unscaledDeltaTime)
            );
        }
    }
}