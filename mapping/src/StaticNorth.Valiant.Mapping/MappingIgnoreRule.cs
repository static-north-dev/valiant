using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;

namespace StaticNorth.Valiant.Mapping;

/// <summary>
/// Fluent mapping ignore rule builder.
/// </summary>
public readonly struct MappingIgnoreRule<TSource, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TTarget, TTargetMember>
{
    private readonly MappingContext<TSource, TTarget> _context;
    private readonly MappingIgnoreDeclaration<TSource> _declaration;

    internal MappingIgnoreRule(MappingContext<TSource, TTarget> context, MappingIgnoreDeclaration<TSource> declaration)
    {
        _context = context;
        _declaration = declaration;
    }

    /// <summary>
    /// Applies every mapping declaration in the current fluent expression only when <paramref name="predicate" /> returns true for the source instance.
    /// </summary>
    /// <param name="predicate">The source predicate.</param>
    /// <returns>The current mapping ignore rule builder.</returns>
    public MappingIgnoreRule<TSource, TTarget, TTargetMember> When(Expression<Func<TSource, bool>> predicate)
    {
        _ = predicate ?? throw new ArgumentNullException(nameof(predicate));
        _declaration.Chain.AddCondition(predicate.Compile(preferInterpretation: true));
        return this;
    }

    /// <summary>
    /// Declares an explicit source-to-target member mapping.
    /// </summary>
    /// <param name="source">The source member selector.</param>
    /// <param name="target">The target member selector.</param>
    /// <returns>A mapping rule builder.</returns>
    public MappingRule<TSource, TTarget, TSourceMember, TNextTargetMember> Map<TSourceMember, TNextTargetMember>(
        Expression<Func<TSource, TSourceMember>> source,
        Expression<Func<TTarget, TNextTargetMember>> target)
    {
        return _context.Map(source, target, _declaration.Chain);
    }

    /// <summary>
    /// Declares another target member as intentionally not mapped.
    /// </summary>
    /// <param name="target">The target member selector.</param>
    /// <returns>A mapping ignore rule builder.</returns>
    public MappingIgnoreRule<TSource, TTarget, TNextTargetMember> Ignore<TNextTargetMember>(
        Expression<Func<TTarget, TNextTargetMember>> target)
    {
        return _context.Ignore(target, _declaration.Chain);
    }

    /// <summary>
    /// Declares a mapper dependency that can be reused by member mappings.
    /// </summary>
    /// <param name="mapper">The mapper dependency.</param>
    /// <typeparam name="TMapper">The mapper dependency type.</typeparam>
    /// <returns>The current mapping context.</returns>
    public MappingContext<TSource, TTarget> UseMapper<TMapper>(TMapper mapper)
    {
        return _context.UseMapper(mapper);
    }
}
