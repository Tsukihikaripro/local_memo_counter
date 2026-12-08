using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Microsoft.Data.Sqlite;

public enum SqliteOpenMode
{
    ReadWriteCreate = 0,
    ReadWrite = 1,
    ReadOnly = 2,
    Memory = 3
}

public enum SqliteCacheMode
{
    Default = 0,
    Private = 1,
    Shared = 2
}

public sealed class SqliteConnectionStringBuilder
{
    public string DataSource { get; set; } = string.Empty;
    public SqliteOpenMode Mode { get; set; } = SqliteOpenMode.ReadWriteCreate;
    public SqliteCacheMode Cache { get; set; } = SqliteCacheMode.Default;

    public override string ToString() => DataSource;
}

internal static class WinSqlite3
{
    private const string DllName = "winsqlite3.dll";

    public const int SQLITE_OK = 0;
    public const int SQLITE_ROW = 100;
    public const int SQLITE_DONE = 101;
    public const int SQLITE_NULL = 5;
    public static readonly IntPtr SQLITE_TRANSIENT = new IntPtr(-1);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
    public static extern int sqlite3_open16(string filename, out IntPtr ppDb);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_close_v2(IntPtr db);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_busy_timeout(IntPtr db, int ms);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
    public static extern int sqlite3_prepare16_v2(IntPtr db, IntPtr zSql, int nByte, out IntPtr ppStmt, out IntPtr pzTail);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_step(IntPtr stmt);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_finalize(IntPtr stmt);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_bind_parameter_index(IntPtr stmt, byte[] zName);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_bind_null(IntPtr stmt, int index);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_bind_int(IntPtr stmt, int index, int value);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_bind_int64(IntPtr stmt, int index, long value);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_bind_double(IntPtr stmt, int index, double value);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
    public static extern int sqlite3_bind_text16(IntPtr stmt, int index, string value, int n, IntPtr destructor);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_column_count(IntPtr stmt);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr sqlite3_column_name16(IntPtr stmt, int iCol);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_column_type(IntPtr stmt, int iCol);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr sqlite3_column_text16(IntPtr stmt, int iCol);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_column_int(IntPtr stmt, int iCol);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern long sqlite3_column_int64(IntPtr stmt, int iCol);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern double sqlite3_column_double(IntPtr stmt, int iCol);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr sqlite3_errmsg16(IntPtr db);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    public static extern IntPtr sqlite3_backup_init(IntPtr destination, string destinationName, IntPtr source, string sourceName);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_backup_step(IntPtr backup, int pageCount);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int sqlite3_backup_finish(IntPtr backup);

    public static string GetErrorMessage(IntPtr db)
    {
        if (db == IntPtr.Zero) return "SQLite error (null db handle)";
        var ptr = sqlite3_errmsg16(db);
        return ptr != IntPtr.Zero ? (Marshal.PtrToStringUni(ptr) ?? "SQLite error") : "SQLite error";
    }
}

public sealed class SqliteConnection : IDisposable, IAsyncDisposable
{
    private readonly string _dataSource;
    internal IntPtr Handle { get; private set; }

    public SqliteConnection(string connectionString)
    {
        _dataSource = ParseDataSource(connectionString);
    }

    private static string ParseDataSource(string cs)
    {
        if (string.IsNullOrWhiteSpace(cs)) return "./data/memocounter.db";
        if (!cs.Contains('=')) return cs.Trim();
        foreach (var part in cs.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            if (kv.Length == 2 &&
                (kv[0].Trim().Equals("Data Source", StringComparison.OrdinalIgnoreCase) ||
                 kv[0].Trim().Equals("DataSource", StringComparison.OrdinalIgnoreCase)))
            {
                return kv[1].Trim();
            }
        }
        return cs.Trim();
    }

    public Task OpenAsync()
    {
        if (Handle == IntPtr.Zero)
        {
            var fullPath = System.IO.Path.GetFullPath(_dataSource);
            var dir = System.IO.Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir))
            {
                System.IO.Directory.CreateDirectory(dir);
            }

