using System.Text;

namespace CloudriseReborn;

/// <summary>
/// The machine for the programs of the skills and how skills, effects, buffs and passives take their course with them. The programs here are our own: written for this test,
/// compiled with Lua 5.3 and with the byte behind the head left out that the client does without. The source stands above each.
/// </summary>
static partial class SelfTest
{
    //   local B = { hi = function(s) return "hi " .. s.n end } B.__index = B
    //   function all(...)
    //     local o, t = setmetatable({ n = "x" }, B), {}
    //     for i = 1, 3 do local j = i * 10 t[i] = function() j = j + 1 return j end end
    //     t[1]()
    //     local ok, why = pcall(function() error("bad", 0) end)
    //     local s = 0 for k, v in pairs({ 5, 6, a = 7 }) do s = s + v end
    //     return o:hi(), t[1](), t[2](), -7 // 2, -7 % 3, 7 / 2, 5 & 3 | 8, ok, why, s, select("#", ...), "10" + 5, math.floor(3.7)
    //   end
    //   function endless() while true do end end
    //   function broken() return nothing.at.all end
    const string Machine = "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";

    //   function OnPassiveSkillStart(process, passive, owner, lv)
    //     process:AddPropScope(owner, nil, 1, 1391, 900101, "ratio1", passive:GetPassiveSkillData("custom_params").more)
    //     process:AddPropScope(owner, "cd", 0, 1387, 900301, "cd", -400)
    //     process:RegEvent(owner, 18, "OnHit", 2)
    //   end
    //   function OnHit(process, stacks, nr, owner, result)
    //     if result.effect:GetTID() == 900101 and result.hp < 0 then process:AddBuff(1090002, owner, nil, nil, stacks) end
    //   end
    //   function BeforeEffectBeforeCount(process, effect, owner, target, result) result.hp = result.hp * 2 end
    const string APassive = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAF0Bjb21iYXQvcGFzc2l2ZS85MDAwMDEAAAAAAAAAAAABAgcAAAAsAAAACAAAgCxAAAAIAICALIAAAAgAAIEmAIAAAwAAAAQUT25QYXNzaXZlU2tpbGxTdGFydAQGT25IaXQEGEJl" +
        "Zm9yZUVmZmVjdEJlZm9yZUNvdW50AQAAAAEAAwAAAAABAAAABQAAAAQADxwAAAAMAUAAgAEAAcQBAAABQgAAQYIAAIHCAADBAgEADEPBAIGDAQAkg4ABB8NBBiRBgAQMAUAAgAEAAcEBAgABQgIAQYICAIHCAgDBAgIAAQMDACRBgAQMQUMA" +
        "gAEAAcGBAwABwgMAQQIEACRBAAMmAIAAEQAAAAQNQWRkUHJvcFNjb3BlEwEAAAAAAAAAE28FAAAAAAAAEwW8DQAAAAAABAdyYXRpbzEEFEdldFBhc3NpdmVTa2lsbERhdGEEDmN1c3RvbV9wYXJhbXMEBW1vcmUEA2NkEwAAAAAAAAAAE2sF" +
        "AAAAAAAAE828DQAAAAAAE3D+////////BAlSZWdFdmVudBMSAAAAAAAAAAQGT25IaXQTAgAAAAAAAAAAAAAAAAAAABwAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAADAAAAAwAAAAMAAAADAAAA" +
        "AwAAAAMAAAADAAAAAwAAAAMAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAFAAAABAAAAAhwcm9jZXNzAAAAABwAAAAIcGFzc2l2ZQAAAAAcAAAABm93bmVyAAAAABwAAAADbHYAAAAAHAAAAAAAAAAABgAAAAgAAAAFAAwPAAAARwFAAkxB" +
        "wAJkgQABH4DAAh4AAoBHwUACIADBAh5AAYBMQUEAwYEBAAACgAFEAoAAwAKAAGRBgAMmAIAABwAAAAQHZWZmZWN0BAdHZXRUSUQTBbwNAAAAAAAEA2hwEwAAAAAAAAAABAhBZGRCdWZmE9KhEAAAAAAAAAAAAAAAAAAPAAAABwAAAAcAAAAH" +
        "AAAABwAAAAcAAAAHAAAABwAAAAcAAAAHAAAABwAAAAcAAAAHAAAABwAAAAcAAAAIAAAABQAAAAhwcm9jZXNzAAAAAA8AAAAHc3RhY2tzAAAAAA8AAAADbnIAAAAADwAAAAZvd25lcgAAAAAPAAAAB3Jlc3VsdAAAAAAPAAAAAAAAAAAJAAAA" +
        "CQAAAAUABgQAAABHAUACT0HAAgpBAYAmAIAAAgAAAAQDaHATAgAAAAAAAAAAAAAAAAAAAAQAAAAJAAAACQAAAAkAAAAJAAAABQAAAAhwcm9jZXNzAAAAAAQAAAAHZWZmZWN0AAAAAAQAAAAGb3duZXIAAAAABAAAAAd0YXJnZXQAAAAABAAA" +
        "AAdyZXN1bHQAAAAABAAAAAAAAAAHAAAABQAAAAEAAAAIAAAABgAAAAkAAAAJAAAACQAAAAAAAAABAAAABV9FTlY=";

