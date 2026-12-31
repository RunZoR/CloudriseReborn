using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace CloudriseReborn;

/// <summary>The client's end of a connection, also used by <see cref="Bot"/>.</summary>
static partial class SelfTest
{
    internal sealed class Peer(Stream net, CancellationToken stop)
    {
        Xtea _x = null!;
        readonly Oodle.Stream _oodle = new();
        ushort _out, _in;
        readonly List<byte> _buf = [];
        public int Pings, LastType;
        public bool WithMall; // the other tests go through the messages one by one and do not want to meet the shop and the mounts everywhere
        public bool WithBounties; // the same for the bounties on the map

        public bool WithFriends; // the same for the lists of friends and ignored players
        public bool WithTalents; // the list of passives at each entry
        public bool WithThings; // and that of the things for quests
        public bool WithHints; // and the hints for beginners
        public bool WithActivities; // and the quests of the daily and weekly activities
        public bool WithPlates; // what the clients hear of an enemy as soon as it stands there
        public bool WithCalendar; // and the window of the calendar, which opens by itself
        public bool WithTitles; // and the list of titles, which comes with every arrival
        public bool WithElixirs; // and how full the elixirs are
        public bool WithBiographies; // and which of the biographies are open
        const long RowsChange = 523; // what the passives change comes at any moment, the tests of the programs look at it without a client
        public bool WithLight; // and which light a map has
        public bool WithGleaming; // and the gleaming spots in the water

        public async Task Start()
        {
            var h = new byte[64];
            await net.ReadExactlyAsync(h, stop);
            Expect(Hello.Check(h) && BinaryPrimitives.ReadUInt32LittleEndian(h) % 27 == 25 && BinaryPrimitives.ReadUInt32LittleEndian(h.AsSpan(4)) % 27 == 25, "Begrüßung gültig");
            _x = new Xtea(Hello.FoldKey(h, 16));
        }

        public async Task Send(int type, byte[] payload)
        {
            var f = Connection.Frame(type, payload);
            for (int o = 0; o < f.Length; o += 0x800)
            {
                int n = Math.Min(0x800, f.Length - o);
                var c = new byte[n + 2];
                BinaryPrimitives.WriteUInt16LittleEndian(c, (ushort)(n ^ _out));
                Array.Copy(f, o, c, 2, n);
                _x.Encrypt(c.AsSpan(2));
                _out = (ushort)((ushort)(_out + 0x28CA) ^ _out);
                await net.WriteAsync(c, stop);
            }
        }

        public async Task Ping()
        {
            var p = new byte[10];
            for (int i = 0; i < 5; i++) BinaryPrimitives.WriteUInt16LittleEndian(p.AsSpan(i * 2), (ushort)((i == 0 ? 0 : 0x1110 + i) ^ _out));
            _out = (ushort)((ushort)(_out - 0x4B05) ^ _out);
            await net.WriteAsync(p, stop);
        }

