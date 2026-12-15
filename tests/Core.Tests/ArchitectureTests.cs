using System.Reflection;

namespace Aiutocad.Core.Tests;

public class ArchitectureTests
{
    [Fact]
    public void Core_tidak_merujuk_assembly_Autodesk()
    {
        var bad = Assembly.Load("Aiutocad.Core").GetReferencedAssemblies()
            .Select(a => a.Name ?? "")
            .FirstOrDefault(n => n.StartsWith("Ac", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Aec", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Autodesk", StringComparison.OrdinalIgnoreCase));
        Assert.True(bad is null, $"Aiutocad.Core merujuk assembly Autodesk: {bad}");
    }
}
