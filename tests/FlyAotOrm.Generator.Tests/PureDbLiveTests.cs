#if NET10_0
using System.Data.Common;
using FlyAotOrm;
using PureDb.AdoNet;

namespace FlyAotOrm.Generator.Tests;

// PureDb live tests (net10.0 only: PureDb 1.1.0 ships a net10.0 asset).
// SQL-shape tests only assert strings; these run the real embedded engine
// (PureDb 1.1.0, .dbx file) to lock the SQLite-shaped behavior: double-quoted
// identifiers, qualified *, parameterized LIMIT/OFFSET, EXISTS, BETWEEN,
// RETURNING, @-prefixed parameters, strict types (bool -> INTEGER,
// DateTime/Guid -> TEXT, decimal -> REAL).
// Serial collection: embedded engines pin the temp file until released.
[CollectionDefinition("PureDbLive", DisableParallelization = true)]
public class PureDbLiveCollection { }

[Collection("PureDbLive")]
public sealed class PureDbLiveTests : IDisposable
{
    private readonly string _dir;
    private readonly PureDbConnection _connection;
    private readonly FlyDb _db;
    private readonly PureUserTable _users = new();
    private readonly PureOrderTable _orders = new();

    public PureDbLiveTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "flyaotorm-puredB-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        var connectionString = $"Data Source={Path.Combine(_dir, "test")}";
        using (var setup = new PureDbConnection(connectionString))
        {
            setup.Open();
            Execute(setup, "CREATE TABLE users (id INTEGER PRIMARY KEY, name TEXT NOT NULL, flag INTEGER, age INTEGER)");
            Execute(setup, "INSERT INTO users (id, name, flag, age) VALUES (1, 'alice', 1, 30), (2, 'bob', 0, 25), (3, 'carol', 1, 22)");
            using (var insert = setup.CreateCommand())
            {
                insert.CommandText = "INSERT INTO users (id, name, flag, age) VALUES (4, @path, 1, 30)";
                var parameter = insert.CreateParameter();
                parameter.ParameterName = "@path";
                parameter.Value = @"C:\new\test";
                insert.Parameters.Add(parameter);
                insert.ExecuteNonQuery();
            }
            Execute(setup, "CREATE TABLE orders (id INTEGER PRIMARY KEY, user_id INTEGER, amount INTEGER)");
            Execute(setup, "INSERT INTO orders (id, user_id, amount) VALUES (1, 1, 100), (2, 1, 5)");
        }