            int rc = WinSqlite3.sqlite3_open16(fullPath, out var db);
            if (rc != WinSqlite3.SQLITE_OK)
            {
                var msg = WinSqlite3.GetErrorMessage(db);
                if (db != IntPtr.Zero) WinSqlite3.sqlite3_close_v2(db);
                throw new InvalidOperationException($"Failed to open SQLite database '{fullPath}': {msg} (rc={rc})");
            }
            WinSqlite3.sqlite3_busy_timeout(db, 5000);
            Handle = db;
        }
        return Task.CompletedTask;
    }

    public SqliteCommand CreateCommand() => new SqliteCommand(this);

    public void BackupDatabase(SqliteConnection destination)
    {
        if (Handle == IntPtr.Zero || destination.Handle == IntPtr.Zero)
            throw new InvalidOperationException("Both SQLite connections must be open before backup.");

        IntPtr backup = WinSqlite3.sqlite3_backup_init(destination.Handle, "main", Handle, "main");
        if (backup == IntPtr.Zero)
            throw new InvalidOperationException($"SQLite backup init error: {WinSqlite3.GetErrorMessage(destination.Handle)}");

        int stepResult = WinSqlite3.sqlite3_backup_step(backup, -1);
        int finishResult = WinSqlite3.sqlite3_backup_finish(backup);
        if (stepResult != WinSqlite3.SQLITE_DONE || finishResult != WinSqlite3.SQLITE_OK)
            throw new InvalidOperationException($"SQLite backup error ({stepResult}/{finishResult}): {WinSqlite3.GetErrorMessage(destination.Handle)}");
    }

    public static void ClearAllPools()
    {
    }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero)
        {
            WinSqlite3.sqlite3_close_v2(Handle);
            Handle = IntPtr.Zero;
        }
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }
}

public sealed class SqliteParameterCollection
{
    internal List<(string Name, object? Value)> Items { get; } = new();

    public void AddWithValue(string parameterName, object? value)
    {
        Items.Add((parameterName, value));
    }
}

public sealed class SqliteCommand : IDisposable, IAsyncDisposable
{
    private readonly SqliteConnection _connection;
    public string CommandText { get; set; } = string.Empty;
    public SqliteParameterCollection Parameters { get; } = new();

    public SqliteCommand(SqliteConnection connection)
    {
        _connection = connection;
    }

