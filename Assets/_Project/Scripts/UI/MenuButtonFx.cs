using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Seçili menü satırı büyür ve yanında bir kartopu yuvarlanır. Fareyle üstüne gelmek de seçer
// (gamepad ve fare aynı anda iki ayrı satırı vurgulamasın).
[RequireComponent(typeof(Selectable))]
public class MenuButtonFx : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
{
    [SerializeField] private RectTransform ball;

    private bool selected;

    void OnEnable()
    {
        selected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
        Apply();
    }

    public void OnSelect(BaseEventData data) { selected = true; Apply(); }

    public void OnDeselect(BaseEventData data) { selected = false; Apply(); }

    public void OnPointerEnter(PointerEventData data) { GetComponent<Selectable>().Select(); }

    void LateUpdate()
    {
        if (selected && Claymation.UnscaledTick)
            ball.localRotation = Quaternion.Euler(0f, 0f, -Claymation.UnscaledNow * 200f);
    }

    void Apply()
    {
        ball.gameObject.SetActive(selected);
        transform.localScale = Vector3.one * (selected ? 1.06f : 1f);
    }
}
