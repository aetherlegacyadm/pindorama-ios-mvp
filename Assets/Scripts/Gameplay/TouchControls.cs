using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pindorama.Gameplay
{
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform Handle;
        public float MaxRadius = 64f;
        public Vector2 Value { get; private set; }

        private RectTransform _rect;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_rect == null) return;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, eventData.position, eventData.pressEventCamera, out local))
                return;
            var clamped = Vector2.ClampMagnitude(local, MaxRadius);
            Value = clamped / Mathf.Max(1f, MaxRadius);
            if (Handle != null) Handle.anchoredPosition = clamped;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            Value = Vector2.zero;
            if (Handle != null) Handle.anchoredPosition = Vector2.zero;
        }
    }

    public class CameraDragPad : MonoBehaviour, IDragHandler
    {
        public Action<Vector2> OnDelta;

        public void OnDrag(PointerEventData eventData)
        {
            OnDelta?.Invoke(eventData.delta);
        }
    }

    public class TouchControls : MonoBehaviour
    {
        public VirtualJoystick Joystick { get; private set; }
        public Vector2 LookDelta { get; private set; }
        public bool SprintHeld { get; private set; }
        public bool CrouchActive { get; private set; }
        public bool JumpQueued { get; private set; }
        public bool AttackQueued { get; private set; }
        public bool DashQueued { get; private set; }
        public Action OnChatToggle;

        private Vector2 _accumLook;

        public Vector2 MoveInput
        {
            get
            {
                var v = Joystick != null ? Joystick.Value : Vector2.zero;
                if (!Application.isMobilePlatform && v.sqrMagnitude < 0.001f)
                {
                    v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                }
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        public Vector2 ConsumeLookDelta()
        {
            var delta = _accumLook;
            _accumLook = Vector2.zero;
            if (!Application.isMobilePlatform && Input.GetMouseButton(1))
            {
                delta += new Vector2(Input.GetAxis("Mouse X") * 16f, Input.GetAxis("Mouse Y") * 16f);
            }
            return delta;
        }

        public bool ConsumeJump()
        {
            var val = JumpQueued || Input.GetKeyDown(KeyCode.Space);
            JumpQueued = false;
            return val;
        }

        public bool ConsumeAttack()
        {
            var val = AttackQueued || Input.GetKeyDown(KeyCode.J);
            AttackQueued = false;
            return val;
        }

        public bool ConsumeDash()
        {
            var val = DashQueued || (Input.GetKey(KeyCode.LeftShift) && Input.GetKeyDown(KeyCode.Q));
            DashQueued = false;
            return val;
        }

        public void ResetInputs()
        {
            Joystick?.OnPointerUp(null);
            _accumLook = Vector2.zero;
            SprintHeld = CrouchActive = JumpQueued = AttackQueued = DashQueued = false;
        }

        public void BuildHud(RectTransform root, Font font)
        {
            // Right-side invisible camera drag zone behind action buttons.
            var lookGo = new GameObject("LookZone", typeof(RectTransform), typeof(Image), typeof(CameraDragPad));
            lookGo.transform.SetParent(root, false);
            var lookRt = lookGo.GetComponent<RectTransform>();
            lookRt.anchorMin = new Vector2(0.42f, 0f);
            lookRt.anchorMax = new Vector2(1f, 0.85f);
            lookRt.offsetMin = Vector2.zero;
            lookRt.offsetMax = Vector2.zero;
            lookGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            lookGo.GetComponent<CameraDragPad>().OnDelta = d => _accumLook += d;

            // Virtual joystick on bottom-left.
            var baseGo = new GameObject("Joystick", typeof(RectTransform), typeof(Image), typeof(VirtualJoystick));
            baseGo.transform.SetParent(root, false);
            var baseRt = baseGo.GetComponent<RectTransform>();
            baseRt.anchorMin = new Vector2(0f, 0f);
            baseRt.anchorMax = new Vector2(0f, 0f);
            baseRt.pivot = new Vector2(0.5f, 0.5f);
            baseRt.anchoredPosition = new Vector2(145f, 145f);
            baseRt.sizeDelta = new Vector2(168f, 168f);
            baseGo.GetComponent<Image>().color = new Color(0.08f, 0.12f, 0.18f, 0.48f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(baseRt, false);
            var handleRt = handleGo.GetComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(72f, 72f);
            handleGo.GetComponent<Image>().color = new Color(0.86f, 0.94f, 1f, 0.72f);

            Joystick = baseGo.GetComponent<VirtualJoystick>();
            Joystick.Handle = handleRt;
            Joystick.MaxRadius = 60f;

            // Action cluster on bottom-right (basic attack center + surrounding buttons).
            CreateButton(root, font, "Atacar", new Vector2(1f, 0f), new Vector2(-135f, 130f), new Vector2(128f, 128f),
                new Color(0.82f, 0.28f, 0.20f, 0.80f), () => AttackQueued = true);
            CreateButton(root, font, "Pular", new Vector2(1f, 0f), new Vector2(-120f, 270f), new Vector2(88f, 88f),
                new Color(0.18f, 0.46f, 0.74f, 0.78f), () => JumpQueued = true);
            CreateButton(root, font, "Dash", new Vector2(1f, 0f), new Vector2(-260f, 125f), new Vector2(88f, 88f),
                new Color(0.24f, 0.62f, 0.52f, 0.78f), () => DashQueued = true);
            var crouchBtn = CreateButton(root, font, "Agachar", new Vector2(1f, 0f), new Vector2(-240f, 240f), new Vector2(82f, 82f),
                new Color(0.32f, 0.34f, 0.44f, 0.75f), null);
            crouchBtn.onClick.AddListener(() => CrouchActive = !CrouchActive);

            CreateButton(root, font, "Correr", new Vector2(1f, 0f), new Vector2(-345f, 200f), new Vector2(76f, 76f),
                new Color(0.55f, 0.46f, 0.18f, 0.75f), () => SprintHeld = !SprintHeld);

            CreateButton(root, font, "Chat", new Vector2(0f, 1f), new Vector2(96f, -52f), new Vector2(110f, 52f),
                new Color(0.10f, 0.16f, 0.24f, 0.80f), () => OnChatToggle?.Invoke());
        }

        private static Button CreateButton(RectTransform parent, Font font, string label, Vector2 anchor,
            Vector2 pos, Vector2 size, Color bg, Action onClick)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = bg;

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(rt, false);
            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;
            var txt = txtGo.GetComponent<Text>();
            txt.font = font;
            txt.text = label;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.fontSize = 18;

            var btn = go.GetComponent<Button>();
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }
    }
}
