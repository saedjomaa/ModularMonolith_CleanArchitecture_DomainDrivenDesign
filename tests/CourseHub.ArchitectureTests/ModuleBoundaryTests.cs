using System.Reflection;

namespace CourseHub.ArchitectureTests;

/*
 Modular Monolith boundaries: a module may know another module ONLY through its IntegrationEvents project
 (the published language). Never its Domain, Application, Infrastructure or Presentation.
*/

public class ModuleBoundaryTests
{
    private static readonly string[] AllModules = ["Users", "Courses", "Enrollment", "Billing", "Notifications"];
    private static readonly string[] Layers = ["Domain", "IntegrationEvents", "Application", "Infrastructure", "Presentation"];

    public static TheoryData<string, string> ModuleLayers()
    {
        var data = new TheoryData<string, string>();
        foreach (var module in AllModules)
        {
            foreach (var layer in Layers)
            {
                data.Add(module, layer);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ModuleLayers))]
    public void A_module_knows_other_modules_only_through_their_IntegrationEvents(string module, string layer)
    {
        var assembly = Assembly.Load($"CourseHub.Modules.{module}.{layer}");

        var forbidden = assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => name.StartsWith("CourseHub.Modules.", StringComparison.Ordinal))
            .Where(name => !name.StartsWith($"CourseHub.Modules.{module}.", StringComparison.Ordinal))
            .Where(name => !name.EndsWith(".IntegrationEvents", StringComparison.Ordinal))
            .ToList();

        forbidden.ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(ModuleLayers))]
    public void IntegrationEvents_projects_depend_on_no_module(string module, string layer)
    {
        if (layer != "IntegrationEvents")
        {
            return;
        }

        Assembly.Load($"CourseHub.Modules.{module}.IntegrationEvents")
            .GetReferencedAssemblies()
            .Select(a => a.Name!)
            .ShouldNotContain(name => name.StartsWith("CourseHub.Modules.", StringComparison.Ordinal));
    }
}
