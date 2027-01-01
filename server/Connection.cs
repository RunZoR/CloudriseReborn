using System.Buffers.Binary;
using System.Net.Sockets;
using System.Threading.Channels;

namespace CloudriseReborn;

/// <summary>One client connection: greeting, encryption, compression and message framing.</summary>
sealed class Connection(TcpClient tcp, Stream net, System.Net.IPAddress from, int id, Game game)
{
    const int MaxFrame = 0x100000, MaxLogin = 0x10000;
    static readonly TimeSpan LoginTime = TimeSpan.FromSeconds(15);
    // The busiest second of the real client had 367 messages, right after entering a map. It reports the position on every picture on top of that.
    readonly Bucket _chunks = new(1500, 6000), _bytes = new(1_000_000, 4_000_000), _messages = new(2000, 8000);
    readonly Stream _net = net; // the socket, or TLS over it
    readonly Oodle.Stream _oodle = new();
    Xtea _cipher = null!;
    ushort _recvCtr, _sendCtr;
    byte[] _pending = new byte[4096];
    int _pendingLen;
    bool _authed;
    public string Account { get; private set; } = "";
    public bool Admin { get; private set; } // may use the commands for testing and is not held to the rules
    internal void DropAdmin() => Admin = false;
    public readonly Game.Watch Watch = new();
    /// <summary>The warehouse keeper who asked which storage to open, and when.</summary>
    public (long Uid, long At)? Keeper;
    /// <summary>Which shop of the Writ of the Continents Trader comes with the next click, see <see cref="Shops.Show"/>.</summary>
    public int ArenaTurn;
    public LuaTable? Selected;
    // State of the player: one object for each topic, please no more single fields.
    public Quests.State? Quests;
    public readonly Quests.Talks Talks = new();
    public OnlineTime? Online;
    public World.Outfit Outfit = new(Levels.First, new(), Stats.Bare);
    public Stats Stats => Outfit.Stats;
    public Bag? Items;
    public Mall.State? Mall; // shop coins and wardrobe
    public Mounts.State? Mounts;
    public Collectibles.State? Collected;
    public Crafting.State? Craft;
    public Game.Work? Casting; // what is being gathered or made right now
    public Resources? Resources;
    public int[] Passives = [];
    /// <summary>What the client was last told about the levels of its skills, see Game.SkillNews. Empty before it is in the world.</summary>
    public string Skills = "";
    public Dictionary<(int Id, bool Passive), int> SkillLevels = [];
    public Perks Perks = Perks.None; // what the passives of the character change
    public (int All, int Used, int FromBosses) AstralTold; // the Astral Points the client knows of
    public readonly HashSet<long> HintsShown = []; // hints for beginners the client shows now
    public Place? HintFrom; // where the player stood when it was told how to walk
    public long HintUntil;  // when the hint about the list of quests has been there long enough, in ticks
    public string Trial = ""; // the title of the test that is running, see Trials
    public long Team; // id of the group, 0 for none
    public int Squad = 1; // which five of a raid, see Teams
    public readonly Friends.State Friends = new();
    public readonly Guilds.State Guild = new();
    public bool MailTold; // the character has heard of its new letters, belongs to the lock of Mail
    public bool Ignores(long pid) => Friends.Ignored.Contains(pid);
    public System.Net.IPAddress From => from;
    /// <summary>The language of the game, "en" or "de".</summary>
    public string Language { get; private set; } = "";
    /// <summary>What the server answers to a command, for the window of the game master while it waits.</summary>
    public volatile System.Collections.Concurrent.ConcurrentQueue<string>? Heard;
    public readonly SemaphoreSlim Gate = new(1, 1); // held while something changes the player's things
    public int Id => id;
    public Place Place = Place.Birth;
    public Place? Outside;          // where a player on a copy of a map came from, and gets back to
    public int? TriesOn;            // where the posts of !tryout stand
    public Place? Before, Arrived;  // on a map no road leads to: where the player was before, and where he has arrived, see Game.Follow
    public Game.Way? Way;           // the window that asks whether to go to one
    public bool Greeted; // its shout for logging in has gone out
    public int LastWay;             // the map it is about if the player has asked for it: the next time comes the one after that
    public Place? Body;             // where the lantern was used, while the player is in the spirit realm
    public Game.LessonRun? Lesson;   // the lesson of the class it takes, see Game.Lessons.cs
    public bool CompassOff;         // the player switched the treasure compass off
    /// <summary>For the cast of a fishing rod, which cannot wait for the bag: bait and room, and the gleaming spots of this map that are left.</summary>
    public volatile Fight.Tackle? Tackle;
    public volatile (int Index, Fishing.Spot Spot)[] Gleaming = [];
    public Game.EventsTold? Events; // the events of this map as the client knows them, see Game.Events.cs
    public bool LanternTold;        // the client knows that the character has the lantern
    public Instance? Guest;         // the copy an administrator visits without belonging to it
    public readonly Game.HomeVisit Visit = new();
    public long OwnNumber;          // the number of the account the client knows, it finds its own home by it
    public long? StrangerSince;     // since when the player does not belong to its copy any more
    public bool InWorld; // false while a map is loading: positions sent then belong to the old map
    readonly HashSet<long> _visible = []; // ids of all actors the client knows, the player included
    public Place Shown = Place.Birth; // what the other players were told last
    public long Target; // whom the player has chosen, as the client says. 0 for nobody
    public int Area; // the part of the map the client was last told
    public Game.SignsTold? SignsTold; // above which NPCs the client shows a sign
    public long ShownAt, LookedAround;
    public Instance? Cleared; // a dungeon has just reached 100 percent, see Game.Agenda.cs
    public double Accuracy; // of the treasure maps the client was told of
    public int[] OfSuites = []; // those of his passives that come from the worn sets
    public int[] Taught = []; // skills that his passives have taught him
    public bool Unpacked; // the character has its long effects back, see Game.UnpackEffects
    public Achievements.State? Deeds; // how far the character is with the achievements
    public bool AgendaTold; // the client knows how far the player is with the goals of the season
    public Game.Trip? Trip; // on the way to a travel point, see Game.Traffic.cs
    public Game.Heels? Heels; // going after another player, see Game.Traffic.cs
    public (Travel.Lift Lift, long Since)? Lifting; // a cutscene is running, then the player is taken up
    public (string Scene, long Until)? Watching; // a cutscene of a dungeon, see Game.Scenes
    public (Story.Scene Scene, int Quest)? Telling; // the one that is playing belongs to a quest, see Game.Story
    public (int Quest, int Map)? Brought; // the last hidden place of a biography the player was taken to, see Game.Biographies
    public bool InMausoleum, KeepTerrace, TerraceHidden; // see Game.Mausoleum
    public volatile int[] Foes = []; // whom the quests want to fight on this map, see Game.Rivals.cs
    public readonly System.Collections.Concurrent.ConcurrentQueue<(int Tid, int Level, double Share)> Defeated = []; // enemies whose defeat the quests do not know yet
    public readonly System.Collections.Concurrent.ConcurrentQueue<string> Happened = []; // what achievements may wait for, from wherever it was done
    public readonly System.Collections.Concurrent.ConcurrentQueue<(int Tid, int Count, bool Bound)> Looted = []; // loot that is not in the bag yet
    public readonly System.Collections.Concurrent.ConcurrentQueue<(string Kind, int What)> Achieved = []; // what the activities do not know yet
    public readonly Dictionary<int, (int Quest, int Bits)> ActivitiesTold = []; // the activities as the client knows them
    public string? PracticeTold;   // and what the list of its window was filled with
    public bool Walking;
    public readonly Game.Motion Motion = new();
    public DateTime PlaceSaved;

