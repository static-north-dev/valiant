using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Order;
using StaticNorth.Valiant.Mapping;

namespace StaticNorth.Valiant.Mapping.Benchmarks;

[MemoryDiagnoser]
[RankColumn]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
public class EnumerableCollectionMappingBenchmarks
{
    private EnumerableCollectionMapperlyMapper _mapperly = null!;
    private EnumerableCollectionValiantMapper _valiant = null!;
    private EnumerableCollectionSource _source = null!;

    [Params(0, 10, 100)]
    public int CollectionSize { get; set; }

    [Params(EnumerableSourceShape.Array, EnumerableSourceShape.Countable, EnumerableSourceShape.Iterator)]
    public EnumerableSourceShape SourceShape { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var items = Enumerable.Range(0, CollectionSize)
            .Select(static index => new LineItemSource
            {
                Sku = $"SKU-{index:D4}",
                Quantity = index + 2,
                Price = 12.50m + index,
            })
            .ToArray();
        _mapperly = new EnumerableCollectionMapperlyMapper();
        var options = new ValiantMappingOptions { Mode = ValiantMappingMode.Fast };
        _valiant = new EnumerableCollectionValiantMapper(new LineItemValiantMapper(options), options);
        _source = new EnumerableCollectionSource
        {
            Items = SourceShape switch
            {
                EnumerableSourceShape.Array => items,
                EnumerableSourceShape.Countable => new List<LineItemSource>(items),
                EnumerableSourceShape.Iterator => Enumerate(items),
                _ => throw new ArgumentOutOfRangeException(nameof(SourceShape)),
            },
        };

        MappingAssertions.Equal(
            _mapperly.Map(_source).Items,
            _valiant.Map(_source).Items,
            nameof(ValiantEnumerable),
            preserveOrder: true);
    }

    [Benchmark(Baseline = true)]
    public EnumerableCollectionTarget MapperlyEnumerable() => _mapperly.Map(_source);

    [Benchmark]
    public EnumerableCollectionTarget ValiantEnumerable() => _valiant.Map(_source);

    private static IEnumerable<LineItemSource> Enumerate(LineItemSource[] items)
    {
        foreach (var item in items)
        {
            yield return item;
        }
    }
}
