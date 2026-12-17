using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Order;
using StaticNorth.Valiant.Mapping;

namespace StaticNorth.Valiant.Mapping.Benchmarks;

[MemoryDiagnoser]
[RankColumn]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
public class SetCollectionMappingBenchmarks
{
    private SetCollectionMapperlyMapper _mapperly = null!;
    private SetCollectionValiantMapper _valiant = null!;
    private SetCollectionSource _source = null!;

    [Params(0, 10, 100)]
    public int CollectionSize { get; set; }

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
            .ToHashSet();
        _mapperly = new SetCollectionMapperlyMapper();
        var options = new ValiantMappingOptions { Mode = ValiantMappingMode.Fast };
        _valiant = new SetCollectionValiantMapper(new LineItemValiantMapper(options), options);
        _source = new SetCollectionSource { Items = items };

        MappingAssertions.Equal(
            _mapperly.Map(_source).Items,
            _valiant.Map(_source).Items,
            nameof(ValiantSet),
            preserveOrder: false);
    }

    [Benchmark(Baseline = true)]
    public SetCollectionTarget MapperlySet() => _mapperly.Map(_source);

    [Benchmark]
    public SetCollectionTarget ValiantSet() => _valiant.Map(_source);
}