    internal void BindParameters(IntPtr stmt)
    {
        foreach (var (name, val) in Parameters.Items)
        {
            var utf8Name = Encoding.UTF8.GetBytes(name + "\0");
            int idx = WinSqlite3.sqlite3_bind_parameter_index(stmt, utf8Name);
            if (idx <= 0) continue;

            if (val is null || val is DBNull)
            {
                WinSqlite3.sqlite3_bind_null(stmt, idx);
            }
            else if (val is int i)
            {
                WinSqlite3.sqlite3_bind_int(stmt, idx, i);
            }
            else if (val is long l)
            {
                WinSqlite3.sqlite3_bind_int64(stmt, idx, l);
            }
            else if (val is double d)
            {
                WinSqlite3.sqlite3_bind_double(stmt, idx, d);
            }
            else if (val is bool b)
            {
                WinSqlite3.sqlite3_bind_int(stmt, idx, b ? 1 : 0);
            }
            else
            {
                var str = Convert.ToString(val, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
                WinSqlite3.sqlite3_bind_text16(stmt, idx, str, -1, WinSqlite3.SQLITE_TRANSIENT);
            }
        }
    }

    public Task<int> ExecuteNonQueryAsync()
    {
        if (_connection.Handle == IntPtr.Zero)
            throw new InvalidOperationException("Connection is not open.");

        var sql = CommandText ?? string.Empty;
        IntPtr sqlPtr = Marshal.StringToHGlobalUni(sql);
        try
        {
            IntPtr currentPtr = sqlPtr;
            while (Marshal.ReadInt16(currentPtr) != 0)
            {
                int rc = WinSqlite3.sqlite3_prepare16_v2(_connection.Handle, currentPtr, -1, out IntPtr stmt, out IntPtr tail);
                if (rc != WinSqlite3.SQLITE_OK)
                {
                    throw new InvalidOperationException($"SQLite prepare error: {WinSqlite3.GetErrorMessage(_connection.Handle)}");
                }

                if (stmt != IntPtr.Zero)
                {
                    try
                    {
                        BindParameters(stmt);
                        int stepRc = WinSqlite3.sqlite3_step(stmt);
                        if (stepRc != WinSqlite3.SQLITE_DONE && stepRc != WinSqlite3.SQLITE_ROW && stepRc != WinSqlite3.SQLITE_OK)
                        {
                            throw new InvalidOperationException($"SQLite step error ({stepRc}): {WinSqlite3.GetErrorMessage(_connection.Handle)}");
                        }
                    }
                    finally
                    {
                        WinSqlite3.sqlite3_finalize(stmt);
                    }
                }

                if (tail == IntPtr.Zero || tail == currentPtr)
                {
                    break;
                }
                currentPtr = tail;
            }
        }
        finally
        {
            Marshal.FreeHGlobal(sqlPtr);
        }

        return Task.FromResult(1);
    }

    public Task<SqliteDataReader> ExecuteReaderAsync()
    {
        if (_connection.Handle == IntPtr.Zero)
            throw new InvalidOperationException("Connection is not open.");

        var sql = CommandText ?? string.Empty;
        IntPtr sqlPtr = Marshal.StringToHGlobalUni(sql);
        try
        {
            int rc = WinSqlite3.sqlite3_prepare16_v2(_connection.Handle, sqlPtr, -1, out IntPtr stmt, out _);
            if (rc != WinSqlite3.SQLITE_OK || stmt == IntPtr.Zero)
            {
                throw new InvalidOperationException($"SQLite prepare reader error: {WinSqlite3.GetErrorMessage(_connection.Handle)}");
            }
            BindParameters(stmt);
            return Task.FromResult(new SqliteDataReader(stmt, _connection.Handle));
        }
        finally
        {
            Marshal.FreeHGlobal(sqlPtr);
        }
    }

    public void Dispose() { }
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public sealed class SqliteDataReader : IDisposable, IAsyncDisposable
{
    private IntPtr _stmt;
    private readonly IntPtr _connectionHandle;
    private readonly Dictionary<string, int> _ordinals = new(StringComparer.OrdinalIgnoreCase);

    internal SqliteDataReader(IntPtr stmt, IntPtr connectionHandle)
    {
        _stmt = stmt;
        _connectionHandle = connectionHandle;
        int count = WinSqlite3.sqlite3_column_count(_stmt);
        for (int i = 0; i < count; i++)
        {
            var ptr = WinSqlite3.sqlite3_column_name16(_stmt, i);
            var name = ptr != IntPtr.Zero ? Marshal.PtrToStringUni(ptr) : null;
            if (!string.IsNullOrEmpty(name) && !_ordinals.ContainsKey(name))
            {
                _ordinals[name] = i;
            }
        }
    }

    public Task<bool> ReadAsync()
    {
        if (_stmt == IntPtr.Zero) return Task.FromResult(false);
        int rc = WinSqlite3.sqlite3_step(_stmt);
        if (rc == WinSqlite3.SQLITE_ROW) return Task.FromResult(true);
        if (rc == WinSqlite3.SQLITE_DONE) return Task.FromResult(false);
        throw new InvalidOperationException($"SQLite read error ({rc}): {WinSqlite3.GetErrorMessage(_connectionHandle)}");
    }

    public int GetOrdinal(string name)
    {
        if (_ordinals.TryGetValue(name, out int idx))
            return idx;
        throw new IndexOutOfRangeException($"Column '{name}' not found.");
    }

    public bool IsDBNull(int ordinal) => WinSqlite3.sqlite3_column_type(_stmt, ordinal) == WinSqlite3.SQLITE_NULL;

    public string GetString(int ordinal)
    {
        var ptr = WinSqlite3.sqlite3_column_text16(_stmt, ordinal);
        return ptr != IntPtr.Zero ? (Marshal.PtrToStringUni(ptr) ?? string.Empty) : string.Empty;
    }

    public int GetInt32(int ordinal) => WinSqlite3.sqlite3_column_int(_stmt, ordinal);

    public long GetInt64(int ordinal) => WinSqlite3.sqlite3_column_int64(_stmt, ordinal);

    public double GetDouble(int ordinal) => WinSqlite3.sqlite3_column_double(_stmt, ordinal);

    public void Dispose()
    {
        if (_stmt != IntPtr.Zero)
        {
            WinSqlite3.sqlite3_finalize(_stmt);
            _stmt = IntPtr.Zero;
        }
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }
}