    /// <summary>Bosses of dungeons that have fallen, for the reputation.</summary>
    public LuaTable Titles = new(); // the titles it wears, replaced and never changed, because others read it
    public HashSet<int> Memories = [];
    public bool CalendarShown; // the calendar opens by itself once per login
    public long BountyDay; // for which day the client knows the bounties
    public readonly System.Collections.Concurrent.ConcurrentQueue<(long Player, int Map, int Mode, int Boss)> Beaten = [];
    public readonly System.Collections.Concurrent.ConcurrentQueue<(long Player, int Map, int Mode, int Source, double Crowd)> DungeonDrops = [];
    public readonly System.Collections.Concurrent.ConcurrentQueue<(long Player, Quests.Npc Enemy, int Map)> FieldDrops = []; // personal rewards of bosses outside of dungeons
    public long Traced; // the list in the progress window of the client, 0 if it is closed

    public bool Show(long id) { lock (_visible) return _visible.Add(id); }
    public bool Hide(long id) { lock (_visible) return _visible.Remove(id); }
    public bool Sees(long id) { lock (_visible) return _visible.Contains(id); }
    public long[] HideAll() { lock (_visible) { long[] ids = [.. _visible]; _visible.Clear(); return ids; } }

    // _parting ends reading and handling at once, _closed the sending as well.
    readonly CancellationTokenSource _closed = new(), _parting = new();
    // CancelAsync: the clean-up must not run inside the caller, which may be going through the list of players
    public void Kick(string why) { Log("Disconnecting: " + why); _ = _closed.CancelAsync(); }

