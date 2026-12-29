using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;

namespace StaticNorth.Valiant.Mapping;

/// <summary>
/// Fluent mapping rule builder.
/// </summary>
public readonly struct MappingRule<TSource, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TTarget, TSourceMember, TTargetMember>
{
    private readonly MappingContext<TSource, TTarget> _context;
    private readonly MappingRuleDeclaration<TSource> _declaration;

    internal MappingRule(MappingContext<TSource, TTarget> context, MappingRuleDeclaration<TSource> declaration)
    {
        _context = context;
        _declaration = declaration;
    }

    /// <summary>
    /// Runs every mapping declaration in the current fluent expression only when <paramref name="predicate" /> returns true for the source instance.
    /// </summary>
    /// <param name="predicate">The source predicate.</param>
    /// <returns>The current mapping rule builder.</returns>
    public MappingRule<TSource, TTarget, TSourceMember, TTargetMember> When(Expression<Func<TSource, bool>> predicate)
    {
        _ = predicate ?? throw new ArgumentNullException(nameof(predicate));
        _declaration.Chain.AddCondition(predicate.Compile(preferInterpretation: true));
        return this;
    }

    /// <summary>
    /// Uses <paramref name="value" /> when this mapping is skipped or ignores a null source value.
    /// </summary>
    /// <param name="value">The fallback target value.</param>
    /// <returns>The current mapping rule builder.</returns>
    public MappingRule<TSource, TTarget, TSourceMember, TTargetMember> Default(TTargetMember value)
    {
        _declaration.Fallback = _ => value;
        return this;
    }

    /// <summary>
    /// Uses <paramref name="value" /> when this mapping is skipped or ignores a null source value.
    /// </summary>
    /// <param name="value">The fallback target value.</param>
    /// <returns>The current mapping rule builder.</returns>
    public MappingRule<TSource, TTarget, TSourceMember, TTargetMember> Fallback(TTargetMember value)
    {
        return Default(value);
    }

    /// <summary>
    /// Leaves the target value unchanged when this mapping source expression returns null.
    /// </summary>
    /// <returns>The current mapping rule builder.</returns>
    public MappingRule<TSource, TTarget, TSourceMember, TTargetMember> IgnoreNull()
    {
        _declaration.NullHandling = ValiantNullHandling.IgnoreSourceNulls;
        return this;
    }

    /// <summary>
    /// Maps a null source value even when the mapper options ignore source nulls by default.
    /// </summary>
    /// <returns>The current mapping rule builder.</returns>
    public MappingRule<TSource, TTarget, TSourceMember, TTargetMember> MapNull()
    {
        _declaration.NullHandling = ValiantNullHandling.MapNulls;
        return this;
    }

    /// <summary>
    /// Maps a null source value even when the mapper options ignore source nulls by default.
    /// </summary>
    /// <returns>The current mapping rule builder.</returns>
    public MappingRule<TSource, TTarget, TSourceMember, TTargetMember> AllowNull()
    {
        return MapNull();
    }

    /// <summary>
    /// Declares another explicit source-to-target member mapping.
    /// </summary>
    /// <param name="source">The source member selector.</param>
    /// <param name="target">The target member selector.</param>
    /// <returns>A mapping rule builder for the declared mapping.</returns>
    public MappingRule<TSource, TTarget, TNextSourceMember, TNextTargetMember> Map<TNextSourceMember, TNextTargetMember>(
        Expression<Func<TSource, TNextSourceMember>> source,
        Expression<Func<TTarget, TNextTargetMember>> target)
    {
        return _context.Map(source, target, _declaration.Chain);
    }

    /// <summary>
    /// Declares that a target member is intentionally not mapped.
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
