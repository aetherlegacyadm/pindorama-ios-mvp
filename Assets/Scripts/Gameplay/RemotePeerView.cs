using Pindorama.Net;
using Pindorama.World;
using UnityEngine;
using UnityEngine.UI;

namespace Pindorama.Gameplay
{
    public class RemotePeerView : MonoBehaviour
    {
        public string PeerId { get; private set; }
        public Vector3 TargetPosition { get; private set; }
        public float TargetYaw { get; private set; }

        private Vector3 _velocity;
        private float _sampleAt;
        private long _lastPoseAt;
        private float _maxLead;
        private Transform _body;
        private ScoutView _scout;
        private Transform _hudCanvas;
        private Text _nameLabel;
        private Image _hpFill;
        private float _maxHp;
        private int _lastAttackSeq;
        private float _flashUntil;
        private Renderer _bodyRenderer;
        private Color _baseColor = new Color(0.24f, 0.62f, 0.90f);

        public void Initialize(PeerSnapshot snap, Font font, bool monster = false)
        {
            if (monster) _baseColor = new Color(0.82f, 0.22f, 0.12f);
            PeerId = snap.id;
            name = "Peer_" + snap.name;
            TargetPosition = new Vector3(snap.x, snap.y, snap.z);
            TargetYaw = snap.yaw;
            transform.position = TargetPosition;
            transform.rotation = Quaternion.Euler(0f, snap.yaw, 0f);
            _sampleAt = Time.realtimeSinceStartup;
            _lastPoseAt = snap.poseAt;

            if (!monster) _scout = new ScoutView(transform, _baseColor);
            else
            {
                var bodyGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                bodyGo.name = "Body";
                bodyGo.transform.SetParent(transform, false);
                bodyGo.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                bodyGo.transform.localScale = new Vector3(0.75f, 0.95f, 0.75f);
                _body = bodyGo.transform;
                _bodyRenderer = bodyGo.GetComponent<Renderer>();
                Map0GroundBuilder.ApplyColorMaterial(_bodyRenderer, _baseColor);
                var col = bodyGo.GetComponent<CapsuleCollider>();
                if (col != null) Destroy(col);
            }

            BuildOverheadHud(font);
            ApplySnapshot(snap, 0.02f);
        }

        public void ApplySnapshot(PeerSnapshot snap, float oneWaySec)
        {
            var now = Time.realtimeSinceStartup;
            var point = new Vector3(snap.x, snap.y, snap.z);
            if (snap.poseAt > 0 && snap.poseAt < _lastPoseAt) return;
            var dt = _lastPoseAt > 0 && snap.poseAt > _lastPoseAt
                ? (snap.poseAt - _lastPoseAt) / 1000f
                : Mathf.Max(0f, now - _sampleAt);

            var delta = point - TargetPosition;
            var moving = Mathf.Abs(snap.forward) + Mathf.Abs(snap.side) > 0.05f;
            if (snap.poseAt != _lastPoseAt)
            {
                if (dt < 0.02f || dt > 1.2f || delta.sqrMagnitude > 64f || (snap.ground == 1 && !moving && delta.sqrMagnitude < 0.0004f))
                {
                    _velocity = Vector3.zero;
                    _maxLead = 0f;
                }
                else
                {
                    var scale = 0.8f / Mathf.Max(dt, delta.magnitude / 24f);
                    var rawVel = delta * scale;
                    _velocity = Vector3.Dot(delta, _velocity) < 0f ? rawVel : rawVel + _velocity * 0.2f;
                    var horiz = new Vector2(_velocity.x, _velocity.z).magnitude;
                    _maxLead = Mathf.Min(0.26f, 2.2f / Mathf.Max(horiz, 1f), 0.65f / Mathf.Max(Mathf.Abs(_velocity.y), 1f));
                }
                TargetPosition = point;
                _sampleAt = now - Mathf.Clamp(snap.age + oneWaySec, 0f, 0.25f);
                _lastPoseAt = snap.poseAt;
            }
            TargetYaw = snap.yaw;

            _scout?.Pose(moving, snap.crouch == 1, snap.ground == 0, snap.mounted == 1);
            if (_body != null)
            {
                var scaleY = snap.crouch == 1 ? 0.65f : 0.95f;
                _body.localScale = new Vector3(0.75f, scaleY, 0.75f);
                _body.localPosition = new Vector3(0f, snap.mounted == 1 ? 1.80f : scaleY, 0f);
            }

            if (snap.attackSeq > 0 && snap.attackSeq != _lastAttackSeq)
            {
                _lastAttackSeq = snap.attackSeq;
                _flashUntil = now + 0.28f;
            }

            if (_nameLabel != null)
            {
                var lv = Mathf.Max(1, snap.level);
                _nameLabel.text = "Nv." + lv + " " + (snap.name ?? "Jogador");
            }
            if (_hpFill != null)
            {
                _maxHp = Mathf.Max(1f, snap.maxHp);
                SetHealth(snap.hp);
            }
        }