    //   local function listen(process, owner) process:RegEvent(owner, 12, "OnHit", owner:GetPropertyValue(695), nil, "more") end
    //   function OnHit(process, more, nr, owner, result) if result.hp < 0 then result.hp = result.hp * (1 + more) end end
    //   function OnChanged(process, params, nr, owner, was, now) listen(process, owner) end
    //   function OnPassiveSkillStart(process, passive, owner, lv)
    //     listen(process, owner)
    //     process:RegActorPropertyChanged(owner, 695, "OnChanged")
    //   end
    const string AStar = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAGEBjb21iYXQvcGFzc2l2ZS8yMTAxOTk5AAAAAAAAAAAAAQIIAAAALAAAAGxAAAAIQACAbIAAAAhAgIBswAAACEAAgSYAgAADAAAABAZPbkhpdAQKT25DaGFuZ2VkBBRPblBhc3Np" +
        "dmVTa2lsbFN0YXJ0AQAAAAEABAAAAAABAAAAAQAAAAIACgsAAACMAEAAAAGAAEFBAACBgQAAzMHAAEECAQDkgYABBAIAAEFCAQCkQAAEJgCAAAYAAAAECVJlZ0V2ZW50EwwAAAAAAAAABAZPbkhpdAQRR2V0UHJvcGVydHlWYWx1ZRO3AgAA" +
        "AAAAAAQFbW9yZQAAAAAAAAAACwAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAQAAAAEAAAABAAAAAgAAAAhwcm9jZXNzAAAAAAsAAAAGb3duZXIAAAAACwAAAAAAAAAAAgAAAAIAAAAFAAcIAAAARwFAAiBAwAIewACARwFA" +
        "Ao1BAIFPgYECCkEBgCYAgAADAAAABANocBMAAAAAAAAAABMBAAAAAAAAAAAAAAAAAAAACAAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAABQAAAAhwcm9jZXNzAAAAAAgAAAAFbW9yZQAAAAAIAAAAA25yAAAAAAgAAAAGb3du" +
        "ZXIAAAAACAAAAAdyZXN1bHQAAAAACAAAAAAAAAAAAwAAAAMAAAAGAAkFAAAAhQEAAMABAAAAAoABpEGAASYAgAAAAAAAAQAAAAEAAAAAAAUAAAADAAAAAwAAAAMAAAADAAAAAwAAAAYAAAAIcHJvY2VzcwAAAAAFAAAAB3BhcmFtcwAAAAAF" +
        "AAAAA25yAAAAAAUAAAAGb3duZXIAAAAABQAAAAR3YXMAAAAABQAAAARub3cAAAAABQAAAAEAAAAHbGlzdGVuAAQAAAAHAAAABAAJCgAAAAUBAABAAQAAgAEAASRBgAEMAUAAgAEAAcFBAAABggAAJEGAAiYAgAADAAAABBhSZWdBY3RvclBy" +
        "b3BlcnR5Q2hhbmdlZBO3AgAAAAAAAAQKT25DaGFuZ2VkAQAAAAEAAAAAAAoAAAAFAAAABQAAAAUAAAAFAAAABgAAAAYAAAAGAAAABgAAAAYAAAAHAAAABAAAAAhwcm9jZXNzAAAAAAoAAAAIcGFzc2l2ZQAAAAAKAAAABm93bmVyAAAAAAoA" +
        "AAADbHYAAAAACgAAAAEAAAAHbGlzdGVuCAAAAAEAAAACAAAAAgAAAAMAAAADAAAABwAAAAQAAAAHAAAAAQAAAAdsaXN0ZW4BAAAACAAAAAEAAAAFX0VOVg==";

    //   function OnSkillStart(process, skill, owner)
    //     if owner:HasBuff(1090002, 2) then skill:SetSkillData("cast_time", 0) end
    //   end
    //   function OnLaunchStart(process, skill, owner)
    //     process:LaunchEffect(900101, skill:GetSkillTarget())
    //     return false
    //   end
    const string ASkill = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvc2tpbGwvOTAwMzAxAAAAAAAAAAAAAQIFAAAALAAAAAgAAIAsQAAACACAgCYAgAACAAAABA1PblNraWxsU3RhcnQEDk9uTGF1bmNoU3RhcnQBAAAAAQACAAAAAAEA" +
        "AAADAAAAAwAHCwAAAMwAQAFBQQAAgYEAAOSAAALiAAAAHsAAgMzAwABBAQEAgUEBAORAAAImAIAABgAAAAQISGFzQnVmZhPSoRAAAAAAABMCAAAAAAAAAAQNU2V0U2tpbGxEYXRhBApjYXN0X3RpbWUTAAAAAAAAAAAAAAAAAAAAAAsAAAAC" +
        "AAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAgAAAAIAAAACAAAAAwAAAAMAAAAIcHJvY2VzcwAAAAALAAAABnNraWxsAAAAAAsAAAAGb3duZXIAAAAACwAAAAAAAAAABAAAAAcAAAADAAgIAAAAzABAAEFBAACMgcAApAEAAeRAAADDAAAA" +
        "5gAAASYAgAADAAAABA1MYXVuY2hFZmZlY3QTBbwNAAAAAAAED0dldFNraWxsVGFyZ2V0AAAAAAAAAAAIAAAABQAAAAUAAAAFAAAABQAAAAUAAAAGAAAABgAAAAcAAAADAAAACHByb2Nlc3MAAAAACAAAAAZza2lsbAAAAAAIAAAABm93bmVy" +
        "AAAAAAgAAAAAAAAABQAAAAMAAAABAAAABwAAAAQAAAAHAAAAAAAAAAEAAAAFX0VOVg==";

