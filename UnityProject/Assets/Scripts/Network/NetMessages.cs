using System;
using Unity.Collections;
using Unity.Netcode;

namespace WormArena.Network
{
    public static class Msg
    {
        // client -> server
        public const string Input = "in", Ready = "ready", Start = "start", Respawn = "respawn", Chat = "chat", Ping = "ping";
        // server -> client
        public const string Welcome = "welcome", Roster = "roster", State = "state", Snap = "snap",
            FoodFull = "foodfull", FoodAdd = "foodadd", FoodRem = "foodrem", Evt = "evt", Ate = "ate",
            Result = "result", ChatOut = "chatout", Pong = "pong";

        public static FastBufferWriter Writer(int capacity) => new FastBufferWriter(capacity, Allocator.Temp);
    }

    public enum RoomPhase : byte { Lobby = 0, Countdown = 1, Running = 2, Ended = 3 }

    [Serializable] public class ConnectPayload { public string ticket; public string roomCode; }
    [Serializable] public class Welcome { public int wormId; public string roomCode; public bool isPrivate; public int maxPlayers; public float arenaW, arenaH; public int matchSeconds; }
    [Serializable] public class PlayerInfo { public int wormId; public string name; public int skin; public bool ready; public bool owner; }
    [Serializable] public class RosterMsg { public PlayerInfo[] players; }
    [Serializable] public class StateMsg { public int phase; public float timeLeft; public int players; }
    [Serializable] public class ResultRow { public int wormId; public string name; public int score; public int kills; public int length; public int rank; }
    [Serializable] public class ResultMsg { public ResultRow[] rows; public int duration; public bool rewarded; }

    // Snapshot flag bits
    public static class SnapFlags { public const byte Alive = 1, Boost = 2, Protected = 4; }
}
