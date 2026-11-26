namespace HotKeysPlugin;

using Microsoft.Data.Sqlite;
using SystemGameManager.Config;

class HotKey
{
    public const string TABLE_NAME = "HotKey";

    public string Name { get; set; }
    public string? Description { get; set; }
    public int? MusicVolumePercent { get; set; }
    public int? GameVolumePercent { get; set; }
    public string? AudioOutputDevice { get; set; }
    public string KeyCodes { get; set; }
    public string? GameSerializedName { get; set; }

    public HotKey(string name, string keyCodes = "", string? description = null, int? musicVolumePercent = null, int? gameVolumePercent = null, string? audioOutputDevice = null, string? gameSerializedName = null)
    {
        Name = name;
        KeyCodes = keyCodes;
        Description = description;
        MusicVolumePercent = musicVolumePercent;
        GameVolumePercent = gameVolumePercent;
        AudioOutputDevice = audioOutputDevice;
        GameSerializedName = gameSerializedName;
    }

    public HashSet<int> GetKeySet()
    {
        var keys = new HashSet<int>();
        foreach (var part in (KeyCodes ?? string.Empty).Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, out var id)) keys.Add(id);
        }
        return keys;
    }

    private static HotKey[]? cache;

    public static HotKey[] GetHotKeys()
    {
        string databasePath = Path.GetFullPath(GlobalConfig.Settings.DatabaseConfig.DatabaseFile);
        if (!File.Exists(databasePath))
        {
            return [];
        }

        using var connection = OpenDatabase(databasePath);
        EnsureTable(connection);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Name, Description, MusicVolumePercent, GameVolumePercent,
                   AudioOutputDevice, KeyCodes, GameSerializedName
            FROM HotKey;
            """;
        using var reader = command.ExecuteReader();
        var hotKeys = new List<HotKey>();
        while (reader.Read())
        {
            hotKeys.Add(new HotKey(
                reader.GetString(0),
                reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.IsDBNull(2) ? null : Convert.ToInt32(reader.GetValue(2)),
                reader.IsDBNull(3) ? null : Convert.ToInt32(reader.GetValue(3)),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(6) ? null : reader.GetString(6)));
        }
        return [.. hotKeys];
    }

    public static HotKey[] GetCachedHotKeys() => cache ??= GetHotKeys();

    public static void Save(HotKey hotKey)
    {
        using var connection = OpenDatabase();
        EnsureTable(connection);
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE HotKey SET
                Description = $description,
                MusicVolumePercent = $musicVolumePercent,
                GameVolumePercent = $gameVolumePercent,
                AudioOutputDevice = $audioOutputDevice,
                KeyCodes = $keyCodes,
                GameSerializedName = $gameSerializedName
            WHERE Name COLLATE NOCASE = $name;
            """;
        command.Parameters.AddWithValue("$name", hotKey.Name);
        command.Parameters.AddWithValue("$description", (object?)hotKey.Description ?? DBNull.Value);
        command.Parameters.AddWithValue("$musicVolumePercent", (object?)hotKey.MusicVolumePercent ?? DBNull.Value);
        command.Parameters.AddWithValue("$gameVolumePercent", (object?)hotKey.GameVolumePercent ?? DBNull.Value);
        command.Parameters.AddWithValue("$audioOutputDevice", (object?)hotKey.AudioOutputDevice ?? DBNull.Value);
        command.Parameters.AddWithValue("$keyCodes", hotKey.KeyCodes);
        command.Parameters.AddWithValue("$gameSerializedName", (object?)hotKey.GameSerializedName ?? DBNull.Value);
        if (command.ExecuteNonQuery() == 0)
        {
            command.CommandText = """
                INSERT INTO HotKey
                    (Name, Description, MusicVolumePercent, GameVolumePercent,
                     AudioOutputDevice, KeyCodes, GameSerializedName)
                VALUES
                    ($name, $description, $musicVolumePercent, $gameVolumePercent,
                     $audioOutputDevice, $keyCodes, $gameSerializedName);
                """;
            command.ExecuteNonQuery();
        }
        transaction.Commit();
        cache = null;
    }

    public static void Delete(string name)
    {
        string databasePath = Path.GetFullPath(GlobalConfig.Settings.DatabaseConfig.DatabaseFile);
        if (!File.Exists(databasePath))
        {
            return;
        }

        using var connection = OpenDatabase(databasePath);
        EnsureTable(connection);
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM HotKey WHERE Name COLLATE NOCASE = $name;";
        command.Parameters.AddWithValue("$name", name);
        command.ExecuteNonQuery();
        cache = null;
    }

    private static SqliteConnection OpenDatabase(string? databasePath = null)
    {
        databasePath ??= Path.GetFullPath(GlobalConfig.Settings.DatabaseConfig.DatabaseFile);
        string? databaseDirectory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(databaseDirectory))
        {
            Directory.CreateDirectory(databaseDirectory);
        }

        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath
        }.ToString());
        connection.Open();
        return connection;
    }

    private static void EnsureTable(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS HotKey (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL UNIQUE,
                Description TEXT NULL,
                MusicVolumePercent INTEGER NULL,
                GameVolumePercent INTEGER NULL,
                AudioOutputDevice TEXT NULL,
                KeyCodes TEXT,
                GameSerializedName TEXT NULL
            );
            """;
        command.ExecuteNonQuery();
    }
}
