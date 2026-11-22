using System.Reflection;
using System.Xml.Linq;
using NetArchTest.Rules;

namespace ClaimsModule.ArchitectureTests;

/// <summary>Enforces the Clean Architecture dependency rule described in ARCHITECTURE.md, section 7.</summary>
public class LayerDependencyTests
{
    private const string Domain = "ClaimsModule.Domain";
    private const string Application = "ClaimsModule.Application";
    private const string Infrastructure = "ClaimsModule.Infrastructure";
    private const string Persistence = "ClaimsModule.Persistence";
    private const string Api = "ClaimsModule.API";

    private static readonly Assembly DomainAssembly = typeof(Domain.Claims.Claim).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(Application.DependencyInjection).Assembly;

    public static TheoryData<string, string[]> AllowedProjectReferences => new()
    {
        { Domain, [] },
        { Application, [Domain] },
        { Infrastructure, [Application] },
        { Persistence, [Application] },
        { Api, [Application, Infrastructure, Persistence] },
    };

    [Theory]
    [MemberData(nameof(AllowedProjectReferences))]
    public void Projects_reference_only_inner_layers(string project, string[] allowed)
    {
        var references = ReadProjectReferences(project);

        Assert.Equal(allowed.Order(), references.Order());
    }

    [Fact]
    public void Domain_has_no_package_dependencies()
    {
        var packages = ReadProjectFile(Domain).Descendants("PackageReference").ToList();

        Assert.Empty(packages);
    }

    [Theory]
    [InlineData(Application)]
    [InlineData(Infrastructure)]
    [InlineData(Persistence)]
    [InlineData(Api)]
    [InlineData("MediatR")]
    [InlineData("FluentValidation")]
    [InlineData("AutoMapper")]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("Microsoft.AspNetCore")]
    public void Domain_does_not_depend_on(string dependency) =>
        AssertNoDependency(DomainAssembly, dependency);

    [Theory]
    [InlineData(Infrastructure)]
    [InlineData(Persistence)]
    [InlineData(Api)]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("Microsoft.AspNetCore")]
    [InlineData("Hangfire")]
    [InlineData("Azure")]
    public void Application_does_not_depend_on(string dependency) =>
        AssertNoDependency(ApplicationAssembly, dependency);

    [Fact]
    public void Concrete_domain_events_are_immutable()
    {
        var result = Types.InAssembly(DomainAssembly)
            .That().ImplementInterface(typeof(Domain.Common.IDomainEvent))
            .And().AreNotAbstract()
            .Should().BeImmutable()
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    private static void AssertNoDependency(Assembly assembly, string dependency)
    {
        var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOn(dependency).GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    private static string Describe(TestResult result) =>
        "Violating types: " + string.Join(", ", result.FailingTypeNames ?? []);

    private static IEnumerable<string> ReadProjectReferences(string project) =>
        ReadProjectFile(project)
            .Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value.Replace('\\', '/')));

    private static XDocument ReadProjectFile(string project) =>
        XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", project, $"{project}.csproj"));

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClaimsModule.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("ClaimsModule.sln not found above the test output directory.");
    }
}
