using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using StaticNorth.Valiant.SourceGeneration;

namespace StaticNorth.Valiant.Mapping.SourceGeneration;

/// <summary>
/// Generates Valiant mapper implementations and dependency injection registration code.
/// </summary>
public sealed partial class ValiantMappingGenerator
{
    private sealed class MapperModel(
        MapperDeclarationModel declaration,
        MappingModel? mapping,
        DependencyInjectionMapperModel? dependencyInjection,
        ImmutableArray<DiagnosticInfo> diagnostics,
        string fingerprint)
    {
        public MapperDeclarationModel Declaration { get; } = declaration;

        public MappingModel? Mapping { get; } = mapping;

        public DependencyInjectionMapperModel? DependencyInjection { get; } = dependencyInjection;

        public ImmutableArray<DiagnosticInfo> Diagnostics { get; } = diagnostics;

        public string Fingerprint { get; } = fingerprint;
    }

    private sealed class MapperModelComparer : IEqualityComparer<MapperModel>
    {
        public static readonly MapperModelComparer Instance = new();

        private MapperModelComparer()
        {
        }

        public bool Equals(MapperModel? x, MapperModel? y)
        {
            if (ReferenceEquals(x, y))
            {
                return true;
            }

            if (x is null || y is null)
            {
                return false;
            }

            return string.Equals(x.Fingerprint, y.Fingerprint, StringComparison.Ordinal);
        }

        public int GetHashCode(MapperModel obj)
        {
            return StringComparer.Ordinal.GetHashCode(obj.Fingerprint);
        }
    }

    private sealed class MapperDeclarationModel(
        string hintName,
        string name,
        string? namespaceName,
        string modifier,
        string keyword,
        ImmutableArray<ContainingTypeModel> containingTypes,
        Location? location,
        bool hasInstanceConstructor,
        ImmutableArray<MapperConstructorModel> userConstructors,
        ImmutableArray<string> constructorSignatures)
    {
        public string HintName { get; } = hintName;

        public string Name { get; } = name;

        public string? NamespaceName { get; } = namespaceName;

        public string Modifier { get; } = modifier;

        public string Keyword { get; } = keyword;

        public ImmutableArray<ContainingTypeModel> ContainingTypes { get; } = containingTypes;

        public ValiantDiagnosticLocation Location { get; } = ValiantDiagnosticLocation.Create(location);

        public bool HasInstanceConstructor { get; } = hasInstanceConstructor;

        public ImmutableArray<MapperConstructorModel> UserConstructors { get; } = userConstructors;

        public ImmutableArray<string> ConstructorSignatures { get; } = constructorSignatures;
    }

    private sealed class ContainingTypeModel(
        string modifier,
        string keyword,
        string name)
    {
        public string Modifier { get; } = modifier;

        public string Keyword { get; } = keyword;

        public string Name { get; } = name;
    }

    private sealed class MapperConstructorModel(ImmutableArray<MapperConstructorParameterModel> parameters)
    {
        public ImmutableArray<MapperConstructorParameterModel> Parameters { get; } = parameters;
    }

    private sealed class MapperConstructorParameterModel(string typeName, string name)
    {
        public string TypeName { get; } = typeName;

        public string Name { get; } = name;
    }

    private sealed class MappingPair(ITypeSymbol sourceType, ITypeSymbol targetType)
    {
        public ITypeSymbol SourceType { get; } = sourceType;

        public ITypeSymbol TargetType { get; } = targetType;
    }