    //   local first -- the stacks it begins with, counted from none
    //   function OnBuffStart(process, buff, owner, master)
    //     owner:SetCombatCustomValue("probe", "stacks", buff:GetStackNumber())
    //     process:SetTimer(30, "Away", "gone")
    //   end
    //   function OnStackNumChanged(process, buff, owner, master, was, now) if was == 0 then first = now end end
    //   function Away(process, what)
    //     process:GetOwner():SetCombatCustomValue("probe", "end", what)
    //     process:GetOwner():RemoveBuffByTID(1090002, -1)
    //   end
    //   function OnBuffEnd(process, buff, owner, master, why) owner:SetPropertyValue(768, first and 2 or 0) end
    const string ABuff = "G0x1YVMAGZMNChoKBAgECAh4VgAAAAAAAAAAAAAAKHdAFUBjb21iYXQvYnVmZi8xMDkwMDAyAAAAAAAAAAAAAQIKAAAABAAAAGwAAAAIQACAbEAAAAhAgIBsgAAACEAAgWzAAAAIQICBJgCAAAQAAAAEDE9uQnVmZlN0YXJ0BBJPblN0YWNr" +
        "TnVtQ2hhbmdlZAQFQXdheQQKT25CdWZmRW5kAQAAAAEABAAAAAACAAAABQAAAAQACgwAAAAMAUABgUEAAMGBAAAMwsAAJAIAASRBAAAMAUEAgUEBAMGBAQABwgEAJEGAAiYAgAAIAAAABBVTZXRDb21iYXRDdXN0b21WYWx1ZQQGcHJvYmUE" +
        "B3N0YWNrcwQPR2V0U3RhY2tOdW1iZXIECVNldFRpbWVyEx4AAAAAAAAABAVBd2F5BAVnb25lAAAAAAAAAAAMAAAAAwAAAAMAAAADAAAAAwAAAAMAAAADAAAABAAAAAQAAAAEAAAABAAAAAQAAAAFAAAABAAAAAhwcm9jZXNzAAAAAAwAAAAF" +
        "YnVmZgAAAAAMAAAABm93bmVyAAAAAAwAAAAHbWFzdGVyAAAAAAwAAAAAAAAAAAYAAAAGAAAABgAGBAAAAB8AQAIeAACASQEAACYAgAABAAAAEwAAAAAAAAAAAQAAAAEAAAAAAAQAAAAGAAAABgAAAAYAAAAGAAAABgAAAAhwcm9jZXNzAAAA" +
        "AAQAAAAFYnVmZgAAAAAEAAAABm93bmVyAAAAAAQAAAAHbWFzdGVyAAAAAAQAAAAEd2FzAAAAAAQAAAAEbm93AAAAAAQAAAABAAAABmZpcnN0AAcAAAAKAAAAAgAHDgAAAIwAQACkgAABjEBAAQGBAABBwQAAgAGAAKRAgAKMAEAApIAAAYwA" +
        "QQEBQQEAQYEBAKRAAAImAIAABwAAAAQJR2V0T3duZXIEFVNldENvbWJhdEN1c3RvbVZhbHVlBAZwcm9iZQQEZW5kBBBSZW1vdmVCdWZmQnlUSUQT0qEQAAAAAAAT//////////8AAAAAAAAAAA4AAAAIAAAACAAAAAgAAAAIAAAACAAAAAgA" +
        "AAAIAAAACQAAAAkAAAAJAAAACQAAAAkAAAAJAAAACgAAAAIAAAAIcHJvY2VzcwAAAAAOAAAABXdoYXQAAAAADgAAAAAAAAAACwAAAAsAAAAFAAkLAAAATAFAAcFBAAAFAgAAIgIAAB6AAIABggAAIkIAAB4AAIABwgAAZEEAAiYAgAAEAAAA" +
        "BBFTZXRQcm9wZXJ0eVZhbHVlEwADAAAAAAAAEwIAAAAAAAAAEwAAAAAAAAAAAQAAAAEAAAAAAAsAAAALAAAACwAAAAsAAAALAAAACwAAAAsAAAALAAAACwAAAAsAAAALAAAACwAAAAUAAAAIcHJvY2VzcwAAAAALAAAABWJ1ZmYAAAAACwAA" +
        "AAZvd25lcgAAAAALAAAAB21hc3RlcgAAAAALAAAABHdoeQAAAAALAAAAAQAAAAZmaXJzdAoAAAABAAAABQAAAAIAAAAGAAAABgAAAAoAAAAHAAAACwAAAAsAAAALAAAAAQAAAAZmaXJzdAEAAAAKAAAAAQAAAAVfRU5W";