        public void SetHealth(float hp)
        {
            _hpFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(hp / _maxHp), 1f);
            _hpFill.enabled = hp > 0;
        }

        private void Update()
        {
            var now = Time.realtimeSinceStartup;
            var age = Mathf.Max(0f, now - _sampleAt) + 0.025f;
            var tail = Mathf.Clamp(age - 0.18f, 0f, 0.14f);
            var lead = Mathf.Min(_maxLead, Mathf.Min(age, 0.18f) + tail * (1f - tail / 0.28f));
            var goal = TargetPosition + _velocity * lead;

            var dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.1f);
            var posFactor = 1f - Mathf.Exp(-32f * dt);
            var rotFactor = 1f - Mathf.Exp(-28f * dt);
            if ((goal - transform.position).sqrMagnitude > 64f)
                transform.position = TargetPosition;
            else
                transform.position = Vector3.Lerp(transform.position, goal, posFactor);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, TargetYaw, 0f), rotFactor);

            _scout?.Animate(now, _flashUntil);
            if (_bodyRenderer != null && _bodyRenderer.sharedMaterial != null)
            {
                _bodyRenderer.sharedMaterial.color = now < _flashUntil ? new Color(1f, 0.65f, 0.20f) : _baseColor;
            }
            if (_hudCanvas != null && Camera.main != null)
            {
                _hudCanvas.LookAt(_hudCanvas.position + Camera.main.transform.forward);
            }
        }

        private void OnDestroy()
        {
            _scout?.Dispose();
            if (_bodyRenderer != null) Destroy(_bodyRenderer.sharedMaterial);
        }

        private void BuildOverheadHud(Font font)
        {
            var go = new GameObject("OverheadHud", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            go.transform.localScale = Vector3.one * 0.01f;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(220f, 64f);
            _hudCanvas = go.transform;

            var labelGo = new GameObject("Name", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(rt, false);
            var lRt = labelGo.GetComponent<RectTransform>();
            lRt.anchoredPosition = new Vector2(0f, 12f);
            lRt.sizeDelta = new Vector2(220f, 28f);
            _nameLabel = labelGo.GetComponent<Text>();
            _nameLabel.supportRichText = false;
            _nameLabel.font = font;
            _nameLabel.alignment = TextAnchor.MiddleCenter;
            _nameLabel.fontSize = 18;
            _nameLabel.color = Color.white;

            var bgGo = new GameObject("HpBg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(rt, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchoredPosition = new Vector2(0f, -12f);
            bgRt.sizeDelta = new Vector2(150f, 14f);
            bgGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.65f);

            var fillGo = new GameObject("HpFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(bgRt, false);
            var fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = new Vector2(2f, 2f);
            fRt.offsetMax = new Vector2(-2f, -2f);
            _hpFill = fillGo.GetComponent<Image>();
            _hpFill.color = new Color(0.28f, 0.85f, 0.36f);
            _hpFill.type = Image.Type.Filled;
            _hpFill.fillMethod = Image.FillMethod.Horizontal;
            _hpFill.fillAmount = 1f;
        }
    }
}
