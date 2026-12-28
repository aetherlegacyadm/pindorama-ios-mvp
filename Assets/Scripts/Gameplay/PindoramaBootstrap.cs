using System;
using System.Collections;
using System.Collections.Generic;
using Pindorama.Config;
using Pindorama.Net;
using Pindorama.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pindorama.Gameplay
{
    public class PindoramaBootstrap : MonoBehaviour
    {
        private PindoramaApiClient _api;
        private Font _font;
        private Canvas _canvas;
        private GameObject _loginPanel;
        private GameObject _hudPanel;
        private GameObject _chatPanel;
        private Text _identity, _combatText;
        private Button _continue, _google;
        private InputField _nameInput;
        private InputField _chatInput;
        private Text _statusText;
        private Text _onlineText;
        private Text _telemetryText;
        private Text _chatLogText;
        private TouchControls _controls;

        private CharacterController _player;
        private Transform _cameraPivot;
        private float _camYaw;
        private float _camPitch = 20f;
        private float _verticalVel;
        private float _dashTimer;
        private Vector3 _dashDir;
        private int _attackSeq, _writer, _sex, _session;
        private float _swingUntil, _nextAttack, _lastAccepted;
        private Vector3 _confirmed;
        private ScoutView _scout;
        private bool _busy, _chatPending;
        private readonly Dictionary<string, RemotePeerView> _monsters = new Dictionary<string, RemotePeerView>();
        private float _lastLatencyMs;
        private long _lastChatSeq;
        private long _lastChatId;
        private bool _inWorld;
        private bool _moveInFlight;
        private float _nextMoveAt;
        private float _fpsSmooth = 60f;
        private string _bootError = string.Empty;
        private bool _googlePolling;
        private float _nextGooglePollAt;
        private readonly List<string> _chatLines = new List<string>();
        private readonly Dictionary<string, RemotePeerView> _peers = new Dictionary<string, RemotePeerView>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindAnyObjectByType<PindoramaBootstrap>() != null) return;
            var go = new GameObject("PindoramaBootstrap");
            DontDestroyOnLoad(go);
            go.AddComponent<PindoramaBootstrap>();
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _font = ResolveFont();
            _api = new PindoramaApiClient();
            SessionStore.Load(_api);
            RunBootStep("EventSystem", EnsureEventSystem);
            RunBootStep("Camera/Luz", EnsureLightingAndCamera);
            RunBootStep("Mundo", () => Map0GroundBuilder.BuildWorld());
            RunBootStep("Jogador", BuildLocalPlayer);
            RunBootStep("Interface", BuildUi);
            if (string.IsNullOrEmpty(_bootError) && _scout != null && _google != null)
                Debug.Log("[PindoramaIOS] Login ready");
            StartCoroutine(CheckHealthCoroutine());
        }

        private void RunBootStep(string label, Action step)
        {
            try
            {
                step();
            }
            catch (Exception ex)
            {
                var line = $"[{label}] {ex.GetType().Name}: {ex.Message}";
                _bootError = string.IsNullOrEmpty(_bootError) ? line : _bootError + "\n" + line;
                Debug.LogError("[PindoramaIOS] Boot error " + line + "\n" + ex.StackTrace);
            }
        }

        private static Font ResolveFont()
        {
            try
            {
                var legacy = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (legacy != null) return legacy;
            }
            catch { }
            try
            {
                var arial = Resources.GetBuiltinResource<Font>("Arial.ttf");
                if (arial != null) return arial;
            }
            catch { }
            try
            {
                return Font.CreateDynamicFontFromOSFont(new[] { "Helvetica", "Arial" }, 16);
            }
            catch { }
            return null;
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(_bootError)) return;
            var style = new GUIStyle(GUI.skin.box)
            {
                fontSize = 18,
                wordWrap = true,
                alignment = TextAnchor.UpperLeft,
            };
            style.normal.textColor = Color.white;
            GUI.Box(new Rect(24f, 24f, Screen.width - 48f, Mathf.Min(260f, Screen.height - 48f)),
                "Erro de inicialização iOS:\n" + _bootError, style);
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        private void EnsureLightingAndCamera()
        {
            var sun = FindAnyObjectByType<Light>();
            if (sun == null)
            {
                var lightGo = new GameObject("DirectionalLight", typeof(Light));
                sun = lightGo.GetComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.15f;
                sun.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            }
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("MainCamera", typeof(Camera), typeof(AudioListener));
                camGo.tag = "MainCamera";
                cam = camGo.GetComponent<Camera>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.46f, 0.68f, 0.90f);
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 300f;
            _cameraPivot = new GameObject("CameraPivot").transform;
            cam.transform.SetParent(_cameraPivot, false);
            cam.transform.localPosition = new Vector3(0f, 1.5f, -7.2f);
            cam.transform.LookAt(_cameraPivot.position + new Vector3(0f, 1.2f, 0f));
        }

        private void BuildLocalPlayer()
        {
            var go = new GameObject("LocalPlayer");
            go.transform.position = new Vector3(PindoramaConfig.SpawnX, PindoramaConfig.SpawnY, PindoramaConfig.SpawnZ);
            _player = go.AddComponent<CharacterController>();
            _player.height = 1.85f;
            _player.radius = 0.38f;
            _player.center = new Vector3(0f, 0.95f, 0f);

            _scout = new ScoutView(go.transform, new Color(0.08f, 0.45f, 0.43f));
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            // Login Panel
            _loginPanel = new GameObject("LoginPanel", typeof(RectTransform), typeof(Image));
            _loginPanel.transform.SetParent(canvasGo.transform, false);
            var lRt = _loginPanel.GetComponent<RectTransform>();
            lRt.anchorMin = Vector2.zero;
            lRt.anchorMax = Vector2.one;
            lRt.offsetMin = Vector2.zero;
            lRt.offsetMax = Vector2.zero;
            var bgTex = Resources.Load<Texture2D>("login_bg");
            var bgImg = _loginPanel.GetComponent<Image>();
            bgImg.color = new Color(0.08f, 0.12f, 0.20f, 0.96f);
            if (bgTex != null)
            {
                try
                {
                    bgImg.sprite = Sprite.Create(bgTex, new Rect(0, 0, bgTex.width, bgTex.height), new Vector2(0.5f, 0.5f));
                    bgImg.color = new Color(1f, 1f, 1f, 0.92f);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[PindoramaIOS] Sprite login_bg falhou: " + ex.Message);
                }
            }

            var card = new GameObject("Card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(_loginPanel.transform, false);
            var cRt = card.GetComponent<RectTransform>();
            cRt.sizeDelta = new Vector2(560f, 456f);
            card.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.14f, 0.90f);

            MakeText(cRt, "Aether Legacy: War of Pindorama (iOS)", new Vector2(0f, 188f), new Vector2(520f, 40f), 24, TextAnchor.MiddleCenter);
            _onlineText = MakeText(cRt, "Servidor: verificando...", new Vector2(0f, 148f), new Vector2(520f, 30f), 18, TextAnchor.MiddleCenter);

            MakeText(cRt, "Use a mesma conta Google do PC ou Android.", new Vector2(0f, 100f), new Vector2(520f, 42f), 19, TextAnchor.MiddleCenter);
            _nameInput = MakeInput(cRt, "Nome opcional, apenas para uma conta nova", "", new Vector2(0f, 52f), new Vector2(474f, 44f));
            _nameInput.characterLimit = 32;
            _google = MakeActionButton(cRt, "Entrar com Google", new Vector2(0f, -8f), new Vector2(474f, 52f),
                new Color(0.20f, 0.48f, 0.86f), () => BeginLogin(true));
            _continue = MakeActionButton(cRt, "Continuar", new Vector2(0f, -69f), new Vector2(474f, 48f),
                new Color(0.18f, 0.58f, 0.34f), () => BeginLogin(false));
            MakeActionButton(cRt, "Cancelar / trocar conta", new Vector2(0f, -122f), new Vector2(270f, 40f),
                new Color(0.22f, 0.30f, 0.40f), ResetSavedSession);
            _statusText = MakeText(cRt, "", new Vector2(0f, -183f), new Vector2(520f, 68f), 16, TextAnchor.MiddleCenter);
            SetBusy(false);
            _statusText.text = _continue.interactable ? "Último acesso com " + _api.PlayerName : "Conclua o login no navegador e volte ao jogo.";

            // In-World HUD Panel
            _hudPanel = new GameObject("HudPanel", typeof(RectTransform));
            _hudPanel.transform.SetParent(canvasGo.transform, false);
            var hRt = _hudPanel.GetComponent<RectTransform>();
            hRt.anchorMin = Vector2.zero;
            hRt.anchorMax = Vector2.one;
            hRt.offsetMin = Vector2.zero;
            hRt.offsetMax = Vector2.zero;
            _controls = _hudPanel.AddComponent<TouchControls>();
            _controls.BuildHud(hRt, _font);
            _controls.OnChatToggle = () => _chatPanel.SetActive(!_chatPanel.activeSelf);

            _identity = MakeText(hRt, "", Vector2.zero, new Vector2(490f, 32f), 19, TextAnchor.MiddleCenter);
            _combatText = MakeText(hRt, "", Vector2.zero, new Vector2(570f, 42f), 16, TextAnchor.MiddleCenter);
            foreach (var label in new[] {_identity, _combatText})
            {
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                label.rectTransform.anchoredPosition = new Vector2(0, label == _identity ? -30f : -65f);
                label.gameObject.AddComponent<Shadow>();
            }
            _telemetryText = MakeText(hRt, "ms -- / fps --", new Vector2(120f, 24f), new Vector2(240f, 32f), 16, TextAnchor.LowerLeft);
            var telRt = _telemetryText.GetComponent<RectTransform>();
            telRt.anchorMin = new Vector2(0f, 0f);
            telRt.anchorMax = new Vector2(0f, 0f);
            telRt.pivot = new Vector2(0f, 0f);
            telRt.anchoredPosition = new Vector2(16f, 12f);

            MakeActionButton(hRt, "Sair", new Vector2(-68f, -34f), new Vector2(104f, 40f),
                new Color(0.55f, 0.18f, 0.18f, 0.85f), () => StartCoroutine(LogoutCoroutine()), new Vector2(1f, 1f));

            // Chat Panel
            _chatPanel = new GameObject("ChatPanel", typeof(RectTransform), typeof(Image));
            _chatPanel.transform.SetParent(hRt, false);
            var chRt = _chatPanel.GetComponent<RectTransform>();
            chRt.anchorMin = new Vector2(0f, 1f);
            chRt.anchorMax = new Vector2(0f, 1f);
            chRt.pivot = new Vector2(0f, 1f);
            chRt.anchoredPosition = new Vector2(16f, -86f);
            chRt.sizeDelta = new Vector2(440f, 220f);
            _chatPanel.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.13f, 0.84f);
            _chatLogText = MakeText(chRt, "[Global] Conectado.", new Vector2(0f, 22f), new Vector2(416f, 152f), 14, TextAnchor.LowerLeft);
            _chatInput = MakeInput(chRt, "Mensagem global...", "", new Vector2(-50f, -80f), new Vector2(316f, 38f));
            MakeActionButton(chRt, "Enviar", new Vector2(160f, -80f), new Vector2(88f, 38f),
                new Color(0.20f, 0.56f, 0.36f), () => StartCoroutine(SendChatCoroutine()));
            _chatPanel.SetActive(false);

            _hudPanel.SetActive(false);
        }

        private IEnumerator CheckHealthCoroutine()
        {
            while (true)
            {
                ApiResult<HealthResponse> res = default;
                yield return _api.GetHealth(r => res = r);
                if (_onlineText != null)
                {
                    if (res.ok && res.data != null)
                    {
                        _lastLatencyMs = res.elapsedMs;
                        var stateLabel = res.data.maintenance ? "Manutenção" : "Online";
                        _onlineText.text = $"{res.data.online:00}/{res.data.limit:00} · {res.data.map} · {stateLabel}";
                    }
                    else
                    {
                        _onlineText.text = "Servidor inacessível (" + (res.error ?? "erro") + ")";
                    }
                }
                yield return new WaitForSeconds(PindoramaConfig.HealthPollInterval);
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && _controls != null) _controls.ResetInputs();
            if (!paused && _googlePolling)
            {
                _nextGooglePollAt = 0f;
            }
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _google.interactable = _nameInput.interactable = !busy;
            _continue.interactable = !busy && !string.IsNullOrEmpty(_api.Token);
        }

        private void ResetSavedSession()
        {
            _session++;
            _googlePolling = false;
            _api.ClearSession();
            SessionStore.Save(_api);
            _nameInput.text = "";
            SetBusy(false);
            _statusText.text = "Escolha a conta no navegador.";
        }

        private void BeginLogin(bool google)
        {
            if (_busy || _inWorld) return;
            SetBusy(true);
            StartCoroutine(Login(++_session, google));
        }

        private IEnumerator Login(int session, bool google)
        {
            try
            {
                var candidate = new PindoramaApiClient();
                if (google)
                {
                    var name = _nameInput.text.Trim();
                    if (name.Length == 1) { _statusText.text = "Use pelo menos duas letras ou deixe o nome vazio."; yield break; }
                    _statusText.text = "Preparando o login Google…";
                    ApiResult<GoogleStartResponse> start = default;
                    yield return candidate.StartGoogleLogin(name, r => start = r);
                    if (session != _session) yield break;
                    if (!start.ok || start.data == null || string.IsNullOrEmpty(start.data.ticket) ||
                        !PindoramaApiClient.IsLoginUrl(start.data.url))
                    {
                        _statusText.text = start.error ?? "O servidor não enviou um login válido.";
                        yield break;
                    }
                    _statusText.text = "Conclua o login no navegador e volte ao jogo.";
                    _googlePolling = true;
                    var expires = Time.realtimeSinceStartup + 300f;
                    _nextGooglePollAt = Time.realtimeSinceStartup + 1.5f;
                    Application.OpenURL(start.data.url);
                    while (session == _session && Time.realtimeSinceStartup < expires)
                    {
                        if (Time.realtimeSinceStartup < _nextGooglePollAt) { yield return null; continue; }
                        ApiResult<GooglePollResponse> poll = default;
                        yield return candidate.PollGoogleLogin(start.data.ticket, r => poll = r);
                        if (session != _session) yield break;
                        if (poll.ok && poll.data != null && !poll.data.pending && !string.IsNullOrEmpty(poll.data.token)
                            && poll.data.id?.Length == 32)
                        {
                            candidate.SetSession(poll.data.token, poll.data.id, "");
                            break;
                        }
                        if (!poll.ok && poll.status >= 400 && poll.status < 500 && poll.status != 429)
                        {
                            _statusText.text = poll.error ?? "Login cancelado.";
                            yield break;
                        }
                        _nextGooglePollAt = Time.realtimeSinceStartup + 2f;
                    }
                    if (session != _session) yield break;
                    _googlePolling = false;
                    if (string.IsNullOrEmpty(candidate.Token)) { _statusText.text = "Login expirado. Entre novamente."; yield break; }
                }
                else candidate.SetSession(_api.Token, _api.PlayerId, _api.PlayerName);

                _statusText.text = "Verificando o personagem…";
                ApiResult<VerifiedAccount> verified = default;
                yield return candidate.Verify(r => verified = r);
                if (session != _session) yield break;
                var profile = verified.data;
                if (!verified.ok || profile == null || !profile.ok || profile.id != candidate.PlayerId)
                {
                    if (!google && verified.status == 401) ResetSavedSession();
                    _statusText.text = verified.error ?? "Não foi possível confirmar esta conta.";
                    yield break;
                }
                candidate.SetSession(candidate.Token, profile.id, profile.name);
                _api = candidate;
                SessionStore.Save(_api);
                _statusText.text = "Entrando com " + profile.name + "…";
                ApiResult<JoinResponse> joined = default;
                yield return candidate.Join(r => joined = r);
                if (session != _session) yield break;
                var world = joined.data;
                if (!joined.ok || world == null || world.id != profile.id || world.map != PindoramaConfig.MapId ||
                    world.seed != PindoramaConfig.WorldSeed || world.progression == null || world.progression.writer <= 0)
                {
                    _statusText.text = joined.error ?? "Personagem ou mundo incompatível.";
                    yield break;
                }
                var position = world.position;
                if (position == null || position.Length == 0)
                {
                    ApiResult<SpawnResponse> spawn = default;
                    yield return candidate.Spawn(PindoramaConfig.SpawnZone, r => spawn = r);
                    if (session != _session) yield break;
                    if (!spawn.ok) { _statusText.text = spawn.error; yield break; }
                    position = spawn.data?.position;
                }
                if (position == null || position.Length != 3) { _statusText.text = "Posição indisponível."; yield break; }
                _writer = world.progression.writer;
                _sex = world.character?.sex == 1 ? 1 : 0;
                _camYaw = world.yaw;
                _player.transform.rotation = Quaternion.Euler(0f, _camYaw, 0f);
                _confirmed = new Vector3(position[0], position[1], position[2]);
                _player.enabled = false;
                Map0GroundBuilder.PrepareLanding(_confirmed);
                PlacePlayer(_confirmed);
                _identity.text = world.name + "   ·   Nv. " + Mathf.Max(1, world.progression.level);
                _combatText.text = "Procurando criaturas próximas…";
                _attackSeq = 0;
                _nextMoveAt = _dashTimer = _swingUntil = _nextAttack = 0;
                _lastAccepted = Time.realtimeSinceStartup;
                _moveInFlight = false;
                _inWorld = true;
                _loginPanel.SetActive(false);
                _hudPanel.SetActive(true);
                StartCoroutine(FetchChatCoroutine(0));
                StartCoroutine(ObserveMonsters(session));
            }
            finally
            {
                if (session == _session) { _googlePolling = false; SetBusy(false); }
            }
        }

        private void PlacePlayer(Vector3 point)
        {
            _player.enabled = false;
            _player.transform.position = point;
            _player.enabled = true;
            _verticalVel = _dashTimer = 0;
        }

        private void LeaveWorld(string message)
        {
            _session++;
            _inWorld = false;
            foreach (var view in _peers.Values) if (view != null) Destroy(view.gameObject);
            foreach (var view in _monsters.Values) if (view != null) Destroy(view.gameObject);
            _peers.Clear();
            _monsters.Clear();
            _chatPanel.SetActive(false);
            _chatInput.text = _chatLogText.text = "";
            _chatLines.Clear();
            _chatPending = false;
            _lastChatId = _lastChatSeq = 0;
            _controls.ResetInputs();
            _hudPanel.SetActive(false);
            _loginPanel.SetActive(true);
            _statusText.text = message;
            SetBusy(false);
        }

        private IEnumerator LogoutCoroutine()
        {
            if (!_inWorld) yield break;
            LeaveWorld("Encerrando sessão…");
            int session = _session;
            SetBusy(true);
            yield return _api.Logout(_ => { });
            if (_session == session) { SetBusy(false); _statusText.text = "Sessão encerrada."; }
        }

        private IEnumerator SendChatCoroutine()
        {
            int session = _session;
            var msg = _chatInput.text != null ? _chatInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(msg)) yield break;
            _chatInput.text = string.Empty;
            ApiResult<ChatSendResponse> res = default;
            yield return _api.SendChat("global", msg, r => res = r);
            if (session != _session) yield break;
            if (!res.ok)
            {
                AppendChat("[Sistema] Erro: " + (res.error ?? "falha ao enviar"));
            }
            else if (res.data != null && res.data.message != null)
            {
                _lastChatId = Math.Max(_lastChatId, res.data.message.id);
                AppendChat($"[Global] {res.data.message.senderName}: {res.data.message.text}");
            }
        }

        private IEnumerator FetchChatCoroutine(long afterId)
        {
            if (_chatPending) yield break;
            _chatPending = true;
            int session = _session;
            ApiResult<ChatMessagesResponse> res = default;
            yield return _api.FetchChatMessages(afterId, r => res = r);
            if (session != _session) yield break;
            _chatPending = false;
            if (!res.ok) _lastChatSeq = _lastChatId;
            if (res.ok && res.data != null && res.data.messages != null)
            {
                foreach (var m in res.data.messages)
                {
                    if (m.id <= _lastChatId) continue;
                    _lastChatId = m.id;
                    var tag = m.channel == "clan" ? "[Clã]" : "[Global]";
                    AppendChat($"{tag} {m.senderName}: {m.text}");
                }
            }
        }

        private void AppendChat(string line)
        {
            _chatLines.Add(line);
            while (_chatLines.Count > 12) _chatLines.RemoveAt(0);
            if (_chatLogText != null) _chatLogText.text = string.Join("\n", _chatLines);
        }

        private IEnumerator ObserveMonsters(int session)
        {
            while (_session == session && _inWorld)
            {
                ApiResult<Encounters> reply = default;
                yield return _api.Nearby(r => reply = r);
                if (_session != session) yield break;
                if (reply.ok && reply.data?.monsters != null)
                {
                    var gone = new HashSet<string>(_monsters.Keys);
                    foreach (var mob in reply.data.monsters)
                    {
                        if (mob.health <= 0 || string.IsNullOrEmpty(mob.id)) continue;
                        var sample = new PeerSnapshot {id=mob.id, name="Criatura", level=mob.level,
                            x=mob.x, y=mob.y, z=mob.z, yaw=mob.yaw, hp=mob.health, maxHp=mob.max_health};
                        gone.Remove(mob.id);
                        if (!_monsters.TryGetValue(mob.id, out var view))
                        {
                            view = new GameObject("Encounter").AddComponent<RemotePeerView>();
                            view.Initialize(sample, _font, true);
                            _monsters.Add(mob.id, view);
                        }
                        else view.ApplySnapshot(sample, 0);
                    }
                    foreach (var id in gone)
                    {
                        Destroy(_monsters[id].gameObject);
                        _monsters.Remove(id);
                    }
                    if (Time.realtimeSinceStartup > _nextAttack + 1)
                        _combatText.text = _monsters.Count == 0 ? "Nenhum encontro ativo por perto" : "Aproxime-se de uma criatura para atacar";
                }
                else _combatText.text = "Aguardando atualização dos encontros…";
                yield return new WaitForSecondsRealtime(1.25f);
            }
        }

        private IEnumerator AttackNearby(int session, int sequence)
        {
            RemotePeerView nearest = null;
            float distance = 2.5f;
            foreach (var view in _monsters.Values)
            {
                var range = Vector3.Distance(_player.transform.position, view.TargetPosition);
                if (range <= distance) { nearest = view; distance = range; }
            }
            if (nearest == null) { _combatText.text = "Nenhuma criatura ao alcance"; yield break; }
            ApiResult<Encounter> hit = default;
            yield return _api.Strike(nearest.PeerId, _writer, sequence, r => hit = r);
            if (session != _session || nearest == null || sequence != _attackSeq) yield break;
            if (!hit.ok || hit.data == null) { _combatText.text = hit.error ?? "Ataque não confirmado."; yield break; }
            nearest.SetHealth(hit.data.health);
            _combatText.text = hit.data.health <= 0 ? "Criatura derrotada" : $"Vida da criatura   {hit.data.health:0}";
        }

        private void Update()
        {
            _fpsSmooth = Mathf.Lerp(_fpsSmooth, 1f / Mathf.Max(0.001f, Time.unscaledDeltaTime), 0.1f);
            if (!_inWorld || _player == null) return;

            var now = Time.realtimeSinceStartup;
            if (now - _lastAccepted > 15f)
            {
                LeaveWorld("Sincronização interrompida. Toque em Continuar para reconectar.");
                return;
            }
            var look = _controls.ConsumeLookDelta();
            _camYaw += look.x * 0.22f;
            _camPitch = Mathf.Clamp(_camPitch - look.y * 0.16f, -15f, 65f);

            var moveInput = _chatInput.isFocused ? Vector2.zero : _controls.MoveInput;
            var yawRot = Quaternion.Euler(0f, _camYaw, 0f);
            var moveDir = yawRot * new Vector3(moveInput.x, 0f, moveInput.y);
            var moving = moveDir.sqrMagnitude > 0.01f;
            var speed = _controls.CrouchActive ? 2.4f : (_controls.SprintHeld ? 7.2f : 4.6f);

            if (_controls.ConsumeDash() && _dashTimer <= 0f && !_chatInput.isFocused)
            {
                _dashDir = moving ? moveDir.normalized : _player.transform.forward;
                _dashTimer = 0.28f;
                _attackSeq++;
                _nextMoveAt = 0;
            }
            if (_controls.ConsumeAttack() && now >= _nextAttack && _dashTimer <= 0 && !_chatInput.isFocused)
            {
                _nextAttack = now + 0.55f;
                _swingUntil = now + 0.32f;
                StartCoroutine(AttackNearby(_session, ++_attackSeq));
            }
            _scout.Pose(moving, _controls.CrouchActive, !_player.isGrounded, false);
            _scout.Animate(now, _swingUntil);
            if (_player.isGrounded)
            {
                _verticalVel = _controls.ConsumeJump() ? 7.2f : -1.0f;
            }
            else
            {
                _verticalVel -= 19.6f * Time.deltaTime;
            }

            Vector3 velocity;
            if (_dashTimer > 0f)
            {
                _dashTimer -= Time.deltaTime;
                velocity = _dashDir * 11.5f;
            }
            else
            {
                velocity = moveDir * speed;
            }
            velocity.y = _verticalVel;
            _player.Move(velocity * Time.deltaTime);
            var here = _player.transform.position;
            if (!Map0GroundBuilder.CanStand(here))
            {
                PlacePlayer(_confirmed);
                _combatText.text = "Limite do terreno disponível no iOS";
            }

            if (moving && _dashTimer <= 0f)
            {
                var targetRot = Quaternion.LookRotation(moveDir.normalized, Vector3.up);
                _player.transform.rotation = Quaternion.Slerp(_player.transform.rotation, targetRot, 14f * Time.deltaTime);
            }

            _cameraPivot.position = _player.transform.position + new Vector3(0f, 1.45f, 0f);
            _cameraPivot.rotation = Quaternion.Euler(_camPitch, _camYaw, 0f);

            if (_telemetryText != null)
            {
                _telemetryText.text = $"ms {Mathf.RoundToInt(_lastLatencyMs)}/fps {Mathf.RoundToInt(_fpsSmooth)}";
            }

            if (!_moveInFlight && now >= _nextMoveAt)
            {
                int session = _session;
                _moveInFlight = true;
                _nextMoveAt = now + (moving || _dashTimer > 0f ? PindoramaConfig.MoveSendIntervalMoving : PindoramaConfig.MoveSendIntervalIdle);
                var payload = new MovePayload
                {
                    x = _player.transform.position.x,
                    y = _player.transform.position.y,
                    z = _player.transform.position.z,
                    yaw = _player.transform.eulerAngles.y,
                    forward = moveInput.y,
                    side = moveInput.x,
                    ground = _player.isGrounded ? 1 : 0,
                    crouch = _controls.CrouchActive ? 1 : 0,
                    model = _sex,
                    attackSeq = _dashTimer > 0f ? _attackSeq : 0,
                    attackLayer = _dashTimer > 0f ? 0 : 1,
                    attackState = _dashTimer > 0f ? -706565624 : 0,
                };
                StartCoroutine(_api.Move(payload, res =>
                {
                    if (session != _session) return;
                    _moveInFlight = false;
                    if (!res.ok || res.data?.position == null || res.data.position.Length != 3)
                    {
                        if (res.status == 401 || res.status == 403)
                            LeaveWorld(res.error ?? "Sessão encerrada. Entre novamente.");
                        else if (res.status == 409 || res.status == 400)
                        {
                            PlacePlayer(_confirmed);
                            _combatText.text = res.error ?? "Movimento recusado.";
                        }
                        else _combatText.text = "Reconectando…";
                        return;
                    }
                    _lastLatencyMs = res.elapsedMs;
                    _lastAccepted = Time.realtimeSinceStartup;
                    var p = res.data.position;
                    _confirmed = new Vector3(p[0], p[1], p[2]);
                    ApplySnapshot(res.data, res.elapsedMs * 0.0005f);
                }));
            }
        }

        private void ApplySnapshot(StateSnapshot snap, float oneWaySec)
        {
            var seen = new HashSet<string>();
            if (snap.players != null)
            {
                foreach (var p in snap.players)
                {
                    if (string.IsNullOrEmpty(p.id)) continue;
                    seen.Add(p.id);
                    if (!_peers.TryGetValue(p.id, out var view) || view == null)
                    {
                        var go = new GameObject("Peer_" + p.id);
                        view = go.AddComponent<RemotePeerView>();
                        view.Initialize(p, _font);
                        _peers[p.id] = view;
                    }
                    else
                    {
                        view.ApplySnapshot(p, oneWaySec);
                    }
                }
            }
            var remove = new List<string>();
            foreach (var kv in _peers)
            {
                if (!seen.Contains(kv.Key)) remove.Add(kv.Key);
            }
            foreach (var id in remove)
            {
                if (_peers[id] != null) Destroy(_peers[id].gameObject);
                _peers.Remove(id);
            }

            if (snap.chatSeq > _lastChatSeq)
            {
                if (_chatPending) return;
                _lastChatSeq = snap.chatSeq;
                StartCoroutine(FetchChatCoroutine(_lastChatId));
            }
        }

        private Text MakeText(RectTransform parent, string text, Vector2 pos, Vector2 size, int fontSize, TextAnchor align)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.supportRichText = false;
            t.raycastTarget = false;
            t.font = _font;
            t.text = text;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = Color.white;
            return t;
        }

        private InputField MakeInput(RectTransform parent, string placeholder, string initial, Vector2 pos, Vector2 size)
        {
            var go = new GameObject("Input", typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = new Color(0.18f, 0.24f, 0.34f, 0.96f);

            var ph = MakeText(rt, placeholder, Vector2.zero, size - new Vector2(20f, 0f), 16, TextAnchor.MiddleLeft);
            ph.color = new Color(0.76f, 0.82f, 0.90f, 0.90f);
            var tx = MakeText(rt, "", Vector2.zero, size - new Vector2(20f, 0f), 16, TextAnchor.MiddleLeft);

            var field = go.GetComponent<InputField>();
            field.textComponent = tx;
            field.placeholder = ph;
            field.text = initial ?? string.Empty;
            return field;
        }

        private Button MakeActionButton(RectTransform parent, string label, Vector2 pos, Vector2 size,
            Color color, Action onClick, Vector2? anchor = null)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            var anc = anchor ?? new Vector2(0.5f, 0.5f);
            rt.anchorMin = anc;
            rt.anchorMax = anc;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            MakeText(rt, label, Vector2.zero, size, 16, TextAnchor.MiddleCenter);
            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }
    }
}
