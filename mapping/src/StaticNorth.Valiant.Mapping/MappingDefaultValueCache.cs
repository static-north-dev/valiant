using System.Linq.Expressions;

namespace StaticNorth.Valiant.Mapping;

internal static class MappingDefaultValueCache
{
    private static readonly Dictionary<Type, Func<object?>> Factories = [];

    public static object? GetDefault(Type type)
    {
        lock (Factories)
        {
            if (!Factories.TryGetValue(type, out var factory))
            {
                factory = Expression.Lambda<Func<object?>>(
                    Expression.Convert(Expression.Default(type), typeof(object))).Compile();
                Factories.Add(type, factory);
            }

            return factory();
        }
    }
}