    const int CloseFrame = 1; // STC_PROTOCOL_CLOSE: the text is the reason. The client closes its side by itself
    // Reasons the client has a text for (modules/net/net), except the first one, on which it quits (system/UIMain).
    public const string Quit = "client-exit", Elsewhere = "error duplicate-login", TakenOut = "error kick-by-user", Banned = "error account-banned-by-gameforge";
    static readonly TimeSpan Farewell = TimeSpan.FromSeconds(1);
    volatile bool _leaving;

    /// <summary>Disconnects and tells the client the reason. Nothing it sends from now on counts any more.</summary>
    public void Dismiss(string why, string reason)
    {
        lock (_parting)
        {
            if (_leaving) return;
            Log("Disconnecting: " + why);
            Post(CloseFrame, System.Text.Encoding.ASCII.GetBytes(reason));
            _leaving = true; // before the end of the queue, see Post
            _out.Writer.TryComplete();
        }
        _ = _parting.CancelAsync();
    }

    /// <summary>
    /// Waits until the reason is sent and the client has closed its side. What it still sends is read and thrown away: closing with
    /// unread data resets the connection, and then the reason can get lost on its way.
    /// </summary>
    async Task SayFarewell(Task writer)
    {
        await Task.WhenAny(writer, Task.Delay(Farewell));
        if (!writer.IsCompleted) return;
        using var patience = new CancellationTokenSource(Farewell);
        try
        {
            tcp.Client.Shutdown(SocketShutdown.Send);
            var rest = new byte[4096];
            while (await tcp.Client.ReceiveAsync(rest, patience.Token) > 0) { }
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException or ObjectDisposedException) { }
    }

    // A player must not be able to fill the log: that would hide what else happened, and writing it holds up the others.
    readonly Bucket _lines = new(100, 3000);
    int _unsaid;
    public void Log(string s)
    {
        lock (_lines)
        {
            if (game.HasPasswords && !_lines.Take()) { _unsaid++; return; }
            if (_unsaid > 0) { Program.Log($"[{id}] ({_unsaid} lines left out)"); _unsaid = 0; }
        }
        Program.Log($"[{id}] {s}");
    }

    public async Task RunAsync(CancellationToken server)
    {
        using var both = CancellationTokenSource.CreateLinkedTokenSource(server, _closed.Token, _parting.Token);
        using var sending = CancellationTokenSource.CreateLinkedTokenSource(server, _closed.Token);
        var stop = both.Token;
        var writer = Task.CompletedTask;
        try
        {
            tcp.NoDelay = true;
            var hello = Hello.Create();
            _cipher = new Xtea(Hello.FoldKey(hello, 16));
            await _net.WriteAsync(hello, stop);
            Log("Greeting sent");
            writer = Write(sending.Token);
            _ = Hurry(stop);

            var head = new byte[2];
            while (true)
            {
                await _net.ReadExactlyAsync(head, stop);
                int len = BinaryPrimitives.ReadUInt16LittleEndian(head) ^ _recvCtr;
                if (!_chunks.Take() || !_bytes.Take(len + 2)) throw new InvalidDataException("too much data in a short time");
                if (len == 0) { await AnswerPing(stop); continue; }
                if (len > 0x800) throw new InvalidDataException($"packet length {len} is too large");
                var chunk = new byte[len];
                await _net.ReadExactlyAsync(chunk, stop);
                _recvCtr = (ushort)((ushort)(_recvCtr + 0x28CA) ^ _recvCtr);
                _cipher.Decrypt(chunk);
                Append(chunk);
                while (!_leaving && TryTakeFrame(out int type, out var payload))
                {
                    if (!_messages.Take()) throw new InvalidDataException("too many messages in a short time");
                    await HandleFrame(type, payload, stop);
                }
            }
        }
        catch (Refused e)
        {
            Log(e.Message);
            _out.Writer.TryComplete();
            await Task.WhenAny(writer, Task.Delay(1000)); // the client shall still learn why
        }
        catch (EndOfStreamException) { Log("The client closed the connection"); }
        catch (OperationCanceledException) { }
        catch (IOException e) { Log("Connection lost: " + e.Message); }
        catch (Exception e) when (e is InvalidDataException or IndexOutOfRangeException or ArgumentException) { Log("Protocol error, disconnected: " + e.Message); }
        catch (Exception e) { Interlocked.Increment(ref Program.Faults); Log("Error in the server, disconnected: " + e); } // one player must not take the others down
        finally
        {
            try { game.OnDisconnect(this); } catch (Exception e) { Log("Logout: " + e); }
            game.OnClosed(this);
            _out.Writer.TryComplete();
            if (_leaving) await SayFarewell(writer);
            _closed.Cancel();
            await writer;
            _oodle.Dispose();
            tcp.Dispose();
        }
    }

