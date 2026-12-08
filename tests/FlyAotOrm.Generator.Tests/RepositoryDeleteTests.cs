using Microsoft.Data.Sqlite;

namespace FlyAotOrm.Generator.Tests;

/// <summary>
/// Generated-repository DeleteAsync tests: both the SqlCondition overload and the
/// primary-key overload, against a real SQLite database.
/// </summary>
public sealed class RepositoryDeleteTests
{
    [Fact]
    public async Task RepositoryDeleteAsync_ByConditionAndByKey()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using (var setup = connection.CreateCommand())
        {
            setup.CommandText = """
create table delete_rows (id integer primary key, name text not null, status integer not null);
insert into delete_rows values (1, 'alice', 1), (2, 'bob', 0), (3, 'carol', 1);
""";
            await setup.ExecuteNonQueryAsync();
        }

        var repository = new DeleteRowRepository(connection, DbDialectKind.Sqlite);
        var table = Tables.DeleteRow;

        // by condition: delete all status = 1 rows
        Assert.Equal(2, await repository.DeleteAsync(table.Status.Eq(1)));

        await using var check = connection.CreateCommand();
        check.CommandText = "select count(1) from delete_rows";
        Assert.Equal(1L, (long)(await check.ExecuteScalarAsync())!);

        // by primary key: delete the remaining row
        Assert.Equal(1, await repository.DeleteAsync(2L));

        check.CommandText = "select count(1) from delete_rows";
        Assert.Equal(0L, (long)(await check.ExecuteScalarAsync())!);
    }

    [Fact]
    public async Task CrudDeleteAsync_ByCondition()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using (var setup = connection.CreateCommand())
        {
            setup.CommandText = "create table delete_rows (id integer primary key, name text not null, status integer not null); insert into delete_rows values (1,'alice',1),(2,'bob',0);";
            await setup.ExecuteNonQueryAsync();
        }

        var affected = await DeleteRowCrud.DeleteAsync(
            connection,
            Tables.DeleteRow.Status.Eq(0),
            DbDialectKind.Sqlite);

        Assert.Equal(1, affected);
        Assert.NotNull(await DeleteRowCrud.GetByIdAsync(connection, 1, DbDialectKind.Sqlite));
        Assert.Null(await DeleteRowCrud.GetByIdAsync(connection, 2, DbDialectKind.Sqlite));
    }
}

[DbTable("delete_rows")]
public sealed partial class DeleteRow
{
    [DbKey]
    [DbColumn("id")]
    public long Id { get; set; }

    [DbColumn("name")]
    public string Name { get; set; } = "";

    [DbColumn("status")]
    public int Status { get; set; }
}

[DbRepository]
public partial interface IDeleteRowRepository
{
    Query<DeleteRow> Query();

    Task<int> DeleteAsync(SqlCondition condition, CancellationToken cancellationToken = default);

    Task<int> DeleteAsync(long id, CancellationToken cancellationToken = default);
}
