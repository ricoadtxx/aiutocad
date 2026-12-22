using System.Runtime.CompilerServices;
using Aiutocad.Core.AskUser;
using Autodesk.AutoCAD.DatabaseServices;

namespace Aiutocad.Tools;

/// <summary>Drawing length unit for tool results: INSUNITS, checked against the Civil 3D drawing unit when Civil 3D is loaded. Never throws.</summary>
public static class DrawingUnits
{
    /// <summary>INSUNITS code to report, or <see cref="Units.InsunitsConflict"/> when it disagrees with the Civil 3D drawing unit.</summary>
    public static int Insunits(Database db) => Units.EffectiveInsunits((int)db.Insunits, CivilUnit(db));

    /// <summary>"m" or "ft" from the Civil 3D drawing settings; null in plain AutoCAD; "unreadable" when Civil 3D is loaded but the setting cannot be read.</summary>
    public static string? CivilUnit(Database db)
    {
        try
        {
            return CivilUnitCivil(db);
        }
        catch (Exception ex) when (ex is FileNotFoundException or FileLoadException or TypeLoadException)
        {
            return null;
        }
        catch (Exception)
        {
            return "unreadable";
        }
    }

    // Civil 3D types only here, so plain AutoCAD can load this class.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string CivilUnitCivil(Database db) =>
        Autodesk.Civil.ApplicationServices.CivilDocument.GetCivilDocument(db).Settings.DrawingSettings.UnitZoneSettings.DrawingUnits switch
        {
            Autodesk.Civil.Settings.DrawingUnitType.Meters => "m",
            Autodesk.Civil.Settings.DrawingUnitType.Feet => "ft",
            var other => other.ToString(),
        };
}
