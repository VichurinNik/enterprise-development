namespace Museum.Generator;

internal sealed class GeneratorOptions
{
    public int ExcursionsPerBatch { get; set; } = 3;
    public int IntervalSeconds { get; set; } = 10;
    public int RetrySeconds { get; set; } = 3;
    public int? BatchCount { get; set; }
}