    sealed class Refused(string why) : Exception(why);

    /// <summary>A connection that does not log in only takes up room.</summary>
    async Task Hurry(CancellationToken stop)
    {
        try { await Task.Delay(LoginTime, stop); } catch (OperationCanceledException) { return; }
        if (!_authed) Kick("no login");
    }

    async Task AnswerPing(CancellationToken stop)
    {
        var ts = new byte[8];
        await _net.ReadExactlyAsync(ts, stop);
        for (int i = 0; i < 8; i += 2) XorWord(ts, i, _recvCtr);
        _recvCtr = (ushort)((ushort)(_recvCtr - 0x4B05) ^ _recvCtr);

        var reply = new byte[10];
        ts.CopyTo(reply, 2);
        Post(PingReply, reply);
    }

    static void XorWord(byte[] b, int o, ushort v)
    {
        b[o] ^= (byte)v;
        b[o + 1] ^= (byte)(v >> 8);
    }

    void Append(byte[] data)
    {
        if (_pendingLen + data.Length > _pending.Length) Array.Resize(ref _pending, (_pendingLen + data.Length) * 2);
        data.CopyTo(_pending, _pendingLen);
        _pendingLen += data.Length;
    }

    bool TryTakeFrame(out int type, out byte[] payload)
    {
        type = 0; payload = [];
        if (_pendingLen < 4) return false;
        int len = (_pending[0] << 16) | (_pending[3] << 8) | _pending[2];
        type = _pending[1] ^ ((len >> 1) & 0xFF);
        if (len > (_authed ? MaxFrame : MaxLogin)) throw new InvalidDataException($"message too large ({len})");
        if (_pendingLen < 4 + len) return false;
        payload = _pending.AsSpan(4, len).ToArray();
        _pendingLen -= 4 + len;
        Buffer.BlockCopy(_pending, 4 + len, _pending, 0, _pendingLen);
        return true;
    }

    public static byte[] Frame(int type, byte[] payload)
    {
        int len = payload.Length;
        var f = new byte[4 + len];
        f[0] = (byte)(len >> 16);
        f[1] = (byte)(type ^ ((len >> 1) & 0xFF));
        f[2] = (byte)len;
        f[3] = (byte)(len >> 8);
        payload.CopyTo(f, 4);
        return f;
    }

    // Everything goes through one queue: other players' actions post here too, the counter depends on the
    // order, and a slow client must not hold up the others.
    const int PingReply = -1;
    readonly Channel<(int Type, byte[] Payload)> _out = Channel.CreateBounded<(int, byte[])>(new BoundedChannelOptions(8192) { SingleReader = true });

    const long MostWaiting = 32_000_000; // bytes for a client that does not fetch them
    long _waiting;

    public void Post(int type, byte[] payload)
    {
        if (_leaving) return;
        if (Interlocked.Add(ref _waiting, payload.Length) > MostWaiting) { if (!_closed.IsCancellationRequested) Kick("the client takes the data too slowly"); return; }
        if (!_out.Writer.TryWrite((type, payload)) && !_leaving && !_closed.IsCancellationRequested) Kick("the client takes the data too slowly");
    }

    public Task SendFrame(int type, byte[] payload, CancellationToken stop) { Post(type, payload); return Task.CompletedTask; }

    const int MostTogether = 32_768; // bytes that leave in one go

