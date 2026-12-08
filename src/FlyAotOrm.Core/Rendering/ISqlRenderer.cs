namespace FlyAotOrm;

public interface ISqlRenderer
{
    RenderedSql Render(SelectNode node);

    RenderedSql RenderCount(SelectNode node);

    RenderedSql RenderAny(SelectNode node)
        => RenderCount(node);

    RenderedSql RenderDelete(SelectNode node)
        => throw new NotSupportedException("Conditional delete is not supported by this renderer.");
}
