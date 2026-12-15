using System.Reflection;

namespace Aiutocad.Ui.Tests;

public class ArchitectureTests
{
    [Fact]
    public void Ui_tidak_merujuk_assembly_Autodesk()
    {
        var bad = Assembly.Load("Aiutocad.Ui").GetReferencedAssemblies()
            .Select(a => a.Name ?? "")
            .FirstOrDefault(n => n.StartsWith("Ac", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Aec", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("Autodesk", StringComparison.OrdinalIgnoreCase));
        Assert.True(bad is null, $"Aiutocad.Ui merujuk assembly Autodesk: {bad}");
    }
}
