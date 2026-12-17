using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Aiutocad.Ui.Chat;

/// <summary>Decorative icon-font glyph: hidden from screen readers (raw view only); the neighbouring text carries the meaning.</summary>
public sealed class IconGlyph : TextBlock
{
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(IconGlyph owner) : TextBlockAutomationPeer(owner)
    {
        protected override bool IsControlElementCore() => false;

        protected override bool IsContentElementCore() => false;
    }
}