    static async Task Programs(CancellationToken stop)
    {
        static object?[] Values(object?[] v) => v;
        static byte[] Code(string text) => Convert.FromBase64String(text);

        // The machine
        var world = new Lua.Table { Meta = new Lua.Table().With("__index", Lua.Basics(new Random(1))) };
        Lua.Left = 1_000_000;
        Lua.Call(Lua.Function.Whole(Lua.Load(Code(Machine)), world));
        var got = Lua.Call(world["all"], 1L, 2L);
        Expect(got.SequenceEqual(Values(["hi x", 12L, 21L, -4L, 2L, 3.5, 9L, false, "bad", 18L, 2L, 15.0, 3L])), $"Programme: Rechnen, Tabellen, Funktionen, Fehler fangen: {string.Join(' ', got.Select(Lua.Show))}");
        string Fails(string name) { Lua.Left = 100_000; try { Lua.Call(world[name]); return ""; } catch (Lua.Error e) { return e.Message; } }
        Expect(Fails("endless") == "it takes too long" && Fails("broken").Contains("'at'"), "Programme: eine Schleife ohne Ende wird angehalten, ein Fehler sagt wo");
        bool refused = false;
        try { Lua.Load(Code(Machine)[..200]); } catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException) { refused = true; }
        Expect(refused, "Programme: ein abgeschnittenes wird abgelehnt");
        var list = Lua.Table.Of(1L, 2L, 3L, 4L);
        list[2L] = null;
        Expect(list.Length == 1 && list[3L] is 3L && list.Pairs().Count() == 3 && (list[2L] = 9L) is 9L && list.Length == 4, "Programme: eine Lücke in einer Liste und wieder zu");

        // The files
        Expect(ClientScripts.Unpack([0x35, (byte)'a', (byte)'b', (byte)'c', 3, 0, 0x10, (byte)'!'], 13) is { } text && Encoding.ASCII.GetString(text) == "abcabcabcabc!", "Programme: gepackte aus dem Client lesen");
        var row = new Dictionary<object, object?> { ["ID"] = 7L, ["share"] = 0.25, ["name"] = "x", ["on"] = true, ["ie_id"] = new Dictionary<object, object?> { [1L] = 900101L, [2L] = 5L } };
        var (texts, packed) = Content.UnpackRows(Content.PackRows(new() { ["skill"] = new() { [7] = row } }));
        var back = Content.UnpackRow(texts, packed["skill"][7]);
        Expect(back["ID"] is 7L && back["share"] is 0.25 && back["name"] is "x" && back["on"] is true && (back["ie_id"] as Lua.Table)?[1L] is 900101L, "Programme: Zeilen der Tabellen hin und zurück");
        // The client's table file: "skill" stands in it, "buff" only says that it is the same table (number 1)
        var inner = new LuaTable(new LuaTable(new LuaTable(8L)));
        var file = Pickle.Pack(new LuaTable().Set("skill", new LuaTable("one").Set(5L, new LuaTable().Set("ID", 5L).Set("deep", inner))));
        var tables = new ClientTables([.. file[..^1], 8, 4, .. "buff"u8, 14, 1, 0]);
        static object? First(object? t) => (t as Dictionary<object, object?>)?.GetValueOrDefault(1L);
        var rows = tables.Rows("skill", "nothing", "buff");
        foreach (var name in new[] { "skill", "buff" })
        {
            var (keys, rowOf) = rows[name];
            Expect(keys.Contains(5) && rowOf(5) is { } five && five["ID"] is 5L && First(First(First(five["deep"]))) is 8L && rowOf(6) is null, $"Programme: einzelne Zeilen aus der Tabellendatei ({name})");
        }
        Expect(rows["nothing"].Keys.Count == 0, "Programme: eine Tabelle, die fehlt, hält nichts auf");
        // The text functions of Lua with their patterns
        static string Said(object?[] r) => string.Join(" ", r.Select(Lua.Show));
        var words = LuaPatterns.Each("one two3", "%a+");
        Expect(Said(LuaPatterns.Match("quegui_12", "quegui_(%d+)")) == "12" && Said(LuaPatterns.Match("a/b/c.lua", ".+/(.+)%.lua")) == "c" && Said(LuaPatterns.Match("  x ", "^%s*(.-)%s*$")) == "x" && Said(LuaPatterns.Match("abc", "^b")) == "nil"
            && Said(LuaPatterns.Match("f(a(b)c)", "%(([^()]*)%)")) == "b" && Said(LuaPatterns.Match("k=[=v]", "()=(%p)")) == "2 [" && Said(LuaPatterns.Match("abab", "(ab)%1")) == "ab", "Programme: Muster in Texten finden");
        Expect(Said(LuaPatterns.Find("boss_4_king", "_%d")) == "5 6" && Said(LuaPatterns.Find("a.b", ".", 2, true)) == "2 2" && Said(LuaPatterns.Find("a.b", "(%.)(b?)")) == "2 3 . b" && Said(LuaPatterns.Find("abc", "", 10)) == "nil"
            && Said(words([])) == "one" && Said(words([])) == "two" && Said(words([])) == "nil", "Programme: wo sie stehen, und eines nach dem anderen");
        Expect(Said(LuaPatterns.Replace("hi myname, myname", "myname", "Rat", 1000, (_, _) => null)) == "hi Rat, Rat 2" && Said(LuaPatterns.Replace("go [q_sound event='x'] ", "%[q_sound(.*)%]", "", 1000, (_, _) => null)) == "go   1"
            && Said(LuaPatterns.Replace("ab", "(%w)", "<%1%0%%>", 1000, (_, _) => null)) == "<aa%><bb%> 2" && Said(LuaPatterns.Replace("a b", "[^ ]+", 5L, 1, (_, with) => with[0] + "!")) == "a! b 1", "Programme: Text ersetzen");
        var answers = System.Text.Json.Nodes.JsonNode.Parse(Content.Answers(tables, ["skill 5 6", "skill", "nothing", "nothing 1", "buff x", "*", "files Bgm .txt", "buff ~ON", "skill ~On", "skill *", "text bgm .txt", "lines 0-1 BGM bgm .txt", "bytes 3 4 bgm .txt"], ["a/bgm_1.txt", "a/bgm_1.bin", "b.txt"], f => System.Text.Encoding.UTF8.GetBytes("in " + f)))!;
        Expect((long)answers["skill 5 6"]!["5"]!["ID"]! == 5 && answers["skill 5 6"]!["6"] is null && (string)answers["skill"]!["1"]! == "one" && (string)answers["nothing"]! == "no such table" && ((string)answers["nothing 1"]!).StartsWith("no such")
            && (string)answers["buff x"]!["x"]! == "only numbers" && answers["*"]!.ToJsonString() == "{\"buff\":2,\"skill\":2}", $"Programme: Fragen an die Tabellen des Clients: {answers["*"]!.ToJsonString()}");

