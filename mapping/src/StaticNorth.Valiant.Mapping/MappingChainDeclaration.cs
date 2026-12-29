namespace StaticNorth.Valiant.Mapping;

internal sealed class MappingChainDeclaration<TSource>
{
    public Func<TSource, bool>? Condition { get; private set; }

    public void AddCondition(Func<TSource, bool> condition)
    {
        var previous = Condition;
        Condition = previous is null
            ? condition
            : source => previous(source) && condition(source);
    }
}
