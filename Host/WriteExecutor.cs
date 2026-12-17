using Aiutocad.Core.Tools;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;

namespace Aiutocad.Host;

/// <summary>
/// Runs a writing tool after the user pressed Run: DocumentLock + one Transaction (one undo step), main thread only.
/// The body re-checks drawing state inside the transaction. Never throws; a failure leaves nothing behind.
/// </summary>
internal static class WriteExecutor
{
    public static ToolResult Run(Document planned, Func<Transaction, ToolResult> body)
    {
        if (planned is null || !ReferenceEquals(Application.DocumentManager.MdiActiveDocument, planned))
        {
            return Fail("The active drawing changed since the preview; nothing was written. Ask the user to run it again.");
        }
        try
        {
            using var docLock = planned.LockDocument();
            using var tr = planned.Database.TransactionManager.StartTransaction();
            var result = body(tr);
            if (result.Ok)
            {
                tr.Commit();
            }
            else
            {
                tr.Abort();
            }
            return result;
        }
        catch (System.Exception ex)
        {
            // Dispose of the transaction without Commit aborts it, so no partial objects remain.
            return Fail($"The write failed and was undone; nothing was written ({ex.GetType().Name}: {ex.Message}). Tell the user.");
        }
    }

    private static ToolResult Fail(string message) => ToolResult.Failure([new ToolError("$", message)]);
}