        Expect((long)answers["buff ~ON"]!["all"]! >= 0 && answers["buff ~ON"]!["first"] is System.Text.Json.Nodes.JsonObject, $"Programme: Zeilen mit einem Wort finden: {answers["buff ~ON"]!.ToJsonString()}");
        Expect((string)answers["skill ~On"]!["first"]!["1"]! == "one" && (string)answers["skill *"]!["1"]! == "one" && answers["text bgm .txt"]!.ToJsonString() == "{\"a/bgm_1.txt\":\"in a/bgm_1.txt\"}", "Programme: ganze Tabellen und der Inhalt von Dateien");
        Expect(answers["bytes 3 4 bgm .txt"]!.ToJsonString() == "{\"a/bgm_1.txt\":\"14 bytes: 612F6267\"}", $"Programme: einzelne Bytes einer Datei: {answers["bytes 3 4 bgm .txt"]!.ToJsonString()}");
        Expect(answers["lines 0-1 BGM bgm .txt"]!.ToJsonString() == "{\"a/bgm_1.txt\":{\"lines\":1,\"hits\":1,\"some\":[\"1: in a/bgm_1.txt\"]}}"
            && Content.LinesWith("one\r\nWater here\nthree\nfour\nwater", "water", 1, 1).ToJsonString() == "{\"lines\":5,\"hits\":2,\"some\":[\"1: one\",\"2: Water here\",\"3: three\",\"4: four\",\"5: water\"]}", $"Programme: nur die Zeilen mit einem Wort: {answers["lines 0-1 BGM bgm .txt"]!.ToJsonString()}");
        Expect(answers["files Bgm .txt"]!.ToJsonString() == "{\"all\":1,\"first\":[\"a/bgm_1.txt\"]}", "Programme: Fragen nach Dateien des Clients");
        Expect(Content.Answered(["# a remark", "", "skill 5 6"]).SequenceEqual(["# a remark", "", "# answered: skill 5 6"]), "Programme: beantwortete Fragen werden nicht noch einmal gestellt");
        var mine = new SortedDictionary<string, byte[]>(StringComparer.Ordinal) { ["combat/passive/900001.luac"] = Code(APassive), ["combat/skill/900301.luac"] = Code(ASkill), ["combat/buff/1090002.luac"] = Code(ABuff), ["combat/passive/2101999.luac"] = Code(AStar) };
        Expect(Content.UnpackScripts(Content.PackScripts(mine)).All(p => p.Value.AsSpan().SequenceEqual(mine[p.Key])), "Programme: gepackt und wieder da");
        (IReadOnlyCollection<long>, Func<long, Dictionary<object, object?>?>) Has(params long[] ids) => (ids, id => ids.Contains(id) ? new() { ["ID"] = id } : null);
        var reached = Content.ScriptRows(mine, new() { ["skill"] = Has(900301, 900302), ["effect"] = Has(900101, 900102), ["buff"] = Has(1090002, 1090003), ["passive"] = Has(900001), ["dummy"] = Has(), ["projectile"] = Has(), ["charge"] = Has(5) },
            [(900301, 5), (900302, 5)], [900301], new HashSet<int>(), [900001]);
        Expect(reached["skill"].Count == 1 && reached["effect"].Keys.SequenceEqual([900101]) && reached["buff"].Keys.SequenceEqual([1090002]), "Programme: nur die Zeilen, die die Klassen erreichen");
        // An effect that only its row knows of puts a thing on the ground, and the thing uses a skill
        static Dictionary<object, object?> Entry(params (object, object?)[] all) => all.ToDictionary(x => x.Item1, x => x.Item2);
        (IReadOnlyCollection<long>, Func<long, Dictionary<object, object?>?>) One(long id, Dictionary<object, object?> entry) => ([id], i => i == id ? entry : null);
        var chain = Content.ScriptRows(new SortedDictionary<string, byte[]>(StringComparer.Ordinal), new()
        {
            ["skill"] = One(900311, Entry(("ID", 900311L), ("ie_id", Entry((1L, 900111L))))), ["effect"] = One(900111, Entry(("ID", 900111L), ("addition_result2", 6L), ("addition_params2", Entry((1L, 900502L), (2L, 50L))))),
            ["dummy"] = One(900502, Entry(("ID", 900502L))), ["buff"] = Has(), ["passive"] = Has(), ["projectile"] = Has(), ["charge"] = Has(),
        }, [(900311, 5)], [900311], new HashSet<int>(), []);
        Expect(chain["dummy"].Keys.SequenceEqual([900502]), "Programme: auch die Dinge, die eine Wirkung am Boden lässt");