    private sealed class MappingModel(
        string sourceType,
        string targetType,
        bool isSourceValueType,
        bool inheritsMapperBase,
        bool hasConfigureMethod,
        bool usesServiceProviderMapper,
        ConstructorMappingModel constructor,
        ImmutableArray<MemberAssignmentModel> assignments,
        ImmutableArray<CollectionMappingModel> collectionMappings,
        ImmutableArray<string> configureLocals)
    {
        public string SourceType { get; } = sourceType;

        public string TargetType { get; } = targetType;

        public bool IsSourceValueType { get; } = isSourceValueType;

        public bool InheritsMapperBase { get; } = inheritsMapperBase;

        public bool HasConfigureMethod { get; } = hasConfigureMethod;

        public bool UsesServiceProviderMapper { get; } = usesServiceProviderMapper;

        public ConstructorMappingModel Constructor { get; } = constructor;

        public ImmutableArray<MemberAssignmentModel> Assignments { get; } = assignments;

        public ImmutableArray<CollectionMappingModel> CollectionMappings { get; } = collectionMappings;

        public ImmutableArray<string> ConfigureLocals { get; } = configureLocals;
    }

    private sealed class ConstructorMappingModel(
        ImmutableArray<ConstructorArgumentModel> arguments,
        ImmutableArray<CollectionMappingModel> collectionMappings,
        bool setsRequiredMembers = false)
    {
        public ImmutableArray<ConstructorArgumentModel> Arguments { get; } = arguments;

        public ImmutableArray<CollectionMappingModel> CollectionMappings { get; } = collectionMappings;

        public bool SetsRequiredMembers { get; } = setsRequiredMembers;
    }

    private enum NullHandlingPolicy
    {
        Default,
        MapNulls,
        IgnoreSourceNulls
    }

    private sealed class ConstructorArgumentModel(
        string parameterName,
        string parameterType,
        string runtimeParameterType,
        string sourceExpression,
        bool isIn)
    {
        public string ParameterName { get; } = parameterName;

        public string ParameterType { get; } = parameterType;

        public string RuntimeParameterType { get; } = runtimeParameterType;

        public string SourceExpression { get; } = sourceExpression;

        public bool IsIn { get; } = isIn;
    }

    private sealed class MemberAssignmentModel(
        string targetMemberName,
        string sourceExpression,
        string? conditionExpression,
        int declarationOrder = 0,
        bool useInitializer = true,
        string? initPropertyType = null)
    {
        public string TargetMemberName { get; } = targetMemberName;

        public string SourceExpression { get; } = sourceExpression;

        public string? ConditionExpression { get; } = conditionExpression;

        public int DeclarationOrder { get; } = declarationOrder;

        public bool UseInitializer { get; } = useInitializer;

        public string? InitPropertyType { get; } = initPropertyType;
    }

    private sealed class MappedExpressionModel(
        string expression,
        ImmutableArray<CollectionMappingModel> collectionMappings,
        bool capturesConfigureLocals = false,
        ConfiguredMapperLocal? mapperLocal = null)
    {
        public string Expression { get; } = expression;

        public ImmutableArray<CollectionMappingModel> CollectionMappings { get; } = collectionMappings;

        public bool CapturesConfigureLocals { get; } = capturesConfigureLocals;

        public ConfiguredMapperLocal? MapperLocal { get; } = mapperLocal;
    }

    private sealed class ConfiguredMapperLocal(string name, string type)
    {
        public string Name { get; } = name;

        public string Type { get; } = type;
    }

    private sealed class CollectionMappingModel(
        string methodName,
        CollectionMappingKind kind,
        CollectionSourceKind sourceKind,
        string sourceType,
        string sourceElementType,
        string targetElementType,
        string? arrayAllocationFormat,
        string mappedElementExpression,
        string? capacityExpression,
        bool requiresElementMapper,
        ConfiguredMapperLocal? mapperLocal)
    {
        public string MethodName { get; } = methodName;

        public CollectionMappingKind Kind { get; } = kind;

        public CollectionSourceKind SourceKind { get; } = sourceKind;

        public string SourceType { get; } = sourceType;

        public string SourceElementType { get; } = sourceElementType;

        public string TargetElementType { get; } = targetElementType;

        public string? ArrayAllocationFormat { get; } = arrayAllocationFormat;

        public string MappedElementExpression { get; } = mappedElementExpression;

        public bool RequiresElementMapper { get; } = requiresElementMapper;

        public ConfiguredMapperLocal? MapperLocal { get; } = mapperLocal;

        public string ElementMapping => RequiresElementMapper ? "mapItem(item)" : MappedElementExpression;

        public string? CapacityExpression { get; } = capacityExpression;
    }

