using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;
using TruckSense.Core;

namespace TruckSense.App;

public partial class DriftTester : UserControl
{
    readonly Stopwatch measurement = new();
    readonly List<StickPoint> left = new(), right = new();
    ControllerInput? input, lastSample;
    DriftReport? report;
    volatile bool testing;
    bool connected;
    int generation = -1, testGeneration;
    double lastFreshSeconds;
    string? backupFile, editedFile;
    DeadzonePatch? appliedPatch;
    public bool IsTesting => testing;
    public DriftTester() { InitializeComponent(); }
    public void Update(ControllerInput? current, bool isConnected, int connectionGeneration)
    {
        input = current; connected = isConnected;
        if (generation != connectionGeneration)
        {
            if (testing) Abort("Verbindung geändert. Bitte neu messen.");
            report = null; ApplyButton.IsEnabled = false; PreviewToggle.IsEnabled = false;
            generation = connectionGeneration;
        }
        if (!IsVisible && !testing) return;
        if (testing)
        {
            var elapsed = measurement.Elapsed.TotalSeconds;
            if (!connected || input == null || generation != testGeneration) Abort("Controller getrennt. Messung verworfen.");
            else if (elapsed < 1.5) MeasureStatus.Text = $"Loslassen · {Math.Ceiling(1.5 - elapsed):0} s";
            else if (elapsed < 7.5)
            {
                MeasureStatus.Text = $"Unberührt lassen · {Math.Ceiling(7.5 - elapsed):0} s";
                if (!ReferenceEquals(input, lastSample))
                {
                    left.Add(new(input.Lx, input.Ly)); right.Add(new(input.Rx, input.Ry)); lastSample = input; lastFreshSeconds = elapsed;
                }
            }
            else Complete();
            MeasureProgress.Value = testing ? Math.Clamp(elapsed / 7.5 * 100, 0, 100) : report != null ? 100 : 0;
        }
        var lp = input == null ? default : new StickPoint(input.Lx, input.Ly);
        var rp = input == null ? default : new StickPoint(input.Rx, input.Ry);
        LeftPlot.Update(lp, report?.Left, left, PreviewToggle.IsChecked == true, connected);
        RightPlot.Update(rp, report?.Right, right, PreviewToggle.IsChecked == true, connected);
    }
    void Start_Click(object sender, RoutedEventArgs e)
    {
        if (testing) { Abort("Messung abgebrochen."); return; }
        if (!connected || input == null) { MeasureStatus.Text = "Bitte zuerst einen DualSense verbinden."; return; }
        left.Clear(); right.Clear(); report = null; lastSample = input; testGeneration = generation;
        ApplyButton.IsEnabled = false; PreviewToggle.IsEnabled = false;
        LeftPattern.Text = RightPattern.Text = "Messung läuft …"; LeftZone.Text = RightZone.Text = "—";
        LeftZoneBar.Value = RightZoneBar.Value = 0;
        testing = true; lastFreshSeconds = 0; measurement.Restart(); StartButton.Content = "Abbrechen";
        FixStatus.Text = "Während der Messung pausieren Trigger und Vibration.";
    }
    void Abort(string text)
    {
        testing = false; measurement.Stop(); StartButton.Content = "Erneut testen";
        MeasureStatus.Text = text; MeasureProgress.Value = 0; report = null;
        ApplyButton.IsEnabled = PreviewToggle.IsEnabled = false;
    }
    void Complete()
    {
        if (measurement.Elapsed.TotalSeconds - lastFreshSeconds > .5) { Abort("Keine frischen Controllerdaten. Bitte erneut testen."); return; }
        testing = false; measurement.Stop(); StartButton.Content = "Erneut testen";
        try
        {
            report = new(StickDriftAnalyzer.Analyze(left), StickDriftAnalyzer.Analyze(right), DateTime.UtcNow);
            LeftPattern.Text = report.Left.Pattern; RightPattern.Text = report.Right.Pattern;
            LeftZone.Text = report.Left.Reliable ? $"X {report.Left.DeadzoneX * 100:0.0}% · Y {report.Left.DeadzoneY * 100:0.0}%" : "Neu messen";
            RightZone.Text = report.Right.Reliable ? $"X {report.Right.DeadzoneX * 100:0.0}% · Y {report.Right.DeadzoneY * 100:0.0}%" : "Neu messen";
            LeftZoneBar.Value = Math.Max(report.Left.DeadzoneX, report.Left.DeadzoneY) * 100;
            RightZoneBar.Value = Math.Max(report.Right.DeadzoneX, report.Right.DeadzoneY) * 100;
            PreviewToggle.IsEnabled = report.CanApply; ApplyButton.IsEnabled = report.CanApply;
            MeasureStatus.Text = report.CanApply ? "Messung fertig · Totzonen automatisch berechnet." : "Bewegung oder starke Abweichung. Unberührt erneut testen.";
            FixStatus.Text = report.CanApply ? "Vorschau testen oder ETS2 beenden und die Werte ins Profil übernehmen." : "Keine automatische Korrektur aus einer unsicheren Messung.";
            Details.Text = $"Links: Ruheversatz X {report.Left.BiasX * 100:0.0}% / Y {report.Left.BiasY * 100:0.0}%, Schwankung {report.Left.Jitter95 * 100:0.0}%, {report.Left.Samples} Messwerte.\nRechts: Ruheversatz X {report.Right.BiasX * 100:0.0}% / Y {report.Right.BiasY * 100:0.0}%, Schwankung {report.Right.Jitter95 * 100:0.0}%, {report.Right.Samples} Messwerte.\n\nFür Steam Input / andere radiale Filter: links {report.Left.RadialDeadzone * 100:0.0}%, rechts {report.Right.RadialDeadzone * 100:0.0}%. Diese Werte werden nicht automatisch in Steam geändert. ETS2 bekommt die getrennten Achsenwerte.\n\nEine kurze Ruhemessung erkennt Muster, keine sichere Hardwareursache. Sie prüft weder die volle Reichweite noch die Rückkehr zur Mitte. Totzonen verdecken Drift; sie reparieren keinen Sensor.";
            if (!report.CanApply) Details.Text = $"Keine Fixempfehlung aus dieser Messung.\nLinks: {report.Left.Pattern} ({report.Left.Samples} Werte).\nRechts: {report.Right.Pattern} ({report.Right.Samples} Werte).\n\nController erneut unberührt ablegen und wiederholen. Große Abweichungen können eine Bewegung während der Messung oder ein Hardwareproblem sein. Die kurze Messung unterscheidet die Ursache nicht sicher.";
        }
        catch (InvalidDataException ex) { Abort(ex.Message); }
    }
    static bool GameRunning()
    {
        var processes = Process.GetProcessesByName("eurotrucks2"); var result = processes.Length > 0;
        foreach (var process in processes) process.Dispose(); return result;
    }
    void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (report is not { CanApply: true }) return;
        if (GameRunning()) { FixStatus.Text = "ETS2 zuerst beenden. Im laufenden Spiel wird nichts verändert."; return; }
        var picker = new Microsoft.Win32.OpenFileDialog
        {
            Title = "controls.sii des gewünschten ETS2-Profils auswählen", Filter = "ETS2-Steuerung (controls.sii)|controls.sii",
            InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Euro Truck Simulator 2"), CheckFileExists = true
        };
        if (picker.ShowDialog(Window.GetWindow(this)) != true) return;
        try
        {
            var patch = Ets2DeadzoneFix.Prepare(File.ReadAllText(picker.FileName), report);
            if (!Confirm(patch)) return;
            backupFile = Ets2DeadzoneFix.Apply(picker.FileName, patch, GameRunning);
            appliedPatch = patch; editedFile = picker.FileName;
            RestoreButton.IsEnabled = true; RestoreButton.ToolTip = backupFile;
            FixStatus.Text = "ETS2-Profil aktualisiert. Backup liegt neben controls.sii. ETS2 neu starten.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.DecoderFallbackException)
        { FixStatus.Text = ex.Message; }
    }
    bool Confirm(DeadzonePatch patch)
    {
        var dialog = new Window { Owner = Window.GetWindow(this), Width = 560, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Background = new SolidColorBrush(Color.FromRgb(14, 14, 14)), Title = "ETS2-Totzonen" };
        WindowChrome.SetWindowChrome(dialog, new WindowChrome { CaptionHeight = 50, GlassFrameThickness = new Thickness(0), UseAeroCaptionButtons = false });
        var panel = new StackPanel { Margin = new Thickness(26) };
        panel.Children.Add(new TextBlock { Text = "ETS2-Totzonen übernehmen", FontSize = 22, Margin = new Thickness(0, 0, 0, 20) });
        foreach (var change in patch.Changes)
            panel.Children.Add(new TextBlock { Text = $"{change.Control}  ·  {change.StickAxis}\n{change.Before * 100:0.0}%  →  {change.After * 100:0.0}%", Margin = new Thickness(0, 0, 0, 16), FontSize = 14 });
        panel.Children.Add(new TextBlock { Text = "Prüfe die Zuordnung: x/y = linker Stick, rx/ry = rechter Stick. Bei abweichendem Steam-Remapping nicht übernehmen. Nur Totzonen werden geändert; Belegung und Kurven bleiben erhalten. Ein vollständiges Backup wird angelegt.", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Gray, Margin = new Thickness(0, 2, 0, 20) });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "Abbrechen", Margin = new Thickness(0, 0, 10, 0) }; cancel.Click += (_, _) => dialog.DialogResult = false;
        var apply = new Button { Content = "Übernehmen" }; apply.Click += (_, _) => dialog.DialogResult = true;
        actions.Children.Add(cancel); actions.Children.Add(apply); panel.Children.Add(actions);
        dialog.Content = new Border { Child = panel, BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromRgb(50, 50, 50)) };
        return dialog.ShowDialog() == true;
    }
    void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (backupFile == null || editedFile == null || appliedPatch == null) return;
        try
        {
            Ets2DeadzoneFix.Restore(editedFile, backupFile, appliedPatch, GameRunning);
            RestoreButton.IsEnabled = false; FixStatus.Text = "Ursprüngliche Steuerung wiederhergestellt. Backup bleibt erhalten.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { FixStatus.Text = ex.Message; }
    }
}
