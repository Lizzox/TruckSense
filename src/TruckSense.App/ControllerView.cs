using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TruckSense.App;

/// <summary>One frozen bitmap rendered from the attributed GLB; no browser, 3D loop or input handling.</summary>
public sealed class ControllerView : Grid, IDisposable
{
    static readonly BitmapImage model = LoadImage();
    public string ModelStatus => "Feste Modellansicht · kein 3D-Prozess";
    public ControllerView()
    {
        Children.Add(new Image { Source = model, Stretch = Stretch.Uniform, IsHitTestVisible = false });
        var info = new Button { Content = "i", ToolTip = "3D-Modellnachweis", Width = 24, Height = 24, Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Opacity = .65 };
        var credits = new TextBlock { Foreground = Brushes.LightGray, FontSize = 11, TextWrapping = TextWrapping.Wrap, MaxWidth = 300 };
        AddLink(credits, "PS5 Controller · Taohid Animation", "https://sketchfab.com/3d-models/ps5-controller-b7bb9c5102a04cb0b1966c6d02bad7d6");
        credits.Inlines.Add(new LineBreak());
        AddLink(credits, "CC BY 4.0", "https://creativecommons.org/licenses/by/4.0/");
        credits.Inlines.Add(new Run("\nGLB-Aufbereitung: Kollynce / SafaElmali.\nFeste Renderansicht: TruckSense."));
        var popup = new Popup { PlacementTarget = info, Placement = PlacementMode.Top, StaysOpen = false, AllowsTransparency = true,
            Child = new Border { Background = new SolidColorBrush(Color.FromRgb(25,25,25)), BorderBrush = Brushes.DimGray, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(14), Child = credits } };
        info.Click += (_, _) => popup.IsOpen = !popup.IsOpen;
        Children.Add(info);
    }
    static BitmapImage LoadImage()
    {
        var image = new BitmapImage();image.BeginInit();image.UriSource = new Uri("pack://application:,,,/Assets/dualsense-static.png");image.CacheOption = BitmapCacheOption.OnLoad;image.EndInit();image.Freeze();return image;
    }
    static void AddLink(TextBlock text, string label, string url)
    {
        var link = new Hyperlink(new Run(label)) { NavigateUri = new Uri(url), Foreground = new SolidColorBrush(Color.FromRgb(215,245,174)) };
        link.RequestNavigate += (_, e) => { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });e.Handled = true; };
        text.Inlines.Add(link);
    }
    public void Dispose() { }
}
