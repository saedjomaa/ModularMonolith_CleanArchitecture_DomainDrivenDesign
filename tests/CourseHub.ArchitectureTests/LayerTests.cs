using System.Reflection;
using NetArchTest.Rules;

namespace CourseHub.ArchitectureTests;

/*
 Clean Architecture's DEPENDENCY RULE, checked on the compiled assemblies:
   Domain         → nothing but BuildingBlocks.Domain
   Application    → Domain (+ other modules' IntegrationEvents)
   Infrastructure → Application, Domain
   Presentation   → Application (never Infrastructure)
 The compiler already stops most mistakes (project references); these tests keep them from coming back.
*/

public class LayerTests
{
    public static TheoryData<string> Modules => new() { "Users", "Courses", "Enrollment", "Billing", "Notifications" };

    private static Assembly Layer(string module, string layer) => Assembly.Load($"CourseHub.Modules.{module}.{layer}");

    private static IEnumerable<string> ReferencedNames(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!);

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_depends_on_no_other_layer_and_no_framework(string module)
    {
        var result = Types.InAssembly(Layer(module, "Domain"))
            .ShouldNot()
            .HaveDependencyOnAny(
                $"CourseHub.Modules.{module}.Application",
                $"CourseHub.Modules.{module}.Infrastructure",
                $"CourseHub.Modules.{module}.Presentation",
                "CourseHub.BuildingBlocks.Application",
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Application_does_not_depend_on_Infrastructure_Presentation_or_EF(string module)
    {
        var result = Types.InAssembly(Layer(module, "Application"))
            .ShouldNot()
            .HaveDependencyOnAny(
                $"CourseHub.Modules.{module}.Infrastructure",
                $"CourseHub.Modules.{module}.Presentation",
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Presentation_does_not_depend_on_Infrastructure(string module)
    {
        var result = Types.InAssembly(Layer(module, "Presentation"))
            .ShouldNot()
            .HaveDependencyOnAny($"CourseHub.Modules.{module}.Infrastructure", "Microsoft.EntityFrameworkCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void Domain_project_references_only_BuildingBlocks_Domain(string module) =>
        ReferencedNames(Layer(module, "Domain"))
            .Where(name => name.StartsWith("CourseHub.", StringComparison.Ordinal))
            .ShouldBe(["CourseHub.BuildingBlocks.Domain"]);

    [Theory]
    [MemberData(nameof(Modules))]
    public void Aggregates_and_entities_are_sealed(string module)
    {
        var result = Types.InAssembly(Layer(module, "Domain"))
            .That()
            .Inherit(typeof(BuildingBlocks.Domain.Entity<>))
            .Should()
            .BeSealed()
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
    }

    internal static string Failing(TestResult result) =>
        "Failing types: " + string.Join(", ", result.FailingTypeNames ?? []);
}
