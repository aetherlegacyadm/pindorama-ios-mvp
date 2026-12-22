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
        private InputField _serverInput;
        private InputField _nameInput;
        private InputField _pairCodeInput;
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
        private int _attackSeq;
        private float _lastLatencyMs;
        private long _lastChatSeq;
        private long _lastChatId;
        private bool _inWorld;
        private bool _moveInFlight;
        private bool _stateInFlight;
        private float _nextMoveAt;
        private float _nextStateAt;
        private float _nextHealthAt;
        private float _fpsSmooth = 60f;
        private string _bootError = string.Empty;
        private string _googleTicket = string.Empty;
        private bool _googlePolling;
        private float _nextGooglePollAt;
        private Coroutine _googlePollCoroutine;
        private readonly List<string> _chatLines = new List<string>();
        private readonly Dictionary<string, RemotePeerView> _peers = new Dictionary<string, RemotePeerView>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindFirstObjectByType<PindoramaBootstrap>() != null) return;
            var go = new GameObject("PindoramaBootstrap");
            DontDestroyOnLoad(go);
            go.AddComponent<PindoramaBootstrap>();
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _font = ResolveFont();
            var savedOrigin = PlayerPrefs.GetString(PindoramaConfig.PrefServerOrigin, PindoramaConfig.DefaultServerOrigin);
            var savedToken = PlayerPrefs.GetString(PindoramaConfig.PrefAuthToken, string.Empty);
            var savedId = PlayerPrefs.GetString(PindoramaConfig.PrefPlayerId, string.Empty);
            var savedName = PlayerPrefs.GetString(PindoramaConfig.PrefPlayerName, "ViajanteIOS");
            _api = new PindoramaApiClient(savedOrigin, savedToken, savedId, savedName);

            RunBootStep("EventSystem", EnsureEventSystem);
            RunBootStep("Camera/Luz", EnsureLightingAndCamera);
            RunBootStep("Mundo", () => Map0GroundBuilder.BuildWorld());
            RunBootStep("Jogador", BuildLocalPlayer);
            RunBootStep("Interface", BuildUi);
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
            if (FindFirstObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        private void EnsureLightingAndCamera()
        {
            var sun = FindFirstObjectByType<Light>();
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

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "LocalBody";
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            body.transform.localScale = new Vector3(0.75f, 0.95f, 0.75f);
            var col = body.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Map0GroundBuilder.ApplyColorMaterial(body.GetComponent<Renderer>(), new Color(0.95f, 0.78f, 0.32f));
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

            _serverInput = MakeInput(cRt, "Origem HTTPS do servidor", _api.Origin, new Vector2(0f, 90f), new Vector2(480f, 44f));
            _nameInput = MakeInput(cRt, "Nome do personagem (novo perfil)", _api.PlayerName, new Vector2(0f, 34f), new Vector2(480f, 44f));
            _pairCodeInput = MakeInput(cRt, "Código LAN (apenas servidor local HTTP)", "", new Vector2(0f, -22f), new Vector2(480f, 42f));

            MakeActionButton(cRt, "Entrar com Google", new Vector2(0f, -86f), new Vector2(320f, 50f),
                new Color(0.20f, 0.48f, 0.86f), () => StartCoroutine(StartGoogleBrowserCoroutine()));
            MakeActionButton(cRt, "Entrar no Servidor", new Vector2(-88f, -144f), new Vector2(210f, 44f),
                new Color(0.18f, 0.58f, 0.34f), () => StartCoroutine(ConnectAndEnterCoroutine()));
            MakeActionButton(cRt, "Trocar Conta", new Vector2(126f, -144f), new Vector2(160f, 44f),
                new Color(0.42f, 0.34f, 0.22f), () => ResetSavedSession());

            _statusText = MakeText(cRt,
                string.IsNullOrEmpty(_api.Token) ? "Use Entrar com Google para conectar." : "Sessão salva encontrada. Toque em Entrar no Servidor.",
                new Vector2(0f, -200f), new Vector2(520f, 44f), 16, TextAnchor.MiddleCenter);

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
                if (!_inWorld && _serverInput != null)
                {
                    _api.SetOrigin(_serverInput.text);
                }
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
            if (!paused && _googlePolling)
            {
                _nextGooglePollAt = 0f;
            }
        }

        private void ResetSavedSession()
        {
            CancelGooglePoll();
            _api.ClearSession();
            PlayerPrefs.DeleteKey(PindoramaConfig.PrefAuthToken);
            PlayerPrefs.DeleteKey(PindoramaConfig.PrefPlayerId);
            PlayerPrefs.Save();
            if (_statusText != null) _statusText.text = "Sessão limpa. Toque em Entrar com Google.";
        }

        private void CancelGooglePoll()
        {
            _googlePolling = false;
            _googleTicket = string.Empty;
            if (_googlePollCoroutine != null)
            {
                StopCoroutine(_googlePollCoroutine);
                _googlePollCoroutine = null;
            }
        }

        private IEnumerator StartGoogleBrowserCoroutine()
        {
            CancelGooglePoll();
            _api.SetOrigin(_serverInput.text);
            var playerName = string.IsNullOrWhiteSpace(_nameInput.text) ? "ViajanteIOS" : _nameInput.text.Trim();
            PlayerPrefs.SetString(PindoramaConfig.PrefServerOrigin, _api.Origin);
            PlayerPrefs.SetString(PindoramaConfig.PrefPlayerName, playerName);
            PlayerPrefs.Save();

            _statusText.text = "Iniciando login Google...";
            ApiResult<GoogleStartResponse> res = default;
            yield return _api.StartGoogleLogin(playerName, r => res = r);
            if (!res.ok || res.data == null || string.IsNullOrEmpty(res.data.url) || string.IsNullOrEmpty(res.data.ticket))
            {
                _statusText.text = "Falha no login Google: " + (res.error ?? "sem resposta");
                yield break;
            }
            _googleTicket = res.data.ticket;
            _statusText.text = "Conclua no navegador e volte para o jogo...";
            Application.OpenURL(res.data.url);
            _googlePollCoroutine = StartCoroutine(PollGoogleCoroutine(_googleTicket, playerName));
        }

        private IEnumerator PollGoogleCoroutine(string ticket, string playerName)
        {
            _googlePolling = true;
            _nextGooglePollAt = Time.realtimeSinceStartup + 1.5f;
            var expiresAt = Time.realtimeSinceStartup + 240f;
            while (_googlePolling && _googleTicket == ticket && Time.realtimeSinceStartup < expiresAt)
            {
                if (Time.realtimeSinceStartup < _nextGooglePollAt)
                {
                    yield return null;
                    continue;
                }
                ApiResult<GooglePollResponse> poll = default;
                yield return _api.PollGoogleLogin(ticket, r => poll = r);
                if (!_googlePolling || _googleTicket != ticket) yield break;

                if (poll.ok && poll.data != null)
                {
                    if (!string.IsNullOrEmpty(poll.data.token))
                    {
                        _googlePolling = false;
                        _googleTicket = string.Empty;
                        _googlePollCoroutine = null;
                        _api.SetSession(poll.data.token, poll.data.id, playerName);
                        PlayerPrefs.SetString(PindoramaConfig.PrefAuthToken, poll.data.token);
                        PlayerPrefs.SetString(PindoramaConfig.PrefPlayerId, poll.data.id);
                        PlayerPrefs.Save();
                        _statusText.text = "Google confirmado! Entrando no mundo...";
                        yield return JoinAndEnterWorldCoroutine();
                        yield break;
                    }
                    if (poll.data.pending)
                    {
                        _nextGooglePollAt = Time.realtimeSinceStartup + 2.0f;
                        continue;
                    }
                }
                else if (poll.status == 400 || poll.status == 403 || poll.status == 410 || poll.status == 503)
                {
                    _googlePolling = false;
                    _googleTicket = string.Empty;
                    _googlePollCoroutine = null;
                    _statusText.text = "Login Google: " + (poll.error ?? "não concluído.");
                    yield break;
                }

                // Tolerate transient pauses while iOS switches back from Chrome/Safari.
                _nextGooglePollAt = Time.realtimeSinceStartup + 2.5f;
            }
            if (_googlePolling && _googleTicket == ticket)
            {
                _googlePolling = false;
                _googleTicket = string.Empty;
                _googlePollCoroutine = null;
                _statusText.text = "Tempo esgotado no login Google. Tente novamente.";
            }
        }

        private IEnumerator ConnectAndEnterCoroutine()
        {
            _api.SetOrigin(_serverInput.text);
            var playerName = string.IsNullOrWhiteSpace(_nameInput.text) ? "ViajanteIOS" : _nameInput.text.Trim();
            var pairCode = _pairCodeInput.text != null ? _pairCodeInput.text.Trim() : string.Empty;
            var isHttps = _api.Origin.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            PlayerPrefs.SetString(PindoramaConfig.PrefServerOrigin, _api.Origin);
            PlayerPrefs.SetString(PindoramaConfig.PrefPlayerName, playerName);

            if (string.IsNullOrEmpty(_api.Token) || !string.IsNullOrEmpty(pairCode))
            {
                if (isHttps && string.IsNullOrEmpty(pairCode))
                {
                    yield return StartGoogleBrowserCoroutine();
                    yield break;
                }
                _statusText.text = "Registrando perfil LAN...";
                ApiResult<EnrollResponse> enroll = default;
                yield return _api.Enroll(playerName, pairCode, r => enroll = r);
                if (!enroll.ok || enroll.data == null || string.IsNullOrEmpty(enroll.data.token))
                {
                    _statusText.text = "Erro ao registrar: " + (enroll.error ?? "informe o código LAN válido");
                    yield break;
                }
                _api.SetSession(enroll.data.token, enroll.data.id, playerName);
                PlayerPrefs.SetString(PindoramaConfig.PrefAuthToken, enroll.data.token);
                PlayerPrefs.SetString(PindoramaConfig.PrefPlayerId, enroll.data.id);
                PlayerPrefs.Save();
            }

            yield return JoinAndEnterWorldCoroutine();
        }

        private IEnumerator JoinAndEnterWorldCoroutine()
        {
            _statusText.text = "Entrando no mundo...";
            ApiResult<JoinResponse> join = default;
            yield return _api.Join(r => join = r);
            if (!join.ok || join.data == null)
            {
                if (join.status == 401 || join.status == 403)
                {
                    ResetSavedSession();
                    _statusText.text = "Sessão expirada. Entre com Google novamente.";
                }
                else
                {
                    _statusText.text = "Falha em /join: " + (join.error ?? "tente novamente");
                }
                yield break;
            }
            if (!string.IsNullOrEmpty(join.data.name))
            {
                _api.SetSession(_api.Token, join.data.id ?? _api.PlayerId, join.data.name);
                PlayerPrefs.SetString(PindoramaConfig.PrefPlayerName, join.data.name);
                PlayerPrefs.Save();
            }

            Vector3 spawnPos;
            if (join.data.position != null && join.data.position.Length == 3)
            {
                spawnPos = new Vector3(join.data.position[0], join.data.position[1], join.data.position[2]);
            }
            else
            {
                ApiResult<SpawnResponse> sp = default;
                yield return _api.Spawn(PindoramaConfig.SpawnZone, r => sp = r);
                if (!sp.ok || sp.data == null || sp.data.position == null || sp.data.position.Length != 3)
                {
                    _statusText.text = "Falha em /spawn: " + (sp.error ?? "erro");
                    yield break;
                }
                spawnPos = new Vector3(sp.data.position[0], sp.data.position[1], sp.data.position[2]);
            }

            _player.enabled = false;
            _player.transform.position = spawnPos;
            _player.enabled = true;
            _inWorld = true;
            _loginPanel.SetActive(false);
            _hudPanel.SetActive(true);
            _statusText.text = string.Empty;
            StartCoroutine(FetchChatCoroutine(0));
        }

        private IEnumerator LogoutCoroutine()
        {
            CancelGooglePoll();
            if (_inWorld)
            {
                yield return _api.Logout(_ => { });
            }
            _inWorld = false;
            foreach (var kv in _peers)
            {
                if (kv.Value != null) Destroy(kv.Value.gameObject);
            }
            _peers.Clear();
            _hudPanel.SetActive(false);
            _loginPanel.SetActive(true);
            _statusText.text = "Sessão encerrada.";
        }

        private IEnumerator SendChatCoroutine()
        {
            var msg = _chatInput.text != null ? _chatInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(msg)) yield break;
            _chatInput.text = string.Empty;
            ApiResult<ChatSendResponse> res = default;
            yield return _api.SendChat("global", msg, r => res = r);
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
            ApiResult<ChatMessagesResponse> res = default;
            yield return _api.FetchChatMessages(afterId, r => res = r);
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

        private void Update()
        {
            _fpsSmooth = Mathf.Lerp(_fpsSmooth, 1f / Mathf.Max(0.001f, Time.unscaledDeltaTime), 0.1f);
            if (!_inWorld || _player == null) return;

            var look = _controls.ConsumeLookDelta();
            _camYaw += look.x * 0.22f;
            _camPitch = Mathf.Clamp(_camPitch - look.y * 0.16f, -15f, 65f);

            var moveInput = _controls.MoveInput;
            var yawRot = Quaternion.Euler(0f, _camYaw, 0f);
            var moveDir = yawRot * new Vector3(moveInput.x, 0f, moveInput.y);
            var moving = moveDir.sqrMagnitude > 0.01f;
            var speed = _controls.CrouchActive ? 2.4f : (_controls.SprintHeld ? 7.2f : 4.6f);

            if (_controls.ConsumeDash() && _dashTimer <= 0f)
            {
                _dashDir = moving ? moveDir.normalized : _player.transform.forward;
                _dashTimer = 0.28f;
                _attackSeq++;
            }
            if (_controls.ConsumeAttack())
            {
                _attackSeq++;
            }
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
            if (_player.transform.position.y < -20f)
            {
                _player.enabled = false;
                _player.transform.position = new Vector3(PindoramaConfig.SpawnX, PindoramaConfig.SpawnY, PindoramaConfig.SpawnZ);
                _player.enabled = true;
                _verticalVel = 0f;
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

            var now = Time.realtimeSinceStartup;
            if (!_moveInFlight && now >= _nextMoveAt)
            {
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
                    attackSeq = _attackSeq,
                    attackLayer = _dashTimer > 0f ? 0 : 1,
                    attackState = _dashTimer > 0f ? -706565624 : 0,
                };
                StartCoroutine(_api.Move(payload, res =>
                {
                    _moveInFlight = false;
                    if (res.ok && res.data != null)
                    {
                        _lastLatencyMs = res.elapsedMs;
                        ApplySnapshot(res.data, res.elapsedMs * 0.0005f);
                    }
                }));
            }
            else if (!_stateInFlight && now >= _nextStateAt)
            {
                _stateInFlight = true;
                _nextStateAt = now + PindoramaConfig.StatePollInterval;
                StartCoroutine(_api.State(res =>
                {
                    _stateInFlight = false;
                    if (res.ok && res.data != null)
                    {
                        _lastLatencyMs = res.elapsedMs;
                        ApplySnapshot(res.data, res.elapsedMs * 0.0005f);
                    }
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