        public int Reputations; // how often the list of the factions came
        public int Chapters; // and the rewards of the chapters that were taken
        public bool WithDeeds; // and what counts for achievements
        public readonly List<string> Films = []; // the cutscenes of quests it was shown. It watches none of them to the end
        public LuaTable? Parts; // which parts of the first map it was last told to show or hide
        public readonly HashSet<long> Around = []; // who is there for this client: players, NPCs and enemies
        long _own;
        public async Task<byte[]> Next()
        {
            while (true)
            {
                if (_buf.Count >= 4)
                {
                    int len = (_buf[0] << 16) | (_buf[3] << 8) | _buf[2];
                    if (_buf.Count >= 4 + len)
                    {
                        LastType = _buf[1] ^ ((len >> 1) & 0xFF);
                        var p = _buf.GetRange(4, len).ToArray();
                        _buf.RemoveRange(0, 4 + len);
                        if (LastType == World.SyncEnter)
                        {
                            long who = BinaryPrimitives.ReadInt64LittleEndian(p);
                            if (_own == 0) _own = who;
                            if (who == _own) Around.Clear(); // a new map
                            Around.Add(who);
                        }
                        if (LastType == World.SyncLeave) for (int i = 0; i + 8 <= p.Length; i += 8) Around.Remove(BinaryPrimitives.ReadInt64LittleEndian(p.AsSpan(i)));
                        if (!WithGleaming && LastType is (World.SyncEnter or World.SyncEnterFinish) && p.Length >= 8 && Fishing.IndexOf(BinaryPrimitives.ReadInt64LittleEndian(p)) >= 0) continue;
                        // What is told of an enemy as soon as it stands there: the number over it, whether it can be pushed, and its level and health once more
                        if (!WithPlates && LastType == World.SyncUpdate && p.Length >= 10 && BinaryPrimitives.ReadInt64LittleEndian(p) > 100_000 && (BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(8)) & 0xFFF) is 86 or World.PushProof or 9) continue;
                        if (!WithElixirs && LastType == World.SyncUpdate && p.Length >= 10 && (BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(8)) & 0xFFF) == Elixirs.Supply) continue;
                        if (LastType == 0 && p is [_, 3 or 4, ..] && Id(p) == World.Reputations) { Reputations++; continue; }
                        if (LastType == 0 && p is [_, 3 or 4, ..] && Id(p) == CloudriseReborn.Chapters.Taken) { Chapters++; if (!WithCalendar) continue; }
                        if (!WithCalendar && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) is World.InvokeClient or Agenda.Values
                            && Pickle.Unpack(p) is [_, Game.CalendarWindow, ..] or [_, Agenda.Icons, "SetIconVisible", Game.CalendarIcon, ..] or [(long)Agenda.Values, _, LuaTable { Hash: [{ Key: "\0\0SignDaily.bTodaySign" }, ..] }, ..]) continue;
                        if (LastType == 0 && p is [_, 3 or 4, ..] && Id(p) == World.InvokeClient && Pickle.Unpack(p) is [_, "DesignFunction", "SetSceneZoneListVisible", LuaTable parts]) { Parts = parts; continue; }
                        if (LastType == 0 && p is [_, 3 or 4, ..] && Id(p) == World.CutsceneStart && Pickle.Unpack(p) is [_, string film, ..] && Story.All.Any(s => film == s.Male || film == s.Female || film == s.Small))
                        {
                            Films.Add(film);
                            await Send(0xFF, Pickle.Pack(World.CutsceneEnded, true));
                            continue;
                        }
                        if (!WithBounties && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) == 490) continue; // values of the map
                        if (!WithBounties && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) == 744 && Pickle.Unpack(p) is [_, _, LuaTable, false, LuaTable]) continue;
                        if (!WithDeeds && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) == Achievements.Told) continue;
                        if (!WithCalendar && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) == World.InvokeClient && Pickle.Unpack(p) is [_, "ActivityRun", ..]) continue;
                        if (!WithTitles && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) == Titles.Whole) continue;
                        if (!WithMall && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) is 102 or 368 or 713 or 587 or 471) continue;
                        if (!WithTalents && LastType == 0 && p is [_, 3 or 4, ..] or [0xFF, ..] && Id(p) is Talents.All or Astral.All or Combat.ConfigurationSync) continue;
                        if (LastType == 0 && p is [_, 3 or 4, ..] && Id(p) == RowsChange) continue;
                        if (!WithLight && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) is Daylight.Shines or Daylight.Values) continue;
                        if (!WithThings && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) == Quests.QuestThings) continue;
                        if (!WithHints && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) is Hints.Started or Hints.Ended) continue;
                        if (!WithActivities && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) is 636 or 100 or 480 or 231 or 372 && Pickle.Unpack(p) is [_, var quest, ..]
                            && Activities.Knows((quest is LuaTable of ? of["ID"] : quest) as long? ?? 0)) continue;
                        if (!WithBiographies && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) is 168 or 784 or 719) continue;
                        if (!WithActivities && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) is 67 or World.InvokeClient
                            && Pickle.Unpack(p) is [67L, ..] or [_, Agenda.Window, "SetActivitiesTables" or "UpdateActivityDate" or "UpdateDateChangeTime", ..]) continue;
                        if (!WithBiographies && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) is Biographies.All or Biographies.Unlocked or Biographies.Changed or Biographies.Daily) continue;
                        if (!WithFriends && LastType == 0 && p is [_, 3 or 4, ..] && Id(p) is Friends.About or Friends.FriendList or Friends.IgnoredList or Friends.Change) continue;
                        return p;
                    }
                }
                var h = new byte[2];
                await net.ReadExactlyAsync(h, stop);
                int n = BinaryPrimitives.ReadUInt16LittleEndian(h) ^ _in;
                var c = new byte[n == 0 ? 8 : n];
                await net.ReadExactlyAsync(c, stop);
                if (n == 0)
                {
                    for (int i = 0; i < 4; i++)
                        if ((BinaryPrimitives.ReadUInt16LittleEndian(c.AsSpan(i * 2)) ^ _in) != 0x1111 + i) throw new Exception("Ping-Antwort falsch");
                    Pings++;
                }
                else
                {
                    _x.Decrypt(c);
                    int skip = c[0] < 0xFC ? 1 : 3, raw = c[0] < 0xFC ? c[0] : c[1] | (c[2] << 8);
                    _buf.AddRange(_oodle.Decode(c.AsSpan(skip), raw));
                }
                _in += 0xD736;
            }
        }
    }
}