        // A fight with them. The skill starts slowly until the passive has given its buff, the passive makes the effect stronger.
        const long pid = 77;
        var at = new Place(5, 0, 0, 0, 0);
        var sent = new List<object?[]>();
        var moved = new List<int>();
        var purse = new Resources(3, false);
        var (his, theirs, shown) = (new List<object?[]>(), new List<object?[]>(), new List<object?[]>()); // what his own client hears of the programs, what the others hear, and whoever sees him for the first time
        void Heard(List<object?[]> who, int type, byte[] frame) { if (type == World.ScriptFrame) lock (sent) who.Add(Pickle.Unpack(frame)); }
        bool away = false;
        var fight = new Fight((_, _, _, _) => { }, (_, _, m) => { lock (sent) sent.Add(m); }, (_, _) => { }, id => id == pid && !away ? at : null, (_, _, _) => { }, _ => Stats.Bare, _ => purse, (_, type, frame) => { lock (moved) moved.Add(type); Heard(his, type, frame); },
            (_, _, frames) => { foreach (var (type, frame) in frames) Heard(shown, type, frame); }, _ => [pid]) { ToOthers = (_, _, type, frame) => Heard(theirs, type, frame) };
        var enemy = fight.Add(new Quests.Npc(615, 900077, 100, 0, 0, 0, [], Levels.Last), 5);
        enemy.Hp = 1e9;
        static Lua.Table Row(params (string Name, object? Value)[] all) { var t = new Lua.Table(); foreach (var (name, value) in all) t[name] = value; return t; }
        Lua.Table? RowOf(string kind, int id) => (kind, id) switch
        {
            ("skill", 900301) => Row(("cast_time", 60L), ("launch_time", 20L), ("cd", 1000L), ("cast_distance", 500L), ("ie_id", Lua.Table.Of(900102L)), ("cost_property", Lua.Table.Of("KP")), ("cost_point_type", Lua.Table.Of(1L)), ("cost_point_value", Lua.Table.Of(1L))),
            ("skill", 900302) => Row(("launch_time", 400L), ("cast_distance", 2000L), ("cast_target_relation", 1L), ("ie_id", Lua.Table.Of(900103L)), ("ie_time", Lua.Table.Of(300L))),
            ("skill", 900303) => Row(("launch_time", 300L), ("ie_id", Lua.Table.Of(900104L)), ("ie_time", Lua.Table.Of(0L))),
            ("skill", 900304) => Row(("launch_time", 300L), ("client_move", true), ("ie_id", Lua.Table.Of(900104L)), ("ie_time", Lua.Table.Of(0L))),
            ("effect", 900103) => Row(("effect_type", 4L), ("IFF", 1L), ("target_require", 2L), ("target_relation", 1L), ("range_type", 2L), ("range_param1", 280L), ("ratio1", 1.0), ("resource", 1L)),
            ("effect", 900104) => Row(("IFF", 2L), ("target_require", 3L), ("target_relation", 5L), ("range_type", 1L), ("addition_result1", 4L),
                ("addition_params1", new Lua.Table { [1L] = -1400L, [3L] = "相对自己", [4L] = "同自己", [5L] = 4000L })),
            ("effect", 900101 or 900102) => Row(("effect_type", 4L), ("IFF", 1L), ("range_type", 1L), ("ratio1", 1.0), ("resource", 1L)),
            ("level", 900101) => new Lua.Table { ["ref_type"] = 1L, ["ref_value"] = 900301L, [2L] = Row(("basic_value", 50000L)) },
            ("buff", 1090002) => Row(("duration", 5000L), ("max_stack", 3L)),
            ("passive", 900001) => Row(("custom_params", Row(("more", 0.5))), ("interested_skills", Lua.Table.Of(900301L))),
            _ => null,
        };
        var perks = new Perks([900001]);
        Expect(!fight.HasPrograms && fight.UsePrograms(true, new Library(name => mine.GetValueOrDefault(name + ".luac"), RowOf)) && fight.HasPrograms, "Programme: lassen sich einschalten");
        fight.Learn(pid, perks);
        Expect(perks.Cooldown(900301) == 600, "Programme: eine Passive verkürzt die Abklingzeit");
        // Message 523: which field of which row is how much more now. The client leaves such changes to the server, so without it the player saw the old cooldown.
        LuaTable? Told(List<object?[]> who, params object[] path) { lock (sent) return who.Where(m => m is [523L, pid, LuaTable, ..]).Select(m => path.Aggregate(m[2], (t, step) => (t as LuaTable)?[step]) as LuaTable).LastOrDefault(t => t is not null); }
        object[] cooldown = [1387L, 900301L, "cd"], stronger = [1391L, 900101L, "ratio1"];
        Expect(Told(his, cooldown) is { } less && less["add"] is -400L && Told(his, stronger) is { } more && more["rat"] is 0.5 && more["ex_rat"] is 1.0 && Told(theirs, cooldown) is not null, "Programme: die Clients hören, was sich an ihren Zeilen ändert");
        fight.Show(pid + 1, pid);
        Expect(Told(shown, cooldown)?["add"] is -400L, "Programme: wer ihn zum ersten Mal sieht, hört es auch");
        away = true;
        fight.Learn(pid, new Perks([]));
        Expect(Told(his, cooldown)?["is_clear"] is null, "Programme: unterwegs zu einer anderen Karte hört er nichts");
        away = false;
        shown.Clear();
        fight.Show(pid, pid);
        Expect(Told(shown, cooldown)?["is_clear"] is true && Told(shown, stronger)?["is_clear"] is true, "Programme: danach hört er auch, was wieder wie vorher ist");
        fight.Learn(pid, perks);
        Expect(perks.Cooldown(900301) == 600 && Told(his, cooldown)?["add"] is -400L, "Programme: und was von jetzt an gilt");
        purse.Put(Resources.OfPoints, 3);
        var body = new byte[45];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(body, 900301);
        async Task Until(Func<bool> done) { for (int i = 0; i < 200 && !done(); i++) await Task.Delay(10, stop); }
        int Hits() { lock (sent) return sent.Count(m => m[0] is World.CombatResult && m[18] is 900101); }
        bool Buffed(int what) { lock (sent) return sent.Any(m => m[0] is int n && n == what); }
        fight.Cast(pid, at, new World.Cast(900301, enemy.Npc.Uid, body));
        Expect(Hits() == 0, "Programme: die Fähigkeit wirkt erst nach ihrer Zeit");
        await Until(() => Buffed(Buffs.End));
        double blow = Stats.Bare.Attack * Stats.Bare.Power * 1.5 * 2;
        double lost = 1e9 - enemy.Hp;
        Expect(Hits() == 1 && lost > blow * 0.85 && lost < blow * 1.75, $"Programme: Wirkung, um die Hälfte stärker und dann doppelt: {lost:0} bei {blow:0}");
        bool usual;
        lock (sent) usual = sent.Any(m => m[0] is World.CombatResult && m[18] is 900102);
        Expect(!usual, "Programme: was das Programm selbst macht, kommt nicht noch einmal aus der Tabelle");
        Expect(Buffed(Buffs.Begin) && purse.Points == 2, $"Programme: Treffer gibt den Buff, sein Programm hört schon vom ersten Stapel, beendet ihn und setzt die Punkte: {purse.Points}");
        fight.Know(pid, new("T", 3, 0, 100, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int> { [(900301, false)] = 2 }));
        double health = 0;
        bool atOnce = false;
        for (int i = 0; i < 5 && !atOnce; i++) // the buff only lasts 30 ms, a busy computer may miss that
        {
            int before = Hits();
            health = enemy.Hp;
            fight.Give(pid, 1090002);
            fight.Give(pid, 1090002);
            fight.Cast(pid, at, new World.Cast(900301, enemy.Npc.Uid, body));
            atOnce = Hits() == before + 1;
            if (!atOnce) await Until(() => Hits() == before + 1);
        }
        Expect(atOnce, "Programme: mit dem Buff wirkt die Fähigkeit sofort");
        Expect(health - enemy.Hp > 50000 * 2 * 0.9, $"Programme: auf Stufe 2 kommt dazu, was die Stufe bringt: {health - enemy.Hp:0}");

