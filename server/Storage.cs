namespace CloudriseReborn;

/// <summary>
/// Where the characters are kept. The game knows only this and no SQL, so that another database can take the place of <see cref="Database"/>.
/// A character is a table as the client knows it, plus one part for each of the keys below in the form their classes save and read.
/// </summary>
interface IStorage : IDisposable
{
    /// <summary>Parts of a character that are never sent to the client.</summary>
    const string QuestKey = "server_quests", PlaceKey = "server_place", ItemKey = "server_items", MallKey = "server_mall", MountKey = "server_mounts";
    const string PreferenceKey = "server_preferences";
    static readonly string[] Parts = [QuestKey, PlaceKey, ItemKey, MallKey, MountKey, PreferenceKey];

    /// <summary>The names of all characters, a name can be there more than once.</summary>
    List<string> Names();
    /// <summary>The highest id of a character, 0 if there is none.</summary>
    long LastId();
    bool HasCharacters(string account);
    /// <summary>In the order they were made. Contains everything that was handed over before, also what is not written yet. The tables belong to the caller.</summary>
    List<LuaTable> Load(string account);
    /// <summary>What was saved for the account last. Without "coins" if there was nothing yet.</summary>
    LuaTable LoadAccount(string account);

    // These only hand the change over and return at once. The tables must not be changed afterwards.
    void Add(string account, LuaTable actor);
    /// <summary>What belongs to all characters of an account, see <see cref="Wallet"/>.</summary>
    void SaveAccount(string account, LuaTable value);
    void Save(long pid, string part, LuaTable value);
    void Delete(long pid);

    /// <summary>Until this is disposed nothing is written. What is handed over in the meantime is then written as a whole or not at all.</summary>
    IDisposable Together();
    /// <summary>Waits until everything is really on the disk. False if that took too long.</summary>
    bool Flush(TimeSpan patience);
}
