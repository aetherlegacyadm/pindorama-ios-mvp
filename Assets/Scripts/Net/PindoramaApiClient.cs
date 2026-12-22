using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Pindorama.Config;
using UnityEngine;
using UnityEngine.Networking;

namespace Pindorama.Net
{
    public class PindoramaApiClient
    {
        public string Origin { get; private set; }
        public string Token { get; private set; }
        public string PlayerId { get; private set; }
        public string PlayerName { get; private set; }

        public PindoramaApiClient(string origin, string token = null, string playerId = null, string playerName = null)
        {
            SetOrigin(origin);
            Token = token ?? string.Empty;
            PlayerId = playerId ?? string.Empty;
            PlayerName = playerName ?? string.Empty;
        }

        public void SetOrigin(string origin)
        {
            var trimmed = (origin ?? string.Empty).Trim().TrimEnd('/');
            Origin = string.IsNullOrEmpty(trimmed) ? PindoramaConfig.DefaultServerOrigin : trimmed;
        }

        public void SetSession(string token, string playerId, string playerName)
        {
            Token = token ?? string.Empty;
            PlayerId = playerId ?? string.Empty;
            PlayerName = playerName ?? string.Empty;
        }

        public void ClearSession()
        {
            Token = string.Empty;
            PlayerId = string.Empty;
        }

        public IEnumerator GetHealth(Action<ApiResult<HealthResponse>> done)
        {
            yield return SendGet("/health", done);
        }

        public IEnumerator Enroll(string name, string joinCode, Action<ApiResult<EnrollResponse>> done)
        {
            var form = new Dictionary<string, string>
            {
                { "version", PindoramaConfig.ProtocolVersion.ToString() },
                { "seed", PindoramaConfig.WorldSeed.ToString() },
                { "name", name ?? string.Empty },
            };
            yield return SendPost("/enroll", form, done, joinCode: joinCode);
        }

        public IEnumerator StartGoogleLogin(string name, Action<ApiResult<GoogleStartResponse>> done)
        {
            var form = new Dictionary<string, string>
            {
                { "version", PindoramaConfig.ProtocolVersion.ToString() },
                { "seed", PindoramaConfig.WorldSeed.ToString() },
                { "name", name ?? "Viajante" },
            };
            yield return SendPost("/auth/google/start", form, done);
        }

        public IEnumerator PollGoogleLogin(string ticket, Action<ApiResult<GooglePollResponse>> done)
        {
            var form = new Dictionary<string, string>
            {
                { "version", PindoramaConfig.ProtocolVersion.ToString() },
                { "seed", PindoramaConfig.WorldSeed.ToString() },
                { "ticket", ticket ?? string.Empty },
            };
            yield return SendPost("/auth/google/poll", form, done);
        }

        public IEnumerator Join(Action<ApiResult<JoinResponse>> done)
        {
            var form = new Dictionary<string, string>
            {
                { "version", PindoramaConfig.ProtocolVersion.ToString() },
                { "seed", PindoramaConfig.WorldSeed.ToString() },
            };
            yield return SendPost("/join", form, done);
        }

        public IEnumerator Spawn(string zone, Action<ApiResult<SpawnResponse>> done)
        {
            var form = new Dictionary<string, string>
            {
                { "zone", string.IsNullOrEmpty(zone) ? PindoramaConfig.SpawnZone : zone },
            };
            yield return SendPost("/spawn", form, done);
        }

        public IEnumerator Move(MovePayload payload, Action<ApiResult<StateSnapshot>> done)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var form = new Dictionary<string, string>
            {
                { "x", payload.x.ToString("0.000", inv) },
                { "y", payload.y.ToString("0.000", inv) },
                { "z", payload.z.ToString("0.000", inv) },
                { "yaw", payload.yaw.ToString("0.0", inv) },
                { "model", payload.model.ToString() },
                { "forward", payload.forward.ToString("0.00", inv) },
                { "side", payload.side.ToString("0.00", inv) },
                { "ground", payload.ground.ToString() },
                { "crouch", payload.crouch.ToString() },
                { "hp", payload.hp.ToString("0.0", inv) },
                { "maxHp", payload.maxHp.ToString("0.0", inv) },
                { "combat", payload.combat.ToString() },
            };
            if (payload.attackSeq > 0)
            {
                form["attackSeq"] = payload.attackSeq.ToString();
                form["attackLayer"] = payload.attackLayer.ToString();
                form["attackState"] = payload.attackState.ToString();
                form["attackPhase"] = payload.attackPhase.ToString("0.00", inv);
            }
            yield return SendPost("/move", form, done);
        }

