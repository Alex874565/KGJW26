using UnityEngine;
using UnityEngine.EventSystems;

public class CardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public RoomUI.RoleCard card;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (card != null)
        {
            card.hovered = true;
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (card != null)
        {
            card.hovered = false;
        }
    }
}
