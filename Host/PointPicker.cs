using Aiutocad.Ui.Chat;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;

namespace Aiutocad.Host;

/// <summary>
/// Point picking for the chat card. Called on the main thread from the palette (application context). Takes no
/// DocumentLock: GetPoint runs in command context, where AutoCAD manages its own command lock.
/// </summary>
internal sealed class PointPicker : IPointPicker
{
    // Closing the card cannot abort a waiting GetPoint (ct is unused after the start), so refuse a second one.
    private bool _waiting;

    public async Task<PickResult> PickPointAsync(string prompt, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (_waiting)
        {
            return new PickResult.Failed(PickFailure.Busy);
        }
        PickResult result = new PickResult.Failed(PickFailure.Error);
        _waiting = true;
        try
        {
            if (Application.DocumentManager.MdiActiveDocument is null)
            {
                return new PickResult.Failed(PickFailure.NoDocument);
            }
            await Application.DocumentManager.ExecuteInCommandContextAsync(
                _ =>
                {
                    result = Pick(prompt);
                    return Task.CompletedTask;
                },
                null);
        }
        catch (System.Exception)
        {
            result = new PickResult.Failed(PickFailure.Error);
        }
        finally
        {
            _waiting = false;
        }
        return result;
    }

    // Never throws: an exception inside the command context must not reach AutoCAD.
    private static PickResult Pick(string prompt)
    {
        try
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return new PickResult.Failed(PickFailure.NoDocument);
            }
            var editor = doc.Editor;
            Application.MainWindow.Focus();
            var response = editor.GetPoint(new PromptPointOptions($"\n{prompt.ReplaceLineEndings(" ")}") { AllowNone = false });
            if (response.Status == PromptStatus.Cancel)
            {
                return new PickResult.Cancelled();
            }
            if (response.Status != PromptStatus.OK)
            {
                return new PickResult.Failed(PickFailure.Error);
            }
            // GetPoint answers in the current UCS; the draw tools take WCS.
            var point = response.Value.TransformBy(editor.CurrentUserCoordinateSystem);
            return new PickResult.Point(point.X, point.Y);
        }
        catch (System.Exception)
        {
            return new PickResult.Failed(PickFailure.Error);
        }
    }
}
