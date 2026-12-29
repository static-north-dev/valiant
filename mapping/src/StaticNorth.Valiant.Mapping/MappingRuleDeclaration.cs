using System.Reflection;

namespace StaticNorth.Valiant.Mapping;

internal sealed class MappingRuleDeclaration<TSource>
{
    public MappingRuleDeclaration(
        Func<TSource, object?> source,
        MemberInfo targetMember,
        Type sourceType,
        Type targetType,
        MappingChainDeclaration<TSource> chain,
        ValiantNullHandling nullHandling)
    {
        Source = source;
        TargetMember = targetMember;
        SourceType = sourceType;
        TargetType = targetType;
        Chain = chain;
        NullHandling = nullHandling;
    }

    public Func<TSource, object?> Source { get; }

    public MemberInfo TargetMember { get; }

    public Type SourceType { get; }

    public Type TargetType { get; }

    public MappingChainDeclaration<TSource> Chain { get; }

    public Func<TSource, bool>? Condition => Chain.Condition;

    public Func<TSource, object?>? Fallback { get; set; }

    public ValiantNullHandling NullHandling { get; set; }
}
