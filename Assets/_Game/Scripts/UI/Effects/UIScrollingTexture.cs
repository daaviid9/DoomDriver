using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Slowly scrolls a tiled RawImage texture (e.g. the Main Menu dot pattern) and keeps
/// the tiling proportional to the RawImage size so the pattern never stretches.
/// </summary>
[RequireComponent(typeof(RawImage))]
public class UIScrollingTexture : MonoBehaviour
{
    [Tooltip("Pattern tile size in canvas pixels.")]
    [SerializeField] private float tileSize = 48f;
    [Tooltip("Scroll speed in tiles per second.")]
    [SerializeField] private Vector2 scrollSpeed = new Vector2(0.08f, 0.05f);

    private RawImage rawImage;
    private RectTransform rectTransform;
    private Vector2 offset;

    private void Awake()
    {
        rawImage = GetComponent<RawImage>();
        rectTransform = (RectTransform)transform;
    }

    private void Update()
    {
        if (rawImage == null) return;

        Rect r = rectTransform.rect;
        float size = Mathf.Max(1f, tileSize);
        offset += scrollSpeed * Time.unscaledDeltaTime;
        offset.x = Mathf.Repeat(offset.x, 1f);
        offset.y = Mathf.Repeat(offset.y, 1f);
        rawImage.uvRect = new Rect(offset.x, offset.y, r.width / size, r.height / size);
    }
}
