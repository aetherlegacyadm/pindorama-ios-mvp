using System.Runtime.InteropServices;
using System.Text;
using Pindorama.Config;
using UnityEngine;

namespace Pindorama.Net
{
    internal static class SessionStore
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int PindoramaRead([Out] byte[] buffer, int capacity);
        [DllImport("__Internal")] private static extern int PindoramaWrite(string token);
#endif
        internal static void Load(PindoramaApiClient api)
        {
            string token = "";
            var id = PlayerPrefs.GetString(PindoramaConfig.PrefPlayerId, "");
#if UNITY_IOS && !UNITY_EDITOR
            var buffer = new byte[128];
            var length = PindoramaRead(buffer, buffer.Length);
            if (length > 0) token = Encoding.UTF8.GetString(buffer, 0, length);
#endif
            if (token.Length == 0 && PlayerPrefs.GetString(PindoramaConfig.PrefServerOrigin, "") == PindoramaConfig.DefaultServerOrigin)
                token = PlayerPrefs.GetString(PindoramaConfig.PrefAuthToken, "");
            PlayerPrefs.DeleteKey(PindoramaConfig.PrefAuthToken);
            PlayerPrefs.DeleteKey(PindoramaConfig.PrefServerOrigin);
            PlayerPrefs.Save();
            if (id.Length == 32 && token.Length > 0)
                api.SetSession(token, id, PlayerPrefs.GetString(PindoramaConfig.PrefPlayerName, ""));
        }

        internal static void Save(PindoramaApiClient api)
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (PindoramaWrite(api.Token ?? "") != 0 && !string.IsNullOrEmpty(api.Token))
            {
                Debug.LogWarning("Sessão disponível somente até fechar o jogo.");
                PlayerPrefs.DeleteKey(PindoramaConfig.PrefPlayerId);
                PlayerPrefs.DeleteKey(PindoramaConfig.PrefPlayerName);
                PlayerPrefs.Save();
                return;
            }
#endif
            PlayerPrefs.SetString(PindoramaConfig.PrefPlayerId, api.PlayerId ?? "");
            PlayerPrefs.SetString(PindoramaConfig.PrefPlayerName, api.PlayerName ?? "");
            PlayerPrefs.Save();
        }
    }
}