        public IEnumerator State(Action<ApiResult<StateSnapshot>> done)
        {
            yield return SendPost("/state", new Dictionary<string, string>(), done);
        }

        public IEnumerator SendChat(string channel, string message, Action<ApiResult<ChatSendResponse>> done)
        {
            var form = new Dictionary<string, string>
            {
                { "channel", channel == "clan" ? "clan" : "global" },
                { "message", message ?? string.Empty },
            };
            yield return SendPost("/chat/send", form, done);
        }

        public IEnumerator FetchChatMessages(long afterId, Action<ApiResult<ChatMessagesResponse>> done)
        {
            var form = new Dictionary<string, string>
            {
                { "after", Math.Max(0, afterId).ToString() },
            };
            yield return SendPost("/chat/messages", form, done);
        }

        public IEnumerator Logout(Action<ApiResult<ErrorResponse>> done)
        {
            yield return SendPost("/logout", new Dictionary<string, string>(), done);
        }

        private IEnumerator SendGet<T>(string path, Action<ApiResult<T>> done)
        {
            var started = Time.realtimeSinceStartup;
            using (var req = UnityWebRequest.Get(Origin + path))
            {
                req.timeout = 8;
                yield return req.SendWebRequest();
                done?.Invoke(ParseResponse<T>(req, (Time.realtimeSinceStartup - started) * 1000f));
            }
        }

        private IEnumerator SendPost<T>(string path, Dictionary<string, string> form, Action<ApiResult<T>> done, string joinCode = null)
        {
            var started = Time.realtimeSinceStartup;
            var body = EncodeForm(form);
            var bytes = Encoding.UTF8.GetBytes(body);
            using (var req = new UnityWebRequest(Origin + path, UnityWebRequest.kHttpVerbPOST))
            {
                req.uploadHandler = new UploadHandlerRaw(bytes);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.timeout = 8;
                req.SetRequestHeader("Content-Type", "application/x-www-form-urlencoded");
                if (!string.IsNullOrEmpty(Token))
                {
                    req.SetRequestHeader("Authorization", "Bearer " + Token);
                }
                if (!string.IsNullOrEmpty(joinCode))
                {
                    req.SetRequestHeader("X-LAN-Pair", joinCode.Trim());
                }
                yield return req.SendWebRequest();
                done?.Invoke(ParseResponse<T>(req, (Time.realtimeSinceStartup - started) * 1000f));
            }
        }

        private static string EncodeForm(Dictionary<string, string> fields)
        {
            var sb = new StringBuilder();
            var first = true;
            foreach (var pair in fields)
            {
                if (!first) sb.Append('&');
                first = false;
                sb.Append(UnityWebRequest.EscapeURL(pair.Key));
                sb.Append('=');
                sb.Append(UnityWebRequest.EscapeURL(pair.Value ?? string.Empty));
            }
            return sb.ToString();
        }

        private static ApiResult<T> ParseResponse<T>(UnityWebRequest req, float elapsedMs)
        {
            var result = new ApiResult<T>
            {
                status = req.responseCode,
                elapsedMs = elapsedMs,
            };
            var text = req.downloadHandler != null ? req.downloadHandler.text : string.Empty;
            if (req.result != UnityWebRequest.Result.Success)
            {
                result.ok = false;
                result.error = ExtractError(text, req.error);
                return result;
            }
            try
            {
                result.data = JsonUtility.FromJson<T>(string.IsNullOrEmpty(text) ? "{}" : text);
                result.ok = true;
            }
            catch (Exception ex)
            {
                result.ok = false;
                result.error = "Resposta inválida do servidor: " + ex.Message;
            }
            return result;
        }

        private static string ExtractError(string body, string fallback)
        {
            if (!string.IsNullOrEmpty(body) && body.TrimStart().StartsWith("{"))
            {
                try
                {
                    var err = JsonUtility.FromJson<ErrorResponse>(body);
                    if (err != null && !string.IsNullOrEmpty(err.error)) return err.error;
                }
                catch { }
            }
            return string.IsNullOrEmpty(fallback) ? "Falha de conexão." : fallback;
        }
    }
}
