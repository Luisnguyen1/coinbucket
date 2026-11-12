using System.Reflection;
using NetArchTest.Rules;

namespace CoinBucket.ArchitectureTests;

/// <summary>
/// Enforces the modular-monolith rules from docs/architecture.md. When you add a module, add it to <see cref="ModuleNames"/>.
/// </summary>
public class ModuleBoundaryTests
{
    private const string Root = "CoinBucket.Modules";

    private static readonly string[] ModuleNames =
    [
        "Identity",
        "Market",
        "Kyc",
        "Audit",
        "Notifications",
        "Trading",
        "Ledger",
        "Wallet",
    ];

    public static readonly TheoryData<string> Modules = new(ModuleNames);

    private static readonly string[] Layers = ["Domain", "Application", "Infrastructure"];

    [Theory]
    [MemberData(nameof(Modules))]
    public void Module_should_not_depend_on_other_modules_internals(string module)
    {
        var forbidden = ModuleNames
            .Where(other => other != module)
            .SelectMany(other => Layers.Select(layer => $"{Root}.{other}.{layer}"))
            .ToArray();

        var result = Types
            .InAssemblies(ModuleAssemblies(module))
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_should_not_depend_on_application_or_infrastructure(string module)
    {
        var result = Types
            .InAssembly(Load($"{Root}.{module}.Domain"))
            .ShouldNot()
            .HaveDependencyOnAny($"{Root}.{module}.Application", $"{Root}.{module}.Infrastructure")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Application_should_not_depend_on_infrastructure(string module)
    {
        var result = Types
            .InAssembly(Load($"{Root}.{module}.Application"))
            .ShouldNot()
            .HaveDependencyOnAny($"{Root}.{module}.Infrastructure", "Microsoft.AspNetCore.Http", "Npgsql")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Contracts_should_only_depend_on_building_blocks(string module)
    {
        var result = Types
            .InAssembly(Load($"{Root}.{module}.Contracts"))
            .ShouldNot()
            .HaveDependencyOnAny(Layers.Select(layer => $"{Root}.{module}.{layer}").ToArray())
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Handlers_and_endpoints_should_not_be_public(string module)
    {
        var result = Types
            .InAssemblies([Load($"{Root}.{module}.Application"), Load($"{Root}.{module}.Infrastructure")])
            .That()
            .HaveNameEndingWith("Handler")
            .Or()
            .HaveNameEndingWith("Endpoint")
            .Should()
            .NotBePublic()
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    private static Assembly[] ModuleAssemblies(string module) =>
        [.. Layers.Append("Contracts").Select(layer => Load($"{Root}.{module}.{layer}"))];

    private static Assembly Load(string name) => Assembly.Load(name);

    private static string Describe(NetArchTest.Rules.TestResult result) =>
        "Violating types: " + string.Join(", ", result.FailingTypeNames ?? []);
}
