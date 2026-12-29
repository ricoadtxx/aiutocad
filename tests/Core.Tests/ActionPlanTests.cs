using Aiutocad.Core.Tools;

namespace Aiutocad.Core.Tests;

public class ActionPlanTests
{
    [Fact]
    public void Rencana_valid_menyimpan_isinya()
    {
        var plan = new ActionPlan("import_points", 3, [new PlanItem(ActionPlanKeys.FileName, ["a.csv"])], []);
        Assert.Equal("import_points", plan.Tool);
        Assert.Equal(3, plan.ObjectCount);
        Assert.Equal("PlanFileName", plan.Facts[0].Key);
        Assert.Equal(["a.csv"], plan.Facts[0].Args);
        Assert.Empty(plan.Warnings);
    }

    [Fact]
    public void WithWarning_menambah_di_akhir_tanpa_mengubah_asal()
    {
        var plan = new ActionPlan("t", 2, [new PlanItem(ActionPlanKeys.FileName, ["a.csv"])], [new PlanItem(ActionPlanKeys.NewLayer, ["X"])]);
        var warned = plan.WithWarning(new PlanItem(ActionPlanKeys.PreviewUnavailable, []));
        Assert.Equal([ActionPlanKeys.NewLayer, ActionPlanKeys.PreviewUnavailable], warned.Warnings.Select(w => w.Key).ToArray());
        Assert.Equal(("t", 2), (warned.Tool, warned.ObjectCount));
        Assert.Same(plan.Facts, warned.Facts);
        Assert.Single(plan.Warnings);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Plan")]
    [InlineData("FileName")]
    [InlineData("Plan_File")]
    [InlineData("Plan File")]
    [InlineData("PlanFile\n")]
    public void Kunci_buruk_ditolak(string key) => Assert.Throws<ArgumentException>(() => new PlanItem(key, []));

    [Fact]
    public void Kunci_null_dan_args_null_ditolak()
    {
        Assert.Throws<ArgumentException>(() => new PlanItem(null!, []));
        Assert.Throws<ArgumentNullException>(() => new PlanItem("PlanX", null!));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Jumlah_objek_negatif_ditolak(int count) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ActionPlan("t", count, [], []));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Nama_alat_kosong_ditolak(string tool) => Assert.Throws<ArgumentException>(() => new ActionPlan(tool, 0, [], []));

    [Fact]
    public void Jumlah_nol_boleh() => Assert.Equal(0, new ActionPlan("t", 0, [], []).ObjectCount);
}
