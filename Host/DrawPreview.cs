using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;

namespace Aiutocad.Host;

/// <summary>
/// Transient graphics of the planned entities while the confirmation card is open. Main thread only; never throws.
/// EraseTransient only works while the owning document is active (elsewhere it reports success but leaves the graphics),
/// and disposing an entity that is still drawn makes REGEN hang Civil 3D. So an entity that could not be erased is leaked.
/// </summary>
internal sealed class DrawPreview : IDisposable
{
    private readonly Document _owner;
    private readonly IReadOnlyList<Entity> _entities;
    private readonly IntegerCollection _viewports = new(); // empty = all viewports
    private readonly List<Entity> _shown = [];
    private bool _disposed;

    private DrawPreview(Document owner, IReadOnlyList<Entity> entities)
    {
        _owner = owner;
        _entities = entities;
    }

    /// <summary>Null when the preview could not be built or shown; nothing is left on screen then.</summary>
    public static DrawPreview? TryShow(Document owner, Func<IReadOnlyList<Entity>> build)
    {
        DrawPreview? preview = null;
        try
        {
            preview = new DrawPreview(owner, build());
            if (preview.Show())
            {
                return preview;
            }
        }
        catch (System.Exception)
        {
            // The card says the preview is not available; writing does not depend on it.
        }
        preview?.Dispose();
        return null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        Application.DocumentManager.DocumentToBeDeactivated -= OnDocumentLeaving;
        Application.DocumentManager.DocumentToBeDestroyed -= OnDocumentLeaving;
        if (ReferenceEquals(Application.DocumentManager.MdiActiveDocument, _owner))
        {
            Erase();
        }
        foreach (var e in _entities)
        {
            if (_shown.Contains(e))
            {
                GC.SuppressFinalize(e); // still drawn: the finalizer must not delete it either
            }
            else
            {
                e.Dispose();
            }
        }
    }

    private bool Show()
    {
        if (!ReferenceEquals(Application.DocumentManager.MdiActiveDocument, _owner))
        {
            return false;
        }
        Application.DocumentManager.DocumentToBeDeactivated += OnDocumentLeaving;
        Application.DocumentManager.DocumentToBeDestroyed += OnDocumentLeaving;
        foreach (var e in _entities)
        {
            _shown.Add(e); // before the call, so a half-added entity is erased or leaked, never disposed while drawn
            if (!TransientManager.CurrentTransientManager.AddTransient(e, TransientDrawingMode.DirectShortTerm, 128, _viewports))
            {
                return false;
            }
        }
        return true;
    }

    // Deactivation is raised while the old document is still active, the last moment the erase works.
    private void OnDocumentLeaving(object sender, DocumentCollectionEventArgs e)
    {
        if (ReferenceEquals(e.Document, _owner) && ReferenceEquals(Application.DocumentManager.MdiActiveDocument, _owner))
        {
            Erase();
        }
    }

    private void Erase() => _shown.RemoveAll(e =>
    {
        try
        {
            return TransientManager.CurrentTransientManager.EraseTransient(e, _viewports);
        }
        catch (System.Exception)
        {
            return false;
        }
    });
}
