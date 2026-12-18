using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WormArena.Core;

namespace WormArena.Player
{
    /// <summary>Aggregates touch joystick / boost button (and keyboard/mouse on desktop) into a steering target.</summary>
    public static class LocalInput
    {
        public static Vector2 StickDir; public static float StickMag; public static bool BoostHeld;
        public static float TargetAngle = 0f; public static bool HasTarget;

        public static void Poll(Vector2 headScreenPos)
        {
            bool boost = BoostHeld;
#if ENABLE_LEGACY_INPUT_MANAGER
            Vector2 k = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (k.sqrMagnitude > 0.1f) { TargetAngle = Mathf.Atan2(k.y, k.x) * Mathf.Rad2Deg; HasTarget = true; }
            else if (StickMag <= 0.12f && Input.GetMouseButton(0) && !EventSystem.current.IsPointerOverGameObject() && !Application.isMobilePlatform)
            { Vector2 d = (Vector2)Input.mousePosition - headScreenPos; if (d.sqrMagnitude > 400f) { TargetAngle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; HasTarget = true; } }
            if (Input.GetKey(KeyCode.Space)) boost = true;
#endif
            if (StickMag > 0.12f) { TargetAngle = Mathf.Atan2(StickDir.y, StickDir.x) * Mathf.Rad2Deg; HasTarget = true; }
            Boost = boost;
        }
        public static bool Boost;
    }

    /// <summary>Floating virtual joystick: touch anywhere on the left half; multi-touch safe (uses pointer events per finger).</summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform ring, knob; int pointerId = int.MinValue; Vector2 center; RectTransform area;
        float Radius => 100f / Mathf.Max(0.5f, Settings.Sensitivity);

        void Awake() { area = (RectTransform)transform; }
        public void OnPointerDown(PointerEventData e)
        {
            if (pointerId != int.MinValue) return; pointerId = e.pointerId;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out center);
            ring.gameObject.SetActive(true); ring.anchoredPosition = center; knob.anchoredPosition = center; Apply(e);
        }
        public void OnDrag(PointerEventData e) { if (e.pointerId == pointerId) Apply(e); }
        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointerId) return; pointerId = int.MinValue; LocalInput.StickMag = 0; ring.gameObject.SetActive(false);
        }
        void Apply(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var p);
            Vector2 d = p - center; float m = d.magnitude; LocalInput.StickMag = Mathf.Clamp01(m / Radius);
            if (m > 1f) LocalInput.StickDir = d / m;
            knob.anchoredPosition = center + Vector2.ClampMagnitude(d, 70f);
        }
        void OnDisable() { LocalInput.StickMag = 0; pointerId = int.MinValue; }
    }

    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        int id = int.MinValue;
        public void OnPointerDown(PointerEventData e) { id = e.pointerId; LocalInput.BoostHeld = true; AudioManager.I?.Play("boost"); }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId == id) { LocalInput.BoostHeld = false; id = int.MinValue; } }
        void OnDisable() { LocalInput.BoostHeld = false; id = int.MinValue; }
    }
}
