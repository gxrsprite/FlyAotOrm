namespace FlyAotOrm;

/// <summary>
/// SonnetDb relational-table renderer. SonnetDB is a .NET embedded/server
/// multi-model engine; its relational tables are accessed over standard
/// ADO.NET (<c>SonnetDB.Data.SndbConnection</c>, net10.0/net11.0) with a
/// strict SQLite-shaped SQL subset: double-quoted identifiers,
/// <c>@name</c> parameters (also accepted without the prefix),
/// parameterized <c>LIMIT</c>/<c>OFFSET</c>, <c>EXISTS</c>, <c>BETWEEN</c>
/// and <c>RETURNING</c> (column names only, no aliases) are supported
/// natively (verified against live SonnetDB 5.2.0). A dedicated renderer
/// keeps the two verified divergences below greppable.
/// </summary>
public sealed class SonnetDbRenderer : SqlRenderer
{
    public SonnetDbRenderer(SqlRendererOptions? options = null)
        : base(options)
    {
    }

    protected override string Quote(string identifier)
        => "\"" + identifier.Replace("\"", "\"\"") + "\"";

    /// <summary>SonnetDB rejects a qualified star (<c>"a".*</c>): always render bare <c>*</c>.</summary>
    protected override string RenderSelectAllColumns(SelectNode node)
        => "*";

    /// <summary>
    /// BOOL columns cannot be compared with integers (<c>flag = 1</c> is a
    /// runtime error), so inline booleans must be <c>TRUE</c>/<c>FALSE</c>
    /// keywords. Parameterized booleans are unaffected (typed BOOL binding).
    /// </summary>
    protected override bool TryRenderInlineLiteral(object? value, out string literal)
    {
        if (value is bool boolean)
        {
            literal = boolean ? "TRUE" : "FALSE";
            return true;
        }

        literal = string.Empty;
        return false;
    }
}