    private enum CollectionMappingKind
    {
        List,
        Array,
        HashSet
    }

    private enum CollectionSourceKind
    {
        Other,
        Array
    }

    private sealed class SourceMemberModel(string name, ITypeSymbol type, string expression)
    {
        public string Name { get; } = name;

        public ITypeSymbol Type { get; } = type;

        public string Expression { get; } = expression;
    }

    private sealed class SourceMemberIndex
    {
        private readonly Dictionary<string, SourceMemberModel> _exactMembers;
        private readonly Dictionary<string, SourceMemberModel> _caseInsensitiveMembers;

        public SourceMemberIndex(ImmutableArray<SourceMemberModel> members)
        {
            Members = members;
            _exactMembers = new Dictionary<string, SourceMemberModel>(members.Length, StringComparer.Ordinal);
            _caseInsensitiveMembers = new Dictionary<string, SourceMemberModel>(members.Length, StringComparer.OrdinalIgnoreCase);
            foreach (var member in members)
            {
                if (!_exactMembers.ContainsKey(member.Name))
                {
                    _exactMembers.Add(member.Name, member);
                }

                if (!_caseInsensitiveMembers.ContainsKey(member.Name))
                {
                    _caseInsensitiveMembers.Add(member.Name, member);
                }
            }
        }

        public ImmutableArray<SourceMemberModel> Members { get; }

        public bool TryGet(string name, out SourceMemberModel sourceMember)
        {
            return _exactMembers.TryGetValue(name, out sourceMember!) ||
                _caseInsensitiveMembers.TryGetValue(name, out sourceMember!);
        }
    }

    private sealed class TargetMemberModel(string name, ITypeSymbol type, bool isRequired, bool canAssignAfterConstruction, Location? location)
    {
        public string Name { get; } = name;

        public ITypeSymbol Type { get; } = type;

        public bool IsRequired { get; } = isRequired;

        public bool CanAssignAfterConstruction { get; } = canAssignAfterConstruction;

        public Location? Location { get; } = location;
    }

    private sealed class ConfigureModel(
        bool disablesConventionMapping,
        ImmutableArray<ExplicitMemberMappingModel> explicitMappings,
        ImmutableArray<IgnoredMemberMappingModel> ignoredMappings,
        ImmutableArray<MapperReuseModel> mapperReuses,
        ImmutableArray<string> configureLocals)
    {
        public static ConfigureModel Empty { get; } = new(
            false,
            ImmutableArray<ExplicitMemberMappingModel>.Empty,
            ImmutableArray<IgnoredMemberMappingModel>.Empty,
            ImmutableArray<MapperReuseModel>.Empty,
            []);

        public static ConfigureModel ConventionDisabled { get; } = new(
            true,
            ImmutableArray<ExplicitMemberMappingModel>.Empty,
            ImmutableArray<IgnoredMemberMappingModel>.Empty,
            ImmutableArray<MapperReuseModel>.Empty,
            []);

        public bool DisablesConventionMapping { get; } = disablesConventionMapping;

        public ImmutableArray<ExplicitMemberMappingModel> ExplicitMappings { get; } = explicitMappings;

        public ImmutableArray<IgnoredMemberMappingModel> IgnoredMappings { get; } = ignoredMappings;

        public ImmutableArray<MapperReuseModel> MapperReuses { get; } = mapperReuses;

        public ImmutableArray<string> ConfigureLocals { get; } = configureLocals;
    }