        // Used while the one before is about to hit: that one hits first, so the buff it gives already counts for the next. Otherwise it is slow again, only sometimes
        await Task.Delay(100, stop); // the buff is gone
        int hit = Hits();
        fight.Cast(pid, at, new World.Cast(900301, enemy.Npc.Uid, body));
        bool slow = Hits() == hit;
        fight.Cast(pid, at, new World.Cast(900301, enemy.Npc.Uid, body));
        await Until(() => Hits() >= hit + 2);
        Expect(slow && Hits() == hit + 2, $"Programme: kurz vor dem Treffer kommt schon die nächste, und dessen Buff zählt für sie ({Hits() - hit} Treffer)");
        await Task.Delay(100, stop);

        // What strikes around its target strikes there, also from 18 metres away. The client of a player tells his own place along with it.
        World.Cast Using(int skill, long time)
        {
            var with = new byte[45];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(with, skill);
            return new(skill, enemy.Npc.Uid, with) { Time = time };
        }
        int Struck(int effect) { lock (sent) return sent.Count(m => m[0] is World.CombatResult && Equals(Convert.ToInt32(m[18]), effect)); }
        at = at with { X = -1700 };
        fight.Cast(pid, at, Using(900302, 1_000_000));
        await Until(() => Struck(900103) == 1);
        Expect(Struck(900103) == 1, "Programme: was um das Ziel herum einschlägt, trifft es auch aus 18 Metern");
        await Task.Delay(200, stop);
        // The next skill seems to come too early here, but the client has seen the hit already: its two times say so.
        fight.Cast(pid, at, Using(900302, 2_000_000));
        fight.Cast(pid, at, Using(900303, 2_000_350));
        Expect(Struck(900103) == 2, "Programme: ein Treffer geht nicht verloren, weil die nächste Fähigkeit schneller hier war");
        fight.Cast(pid, at, Using(900302, 3_000_000));
        fight.Cast(pid, at, Using(900303, 3_000_050));
        await Task.Delay(400, stop);
        Expect(Struck(900103) == 2, "Programme: wer wirklich vorher abbricht, trifft nicht");
        // A leap back: the client of the player waits for the server, unless the skill says that it moves by itself.
        int Moves() { lock (moved) return moved.Count(t => t == World.MoveToPosition); }
        Expect(Moves() == 2 && fight.IsCarried(pid), $"Programme: ein Spieler springt mit seiner Fähigkeit zurück ({Moves()})");
        fight.Cast(pid, at, Using(900304, 4_000_000));
        Expect(Moves() == 2, "Programme: außer sein Client bewegt ihn selbst");
        int struck = Struck(900103);
        fight.Cast(pid, at, Using(900302, 5_000_000));
        fight.Fall(pid);
        await Task.Delay(400, stop);
        Expect(Struck(900103) == struck && fight.Rise(pid), "Programme: wer fällt, trifft auch nicht mehr");
        at = at with { X = 0 };
        await Task.Delay(300, stop);