        _connection = new PureDbConnection(connectionString);
        _connection.Open();
        _db = new FlyDb(_connection, DbDialectKind.PureDb);
    }

    public void Dispose()
    {
        try { _connection.Dispose(); } catch { }
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public async Task SelectAll_ReturnsAllRows()
    {
        var rows = await _db.Select(_users).ToListAsync();
        Assert.True(rows.Count == 4, $"Expected 4 rows, got {rows.Count}.");
    }

    [Fact]
    public async Task WhereBool_ParameterizedAndInline()
    {
        Assert.Equal(3, (await _db.Select(_users).Where(_users.Flag.Eq(true)).ToListAsync()).Count);
        Assert.Equal(3, (await _db.Select(_users).Where(_users.Flag.Eq(true)).InlineParameters().ToListAsync()).Count);
        Assert.Single(await _db.Select(_users).Where(_users.Flag.Eq(false)).InlineParameters().ToListAsync());
    }

    [Fact]
    public async Task InlineString_BackslashesRoundTrip()
    {
        const string path = @"C:\new\test";
        Assert.Single(await _db.Select(_users).Where(_users.Name.Eq(path)).ToListAsync());
        Assert.Single(await _db.Select(_users).Where(_users.Name.Eq(path)).InlineParameters().ToListAsync());
        Assert.Empty(await _db.Select(_users).Where(_users.Name.Eq(@"C:\other\test")).InlineParameters().ToListAsync());
    }

    [Fact]
    public async Task Paging_ReturnsExpectedSlices()
    {
        var page1 = await _db.Select(_users).OrderBy(_users.Id.Asc()).Page(1, 2).ToListAsync();
        var page2 = await _db.Select(_users).OrderBy(_users.Id.Asc()).Page(2, 2).ToListAsync();
        Assert.Equal([1, 2], page1.Select(static u => u.Id));
        Assert.Equal([3, 4], page2.Select(static u => u.Id));
    }

    [Fact]
    public async Task JoinWithBetween_FiltersCorrectly()
    {
        var rows = await _db.Select(_users)
            .Join(_orders).On(_users.Id.Eq(_orders.UserId))
            .Where(_orders.Amount.Between(50, 200))
            .ToListAsync();
        Assert.Single(rows);
        Assert.Equal("alice", rows[0].Name);
    }

    [Fact]
    public async Task CountAsync_CountsFilteredRows()
    {
        Assert.Equal(4, await _db.Select(_users).Where(_users.Age.GreaterThan(20)).CountAsync());
    }

    [Fact]
    public async Task AnyAsync_ReturnsExistence()
    {
        Assert.True(await _db.Select(_users).Where(_users.Id.Eq(1)).AnyAsync());
        Assert.False(await _db.Select(_users).Where(_users.Id.Eq(999)).AnyAsync());
    }

    [Fact]
    public async Task Like_StartsWith_MatchesPrefix()
    {
        var rows = await _db.Select(_users).Where(_users.Name.StartsWith("a")).ToListAsync();
        Assert.Single(rows);
        Assert.Equal("alice", rows[0].Name);
    }

    [Fact]
    public async Task GeneratedCrud_RoundTripsIncludingReturningAndDelete()
    {
        await ExecuteAsync(_connection, """
create table generated_users (
    id INTEGER PRIMARY KEY,
    name TEXT NOT NULL,
    created_at TEXT NOT NULL
);
""");

        await GeneratedUserCrud.InsertAsync(
            _connection,
            new GeneratedUser { Name = "alice", CreatedAt = new DateTime(2026, 1, 1) },
            DbDialectKind.PureDb);

        var user = await GeneratedUserCrud.GetByIdAsync(_connection, 1, DbDialectKind.PureDb);
        Assert.NotNull(user);
        Assert.Equal("alice", user.Name);

        user.Name = "alice-updated";
        Assert.Equal(1, await GeneratedUserCrud.UpdateAsync(_connection, user, DbDialectKind.PureDb));

        // RETURNING returns the auto-allocated INTEGER primary key plus all columns.
        var returned = await GeneratedUserCrud.InsertReturningAsync(
            _connection,
            new GeneratedUser { Name = "bob", CreatedAt = new DateTime(2026, 1, 2) },
            DbDialectKind.PureDb);
        Assert.Equal(2, returned.Id);
        Assert.Equal("bob", returned.Name);

        Assert.Equal(1, await GeneratedUserCrud.DeleteAsync(
            _connection,
            Tables.GeneratedUser.Name.Eq("bob"),
            DbDialectKind.PureDb));
        Assert.Equal(1, await GeneratedUserCrud.CountAsync(_connection, DbDialectKind.PureDb));

        Assert.Equal(1, await GeneratedUserCrud.DeleteByIdAsync(_connection, 1, DbDialectKind.PureDb));
        Assert.False(await GeneratedUserCrud.ExistsAsync(_connection, 1, DbDialectKind.PureDb));
    }

    [Fact]
    public async Task RepositoryDelete_RoundTrips()
    {
        await ExecuteAsync(_connection, """
create table delete_rows (
    id INTEGER PRIMARY KEY,
    name TEXT NOT NULL,
    status INTEGER NOT NULL
);
insert into delete_rows values (1, 'alice', 1), (2, 'bob', 0), (3, 'carol', 1);
""");

        var repository = new DeleteRowRepository(_connection, DbDialectKind.PureDb);

        Assert.Equal(2, await repository.DeleteAsync(Tables.DeleteRow.Status.Eq(1)));
        Assert.Equal(1, await repository.DeleteAsync(2L));
        Assert.Equal(0L, await CountDeleteRowsAsync());
    }

    private async Task<long> CountDeleteRowsAsync()
    {
        using var command = _connection.CreateCommand();
        command.CommandText = "select count(1) from delete_rows";
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task ExecuteAsync(DbConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    private static void Execute(DbConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private sealed record PureUser(int Id, string Name, bool Flag, int Age);

    private sealed record PureOrder(int Id, int UserId, int Amount);

    private sealed class PureUserTable : DbTable<PureUser>
    {
        public PureUserTable()
            : base("users", "User", static reader => new PureUser(
                FlyDbValueConverter.Read<int>(reader.GetValue(0)),
                FlyDbValueConverter.Read<string>(reader.GetValue(1)),
                FlyDbValueConverter.Read<bool>(reader.GetValue(2)),
                FlyDbValueConverter.Read<int>(reader.GetValue(3))))
        {
            Id = new DbColumn<int>(this, "id");
            Name = new DbColumn<string>(this, "name");
            Flag = new DbColumn<bool>(this, "flag");
            Age = new DbColumn<int>(this, "age");
        }

        public DbColumn<int> Id { get; }

        public DbColumn<string> Name { get; }

        public DbColumn<bool> Flag { get; }

        public DbColumn<int> Age { get; }
    }

    private sealed class PureOrderTable : DbTable<PureOrder>
    {
        public PureOrderTable()
            : base("orders", "Order", static reader => new PureOrder(
                FlyDbValueConverter.Read<int>(reader.GetValue(0)),
                FlyDbValueConverter.Read<int>(reader.GetValue(1)),
                FlyDbValueConverter.Read<int>(reader.GetValue(2))))
        {
            Id = new DbColumn<int>(this, "id");
            UserId = new DbColumn<int>(this, "user_id");
            Amount = new DbColumn<int>(this, "amount");
        }

        public DbColumn<int> Id { get; }

        public DbColumn<int> UserId { get; }

        public DbColumn<int> Amount { get; }
    }
}
#endif