    private sealed class PendingExplicitMappingModel(
        string targetMemberName,
        string sourceExpression,
        ITypeSymbol sourceType,
        Location location)
    {
        public string TargetMemberName { get; } = targetMemberName;

        public string SourceExpression { get; } = sourceExpression;

        public ITypeSymbol SourceType { get; } = sourceType;

        public Location Location { get; } = location;

        public string? FallbackExpression { get; set; }

        public NullHandlingPolicy NullHandling { get; set; } = NullHandlingPolicy.Default;
    }

    private sealed class ExplicitMemberMappingModel(
        string targetMemberName,
        string sourceExpression,
        ITypeSymbol sourceType,
        string? fallbackExpression,
        NullHandlingPolicy nullHandling,
        string? branchConditionExpression,
        string? conditionExpression,
        Location? location,
        int declarationOrder)
    {
        public string TargetMemberName { get; } = targetMemberName;

        public string SourceExpression { get; } = sourceExpression;

        public ITypeSymbol SourceType { get; } = sourceType;

        public string? FallbackExpression { get; } = fallbackExpression;

        public NullHandlingPolicy NullHandling { get; } = nullHandling;

        public string? BranchConditionExpression { get; } = branchConditionExpression;

        public string? ConditionExpression { get; } = conditionExpression;

        public Location? Location { get; } = location;

        public int DeclarationOrder { get; } = declarationOrder;
    }

    private sealed class IgnoredMemberMappingModel(
        string targetMemberName,
        string? conditionExpression,
        Location? location)
    {
        public string TargetMemberName { get; } = targetMemberName;

        public string? ConditionExpression { get; } = conditionExpression;

        public Location? Location { get; } = location;
    }

    private sealed class MapperReuseModel(
        string mapperExpression,
        ITypeSymbol sourceType,
        ITypeSymbol targetType,
        string? branchCondition = null)
    {
        public string MapperExpression { get; } = mapperExpression;

        public ITypeSymbol SourceType { get; } = sourceType;

        public ITypeSymbol TargetType { get; } = targetType;

        public string? BranchCondition { get; } = branchCondition;
    }

    private readonly struct DependencyInjectionMapperModel(
        string mapperType,
        string sourceType,
        string targetType) : IEquatable<DependencyInjectionMapperModel>
    {
        public string MapperType { get; } = mapperType;

        public string SourceType { get; } = sourceType;

        public string TargetType { get; } = targetType;

        public bool Equals(DependencyInjectionMapperModel other)
        {
            return string.Equals(MapperType, other.MapperType, StringComparison.Ordinal) &&
                string.Equals(SourceType, other.SourceType, StringComparison.Ordinal) &&
                string.Equals(TargetType, other.TargetType, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj)
        {
            return obj is DependencyInjectionMapperModel other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                var hashCode = StringComparer.Ordinal.GetHashCode(MapperType);
                hashCode = (hashCode * 397) ^ StringComparer.Ordinal.GetHashCode(SourceType);
                hashCode = (hashCode * 397) ^ StringComparer.Ordinal.GetHashCode(TargetType);
                return hashCode;
            }
        }
    }

    private sealed class LambdaParameterRewriter(ISymbol? parameter, SemanticModel semanticModel) : CSharpSyntaxRewriter
    {
        public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node)
        {
            return parameter is not null && node.Identifier.ValueText == parameter.Name &&
                SymbolEqualityComparer.Default.Equals(semanticModel.GetSymbolInfo(node).Symbol, parameter)
                ? SyntaxFactory.IdentifierName("source").WithTriviaFrom(node)
                : base.VisitIdentifierName(node);
        }
    }

    private sealed class MappingContextSourceRewriter(string contextParameterName) : CSharpSyntaxRewriter
    {
        public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node)
        {
            if (node.Expression is IdentifierNameSyntax identifier &&
                string.Equals(identifier.Identifier.ValueText, contextParameterName, StringComparison.Ordinal) &&
                string.Equals(node.Name.Identifier.ValueText, "Source", StringComparison.Ordinal))
            {
                return SyntaxFactory.IdentifierName("source");
            }

            return base.VisitMemberAccessExpression(node);
        }
    }
}
