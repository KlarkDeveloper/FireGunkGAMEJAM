using UnityEngine;
using UnityEngine.UI;

public class ButtonHoverSprite : MonoBehaviour
{
    [SerializeField] private Image targetImage;
    [SerializeField] private Sprite hoverSprite;

    private Sprite normalSprite;

    private void Awake()
    {
        if (targetImage == null)
            targetImage = GetComponent<Image>();

        normalSprite = targetImage.sprite;
    }

    public void OnHoverEnter()
    {
        if (hoverSprite != null)
            targetImage.sprite = hoverSprite;
    }

    public void OnHoverExit()
    {
        targetImage.sprite = normalSprite;
    }
}