        // A star of the Astral Essence: its passive makes every hit stronger by what its property says, also when that changes
        Expect(Content.StarPassivesOf(mine) is { Count: 1 } stars && stars["prop_num_galaxy_1"] is [2101999], "Programme: zu welcher Eigenschaft eines Sterns sie gehören");
        async Task<double> Blow(double star)
        {
            fight.Know(pid, new("T", 3, 0, 100, 0, new Dictionary<long, int>(), new LuaTable(), new Dictionary<(int, bool), int>(), new Dictionary<int, double> { [695] = star }));
            if (perks.Passives.Length == 1) fight.Learn(pid, perks = new Perks([900001, 2101999]));
            double had = enemy.Hp;
            int before = Hits();
            for (int i = 0; i < 8; i++)
            {
                fight.Give(pid, 1090002);
                fight.Give(pid, 1090002);
                fight.Cast(pid, at, new World.Cast(900301, enemy.Npc.Uid, body));
                await Task.Delay(100, stop); // the skill is over and its buffs are gone
            }
            await Until(() => Hits() >= before + 8); // one lands later when its buffs were over before the skill began
            return had - enemy.Hp;
        }
        double without = await Blow(0), with = await Blow(9);
        Expect(with > without * 5 && with < without * 20, $"Programme: ein Stern macht jeden Treffer stärker: {without:0} und {with:0}");
        lock (sent) his.Clear();
        fight.Cast(pid, at, Using(900301, 5_000_000));
        fight.Learn(pid, perks = new Perks([2101999]));
        object?[]? last;
        lock (sent) last = his.LastOrDefault(m => m is [523L, ..]);
        Expect(last is [523L, pid, LuaTable, 5_000_000L, 9L, 0L] && Told(his, cooldown)?["is_clear"] is true, "Programme: eine Änderung gehört zur laufenden Fähigkeit, die davon nicht anders wird");
        fight.Learn(pid, perks = new Perks([900001, 2101999]));
        Expect(Told(his, cooldown)?["add"] is -400L && fight.UsePrograms(false) && !fight.HasPrograms && perks.Cooldown(900301) == 0 && Told(his, cooldown)?["is_clear"] is true, "Programme: lassen sich abschalten, und alles ist wieder wie vorher");
    }
}
