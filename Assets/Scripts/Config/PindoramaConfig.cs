using System;

namespace Pindorama.Config
{
    public static class PindoramaConfig
    {
        public const string DefaultServerOrigin = "https://war-of-pindorama.aetherlegacyidle.com.br:17779";
        public const string MapId = "pindorama-01";
        public const int WorldSeed = -927695427;
        public const int ProtocolVersion = 1;
        public const int PlayerLimit = 50;
        public const string SpawnZone = "vila-inicial";
        public const string BundleIdentifier = "br.com.aetherlegacy.pindorama.ios";
        public const string DisplayName = "War of Pindorama";
        public const string AppVersion = "0.1.2";
        public const string BuildNumber = "3";
        public const float MoveSendIntervalMoving = 0.06f;
        public const float MoveSendIntervalIdle = 0.35f;
        public const float StatePollInterval = 0.25f;
        public const float HealthPollInterval = 5.0f;

        // Spawn coordinates matching LAN/server/__main__.py SPAWNS["vila-inicial"].
        public const float SpawnX = -10.7809076f;
        public const float SpawnY = 38.3457794f;
        public const float SpawnZ = -47.4633484f;

        public const string PrefServerOrigin = "pindorama_server_origin";
        public const string PrefAuthToken = "pindorama_auth_token";
        public const string PrefPlayerName = "pindorama_player_name";
        public const string PrefPlayerId = "pindorama_player_id";
    }
}