    /// <summary>Whatever waits in the queue leaves together. In a raid each player hears hundreds of short messages a second, and every packet of its own costs more than what is in it.</summary>
    async Task Write(CancellationToken stop)
    {
        var together = new MemoryStream();
        try
        {
            while (await _out.Reader.WaitToReadAsync(stop))
            {
                together.SetLength(0);
                while (together.Length < MostTogether && _out.Reader.TryRead(out var next))
                {
                    var (type, payload) = next;
                    Interlocked.Add(ref _waiting, -payload.Length);
                    if (type != PingReply) { WriteFrame(type, payload, together); continue; }
                    for (int i = 0; i < payload.Length; i += 2) XorWord(payload, i, _sendCtr);
                    _sendCtr += 0xD736;
                    together.Write(payload);
                }
                await _net.WriteAsync(together.GetBuffer().AsMemory(0, (int)together.Length), stop);
                if (together.Capacity > 4 * MostTogether) together = new(); // a large list was in it, such as all items
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) { _closed.Cancel(); }
    }

    void WriteFrame(int type, byte[] payload, MemoryStream to)
    {
        var frame = Frame(type, payload);
        for (int o = 0; o < frame.Length; o += 0x1000) // small enough that the u16 length always fits
        {
            var raw = frame.AsSpan(o, Math.Min(0x1000, frame.Length - o)).ToArray();
            var comp = _oodle.Encode(raw);
            byte[] prefix = raw.Length < 0xFC ? [(byte)raw.Length] : [0xFC, (byte)raw.Length, (byte)(raw.Length >> 8)];
            int n = prefix.Length + comp.Length;
            var chunk = new byte[2 + n];
            BinaryPrimitives.WriteUInt16LittleEndian(chunk, (ushort)(n ^ _sendCtr));
            prefix.CopyTo(chunk, 2);
            comp.CopyTo(chunk, 2 + prefix.Length);
            _cipher.Encrypt(chunk.AsSpan(2));
            _sendCtr += 0xD736;
            to.Write(chunk);
        }
    }

    public Task Send(CancellationToken stop, int msgId, params object?[] args)
    {
        Log(IsPrivate(msgId) ? $"→ {msgId} (Chat)" : $"→ {msgId} {string.Join(", ", args.Select(Pickle.Dump))}");
        return SendFrame(0, Pickle.Pack([msgId, .. args]), stop);
    }

    /// <summary>What players say to each other is not for the log of a server that others play on.</summary>
    bool IsPrivate(long msgId) => game.HasPasswords && msgId is (115 or 378);

    async Task HandleFrame(int type, byte[] payload, CancellationToken stop)
    {
        if (!_authed) { await HandleAuth(type, payload, stop); return; }
        if (type is not (World.ClientScript or World.ClientGateScript)) { await game.HandleNative(this, type, payload, stop); return; }
        object?[] v;
        try { v = Pickle.Unpack(payload); }
        catch (InvalidDataException e)
        {
            Log($"← Type {type}, {payload.Length} bytes cannot be read ({e.Message}): {Convert.ToHexString(payload.AsSpan(0, Math.Min(64, payload.Length)))}");
            return;
        }
        if (v.Length > 0 && v[0] is not 97L) Log($"← Type 0x{type:X2}: {(v[0] is long n && IsPrivate(n) ? n + " (Chat)" : v is [_, Game.ComplaintScript, ..] ? $"{v[0]} (Report)" : string.Join(", ", v.Select(Pickle.Dump)))}");
        if (v.Length > 0 && v[0] is long msg) await game.Handle(this, (int)msg, v[1..], stop);
    }

    async Task HandleAuth(int type, byte[] p, CancellationToken stop)
    {
        if (type != 0 || p.Length < 22) throw new InvalidDataException("the first message is not a login");
        Log("Dictionary ID of the client: " + Convert.ToHexString(p.AsSpan(0, 16)));
        if (p.AsSpan(0, 16).ContainsAnyExcept((byte)0))
            Log("WARNING: the client uses its own gate_dictionary.bin, it can probably not read our answers.");
        // Bytes 16..21 are the network adapter address. The prototype has no use for it, so it is not logged.
        var a = Pickle.Unpack(p[22..]);
        // ticket, 0, account, uid, group, app version, VERSION file, errno, machine fingerprint, language
        if (game.Admit(a.ElementAtOrDefault(0) as string ?? "", a.ElementAtOrDefault(2) as string ?? "", from) is not var (account, admin))
        {
            Post(0, "error auth-failed"u8.ToArray()); // the client has a text for this
            throw new Refused($"Login from {from} refused: ticket invalid, expired or already used");
        }
        (Account, Admin) = (account, admin);
        OwnNumber = a.ElementAtOrDefault(3) is long own ? own : 0;
        Language = a.ElementAtOrDefault(9) as string ?? "";
        Log($"Login: account {Account}, group {Pickle.Dump(a.ElementAtOrDefault(4))}, Client {Pickle.Dump(a.ElementAtOrDefault(5))}, language {Pickle.Dump(a.ElementAtOrDefault(9))}");
        _authed = true;
        await SendFrame(0, "ok"u8.ToArray(), stop);
        await game.OnLogin(this, stop);
    }
}
