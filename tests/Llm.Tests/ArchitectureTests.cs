using System.Reflection;

namespace Aiutocad.Llm.Tests;

public class ArchitectureTests
{
    [Fact]
    public void Llm_tidak_merujuk_assembly_Autodesk()
    {
        var bad = Assembly.Load("Aiutocad.Llm").GetReferencedAssemblies()
            .Select(a => a.Name ?? "")
            .FirstOrDefault(n => n.StartsWith("Ac", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Aec", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Autodesk", StringComparison.OrdinalIgnoreCase));
        Assert.True(bad is null, $"Aiutocad.Llm merujuk assembly Autodesk: {bad}");
    }
}
