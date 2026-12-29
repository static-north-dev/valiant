using System.Reflection;

namespace StaticNorth.Valiant.Mapping;

internal sealed class MappingIgnoreDeclaration<TSource>
{
    public MappingIgnoreDeclaration(MemberInfo targetMember, MappingChainDeclaration<TSource> chain)
    {
        TargetMember = targetMember;
        Chain = chain;
    }

    public MemberInfo TargetMember { get; }

    public MappingChainDeclaration<TSource> Chain { get; }

    public Func<TSource, bool>? Condition => Chain.Condition;
}
