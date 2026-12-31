using Avalonia;
using Avalonia.Controls;

namespace Patchover.App.Controls;

public enum NavIconKind
{
    Sync,
    History,
    Ignore,
    About,
}

public partial class NavIcon : UserControl
{
    public static readonly StyledProperty<NavIconKind> KindProperty =
        AvaloniaProperty.Register<NavIcon, NavIconKind>(nameof(Kind));

    static NavIcon()
    {
        KindProperty.Changed.AddClassHandler<NavIcon>((icon, _) => icon.RefreshKind());
    }

    public NavIconKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public NavIcon() => InitializeComponent();

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        RefreshKind();
    }

    private void RefreshKind()
    {
        if (SyncLayer is null)
        {
            return;
        }

        SyncLayer.IsVisible = Kind == NavIconKind.Sync;
        HistoryLayer.IsVisible = Kind == NavIconKind.History;
        IgnoreLayer.IsVisible = Kind == NavIconKind.Ignore;
        AboutLayer.IsVisible = Kind == NavIconKind.About;
    }
}