using System.Reflection;
using NetArchTest.Rules;

namespace CoinBucket.ArchitectureTests;

/// <summary>
/// Enforces the modular-monolith rules from docs/architecture.md. When you add a module, add it to <see cref="ModuleNames"/>.
/// Modules without a given layer (e.g. the stateless PublicApi module, which has no Domain/Contracts projects)
/// skip the per-layer checks for that layer.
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
        "PublicApi",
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
        var domain = LoadIfExists($"{Root}.{module}.Domain");
        if (domain is null)
        {
            return; // module has no domain layer
        }

        var result = Types
            .InAssembly(domain)
            .ShouldNot()
            .HaveDependencyOnAny($"{Root}.{module}.Application", $"{Root}.{module}.Infrastructure")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Application_should_not_depend_on_infrastructure(string module)
    {
        var application = LoadIfExists($"{Root}.{module}.Application");
        if (application is null)
        {
            return; // module has no application layer
        }

        var result = Types
            .InAssembly(application)
            .ShouldNot()
            .HaveDependencyOnAny($"{Root}.{module}.Infrastructure", "Microsoft.AspNetCore.Http", "Npgsql")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Contracts_should_only_depend_on_building_blocks(string module)
    {
        var contracts = LoadIfExists($"{Root}.{module}.Contracts");
        if (contracts is null)
        {
            return; // module has no contracts layer
        }

        var result = Types
            .InAssembly(contracts)
            .ShouldNot()
            .HaveDependencyOnAny(Layers.Select(layer => $"{Root}.{module}.{layer}").ToArray())
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Describe(result));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Handlers_and_endpoints_should_not_be_public(string module)
    {
        var assemblies = new[]
        {
            LoadIfExists($"{Root}.{module}.Application"),
            LoadIfExists($"{Root}.{module}.Infrastructure"),
        }
            .OfType<Assembly>()
            .ToArray();
        assemblies.ShouldNotBeEmpty($"module {module} must have an Application or Infrastructure project");

        var result = Types
            .InAssemblies(assemblies)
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
        [.. Layers.Append("Contracts").Select(layer => LoadIfExists($"{Root}.{module}.{layer}")).OfType<Assembly>()];

    private static Assembly? LoadIfExists(string name)
    {
        try
        {
            return Assembly.Load(name);
        }
        catch (FileNotFoundException)
        {
            return null; // the module has no project for this layer
        }
    }

    private static string Describe(NetArchTest.Rules.TestResult result) =>
        "Violating types: " + string.Join(", ", result.FailingTypeNames ?? []);
}
