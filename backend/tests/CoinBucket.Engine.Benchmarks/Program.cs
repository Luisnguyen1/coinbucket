using BenchmarkDotNet.Running;

namespace CoinBucket.Engine.Benchmarks;

public static class Program
{
    // Supports BenchmarkDotNet CLI args: --filter, --job (e.g. `--job dry` for a smoke run).
    public static void Main(string[] args) => BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
}
