using System;

namespace Pindorama.Net
{
    [Serializable]
    public class HealthResponse
    {
        public string map;
        public int seed;
        public int version;
        public int limit;
        public int online;
        public bool maintenance;
        public string siege;
    }

    [Serializable]
    public class ErrorResponse
    {
        public string error;
    }

    [Serializable]
    public class CharacterProfile
    {
        public string name;
        public int sex;
    }

    [Serializable]
    public class Progression
    {
        public int writer;
        public int level;
    }

    [Serializable]
    public class VerifiedAccount
    {
        public string id;
        public string name;
        public bool ok;
        public CharacterProfile character;
    }

    [Serializable]
    public class JoinResponse
    {
        public string id;
        public string name;
        public float[] position;
        public float yaw;
        public string map;
        public int seed;
        public CharacterProfile character;
        public Progression progression;
    }

    [Serializable]
    public class SpawnResponse
    {
        public float[] position;
    }

    [Serializable]
    public class PeerSnapshot
    {
        public string id;
        public string name;
        public string clan;
        public float x;
        public float y;
        public float z;
        public float yaw;
        public int model;
        public float forward;
        public float side;
        public int ground;
        public int crouch;
        public float hp;
        public float maxHp;
        public int combat;
        public int level;
        public float age;
        public long poseAt;
        public int attackSeq;
        public int attackLayer;
        public int attackState;
        public float attackPhase;
        public int mount;
        public int mounted;
    }

    [Serializable]
    public class StateSnapshot
    {
        public float[] position;
        public float yaw;
        public string combatClan;
        public long chatSeq;
        public PeerSnapshot[] players;
        public bool deferred;
    }

    [Serializable]
    public class ChatMessage
    {
        public long id;
        public string channel;
        public string clan;
        public string sender;
        public string senderName;
        public int level;
        public int sex;
        public string text;
        public double at;
    }

    [Serializable]
    public class ChatSendResponse
    {
        public bool ok;
        public ChatMessage message;
    }

    [Serializable]
    public class ChatMessagesResponse
    {
        public ChatMessage[] messages;
        public string clan;
        public string clanName;
    }

    [Serializable]
    public class GoogleStartResponse
    {
        public string ticket;
        public string url;
    }

    [Serializable]
    public class GooglePollResponse
    {
        public bool pending;
        public string id;
        public string token;
        public string error;
    }

    [Serializable]
    public class Encounter
    {
        public string id;
        public int level;
        public float health, max_health, x, y, z, yaw;
    }

    [Serializable]
    public class Encounters
    {
        public Encounter[] monsters;
    }

    public class MovePayload
    {
        public float x;
        public float y;
        public float z;
        public float yaw;
        public int model = 1;
        public float forward;
        public float side;
        public int ground = 1;
        public int crouch;
        public float hp = 100f;
        public float maxHp = 100f;
        public int combat;
        public int attackSeq;
        public int attackLayer;
        public int attackState;
        public float attackPhase;
    }

    public struct ApiResult<T>
    {
        public bool ok;
        public long status;
        public T data;
        public string error;
        public float elapsedMs;
    }
}
