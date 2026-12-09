namespace FlyAotOrm;

/// <summary>
/// PureDb renderer. PureDb is a pure .NET 10 embedded database
/// (<c>PureDb.AdoNet.PureDbConnection</c>, standard ADO.NET
/// <c>DbConnection</c>) speaking a strict SQLite-shaped SQL subset:
/// double-quoted identifiers, <c>@name</c> parameters, parameterized
/// <c>LIMIT</c>/<c>OFFSET</c>, <c>EXISTS</c>, <c>BETWEEN</c> and
/// <c>RETURNING</c> are all supported natively (verified against live
/// PureDb 1.1.0). A dedicated renderer (rather than reusing
/// <see cref="SqliteRenderer"/>) keeps PureDb-specific divergences
/// greppable as the engine evolve; its strict types
/// (INTEGER/REAL/TEXT/BLOB/JSON only, single-column INTEGER primary key
/// in <c>[0, 2^40)</c>) are enforced by the engine, not the renderer.
/// </summary>
public sealed class PureDbRenderer : SqlRenderer
{
    public PureDbRenderer(SqlRendererOptions? options = null)
        : base(options)
    {
    }

    protected override string Quote(string identifier)
        => "\"" + identifier.Replace("\"", "\"\"") + "\"";
}
