using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using TruckSense.Core;

namespace TruckSense.App;

public partial class MainWindow : Window
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    readonly DualSenseController controller = new();
    readonly TelemetryReader telemetry = new();
    readonly IndicatorAnimation indicators = new();
    readonly CancellationTokenSource cancellation = new();
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly string settingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TruckSense", "settings.json");
    AppSettings settings = new();
    Task? loop;
    volatile bool demo;
    volatile string? test;
    DateTime testUntil;
    bool ready;
    bool closing;
    volatile bool minimized;
    volatile int activePage;
    readonly Dictionary<ProgressBar,double> barTargets = new();
    double rollTarget = double.NaN;
    readonly DispatcherTimer saveTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => { var dark = 1; DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref dark, sizeof(int)); };
        try { if (File.Exists(settingsPath)) settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(settingsPath)) ?? new(); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { FooterStatus.Text = "Einstellungen konnten nicht geladen werden."; }
        settings.Strength = double.IsFinite(settings.Strength) ? Math.Clamp(settings.Strength, 0, 100) : 40;
        settings.Brightness = double.IsFinite(settings.Brightness) ? Math.Clamp(settings.Brightness, 0, 100) : 70;
        EffectsToggle.IsChecked = settings.EffectsEnabled; TriggersToggle.IsChecked = settings.TriggersEnabled;
        LightsToggle.IsChecked = settings.LightsEnabled; RumbleToggle.IsChecked = settings.RumbleEnabled;
        StrengthSlider.Value = settings.Strength; BrightnessSlider.Value = settings.Brightness;
        Select(ProfileCombo, settings.Profile); Select(LightCombo, settings.LightMode);
        ready = true; CaptureSettings();
        saveTimer.Tick += (_, _) => { saveTimer.Stop(); SaveSettings(); };
        Loaded += (_, _) => loop = Task.Run(RunLoop);
        Closing += OnClosing;
        StateChanged += (_,_) => { minimized = WindowState == WindowState.Minimized; Gauge.Suspended = minimized; if (!minimized) Gauge.Resume(); };
    }
    static void Select(ComboBox combo, string content)
    { foreach (ComboBoxItem item in combo.Items) if ((string)item.Content == content) combo.SelectedItem = item; }
    async Task RunLoop()
    {
        int tick = 0;
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(33));
            while (await timer.WaitForNextTickAsync(cancellation.Token))
            {
                controller.Scan();
                var live = telemetry.Read();
                var state = demo ? DemoTelemetry.At(clock.Elapsed.TotalSeconds) : live;
                if (DateTime.UtcNow > testUntil) test = null;
                var effectState = demo ? new TruckState() : live;
                var indicatorFrame = indicators.Update(effectState, settings, clock.Elapsed.TotalSeconds, test);
                var effect = EffectEngine.Evaluate(effectState, settings, clock.Elapsed.TotalSeconds, test, indicatorFrame);
                if (DriftPanel.IsTesting) effect = effect with { LeftMotor = 0, RightMotor = 0, BrakeForce = 0, ThrottleForce = 0 };
                controller.Send(effect);
                var updateText = tick++ % 3 == 0;
                if (!DriftPanel.IsTesting && (minimized || !updateText && activePage != 3)) continue;
                await Dispatcher.InvokeAsync(() =>
                {
                    DriftPanel.Update(controller.Input, controller.Connected, controller.ConnectionGeneration);
                    if (activePage == 0)
                    {
                        Gauge.Speed = state.Speed; Gauge.Active = state.Connected; Gauge.Limit = state.SpeedLimit;
                        SmoothBar(BrakeBar, (controller.Input?.L2 ?? 0) * 100);
                        SmoothBar(ThrottleBar, (controller.Input?.R2 ?? 0) * 100);
                    }
                    if (updateText && !minimized) UpdateUi(state, effect);
                }, DispatcherPriority.Background);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            await Dispatcher.InvokeAsync(() => FooterStatus.Text = "Verbindungsfehler: " + ex.Message);
        }
        finally { controller.Dispose(); telemetry.Dispose(); }
    }
    void UpdateUi(TruckState t, EffectFrame effect)
    {
        var active = t.Connected;
        string V(double value, string format = "0.0") => active ? value.ToString(format, System.Globalization.CultureInfo.InvariantCulture) : "—";
        SourceBadge.Text = demo ? "●  DEMO / SIMULIERT" : active ? t.Paused ? "Ⅱ  ETS2 PAUSIERT" : "●  ETS2 LIVE" : "○  WARTE AUF ETS2";
        SourceBadge.Foreground = new SolidColorBrush(demo ? Color.FromRgb(255, 195, 110) : active ? Color.FromRgb(215, 245, 174) : Color.FromRgb(155, 155, 155));
        if (activePage == 0)
        {
        TruckName.Text = t.Truck; RpmText.Text = V(t.Rpm, "0") + " rpm";
        SmoothBar(RpmBar, active ? Math.Clamp(t.Rpm / Math.Max(1, t.RpmMax) * 100, 0, 100) : 0);
        GearMeter.Value = active ? Math.Abs(t.Gear) : 0;
        AccelMeter.Value = t.Acceleration * 4;
        GearText.Text = !active ? "—" : t.Gear == 0 ? "N" : t.Gear < 0 ? "R" + Math.Abs(t.Gear) : t.Gear.ToString();
        AccelText.Text = V(t.Acceleration) + " m/s²";
        FuelText.Text = V(t.FuelPercent) + " %"; FuelDetail.Text = $"{V(t.Fuel)} / {V(t.FuelCapacity)} Liter"; SmoothBar(FuelBar, t.FuelPercent);
        WaterText.Text = V(t.Water, "0") + " °C"; OilText.Text = "Öl  " + V(t.Oil, "0") + " °C";
        SmoothBar(WaterBar, active ? Math.Clamp(t.Water, 0, 120) : 0);
        WaterBar.Foreground = new SolidColorBrush(t.Water > 100 ? Color.FromRgb(255, 170, 95) : Color.FromRgb(205, 205, 205));
        AirText.Text = V(t.Air, "0") + " psi"; RetarderText.Text = "Retarder  " + (active ? t.Retarder : "—");
        SmoothBar(AirBar, active ? Math.Clamp(t.Air, 0, 145) : 0);
        RollText.Text = V(t.Roll, "0.00") + " °"; VoltageText.Text = "Bordnetz  " + V(t.Voltage) + " V";
        if (double.IsNaN(rollTarget) || Math.Abs(rollTarget-t.Roll)>=.01) { rollTarget=t.Roll; RollMeter.BeginAnimation(BalanceMeter.ValueProperty, new DoubleAnimation(t.Roll, TimeSpan.FromMilliseconds(160))); }
        DestinationText.Text = string.IsNullOrEmpty(t.Destination) ? "Keine aktive Route" : t.Destination;
        CargoText.Text = active ? t.Cargo : "SCS-Plugin installieren und ETS2 starten.";
        RouteText.Text = V(t.RouteKm, "0") + " km  ·  " + V(t.RouteMinutes, "0") + " min";
        OdoText.Text = "Kilometerstand  " + V(t.Odometer) + " km";
        var blink = t.BlinkOn && active;
        SignalsText.Text = $"{(t.Left && blink ? "◀" : "○")} Links     {(t.Hazard && blink ? "▲" : "○")} Warnblinker     {(t.Right && blink ? "▶" : "○")} Rechts";
        SignalsText.Foreground = new SolidColorBrush(blink ? Colors.Orange : Color.FromRgb(115, 115, 115));
        var off = new SolidColorBrush(Color.FromRgb(65, 65, 65));
        LeftIndicator.Foreground = t.Left && blink ? Brushes.Orange : off;
        RightIndicator.Foreground = t.Right && blink ? Brushes.Orange : off;
        HazardIndicator.Foreground = t.Hazard && blink ? Brushes.Orange : off;
        ConnectionBadge.Text = controller.Connected ? "●  " + (controller.Bluetooth ? "BLUETOOTH" : "USB") : "○  GETRENNT";
        ControllerStatus.Text = controller.Status + (controller.Input is { } ci ? $" · Akku {ci.Battery}%" : "");
        BrakeLabel.Text = $"{(controller.Input?.L2 ?? 0) * 100:0}%";
        ThrottleLabel.Text = $"{(controller.Input?.R2 ?? 0) * 100:0}%";
        BrakeResistance.Value = effect.BrakeForce; ThrottleResistance.Value = effect.ThrottleForce;
        SmoothBar(BatteryBar, controller.Input?.Battery ?? 0);
        BatteryText.Text = controller.Input is { } battery ? $"{battery.Battery}%" : "—";
        BatteryBar.Foreground = new SolidColorBrush(controller.Input?.Battery <= 15 ? Color.FromRgb(255, 185, 90) : Color.FromRgb(205, 205, 205));
        }
        if (activePage == 1 && controller.Input is { } input)
        {
            InputText.Text = $"L-Stick  {input.Lx,6:0.00} / {input.Ly,6:0.00}     R-Stick  {input.Rx,6:0.00} / {input.Ry,6:0.00}\nL2       {input.L2 * 100,6:0.0} %            R2       {input.R2 * 100,6:0.0} %\nAkku     {input.Battery,6} %\nGyro     X {input.GyroX,6}   Y {input.GyroY,6}   Z {input.GyroZ,6} (raw)\nTouch    {(input.Touch ? $"{input.TouchX} / {input.TouchY}" : "nicht berührt")}\nTasten   {(string.IsNullOrEmpty(input.Buttons) ? "—" : input.Buttons)}";
        }
        else if (activePage == 1) InputText.Text = "Kein Controller verbunden.";
        TestStatus.Text = DriftPanel.IsTesting ? "Driftmessung · Effekte pausiert" : test == null ? "Bereit · Tests dauern 3 Sekunden" : test + " · 3 s";
        DiagnosticsText.Text = controller.Status + "\n" + telemetry.Status + "\n" + ControllerVisual.ModelStatus + (demo ? "\nDemo aktiv: keine Telemetrie-Effekte am echten Controller." : "");
        FooterStatus.Text = (demo ? "Demo-Daten · Controller-Effekte nur über Labortests" : telemetry.Status) + (settings.EffectsEnabled ? "" : " · Effekte deaktiviert");
    }
    void SmoothBar(ProgressBar bar, double value)
    {
        if (barTargets.TryGetValue(bar,out var previous) && Math.Abs(previous-value)<.05) return;
        barTargets[bar] = value;
        bar.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty,
            new DoubleAnimation(value, TimeSpan.FromMilliseconds(120)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
    }
    void Minimize_Click(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);
    void Maximize_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this); else SystemCommands.MaximizeWindow(this);
    }
    void Close_Click(object sender, RoutedEventArgs e) => Close();
    void Navigate(int page)
    {
        activePage = page;
        var host = page == 1 ? LabModelHost : DashboardModelHost;
        if (ControllerVisual.Parent != host)
        {
            if (ControllerVisual.Parent is Grid previousHost) previousHost.Children.Remove(ControllerVisual);
            host.Children.Add(ControllerVisual);
        }
        DashboardPage.Visibility = page == 0 ? Visibility.Visible : Visibility.Collapsed;
        ControllerPage.Visibility = page == 1 ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = page == 2 ? Visibility.Visible : Visibility.Collapsed;
        DriftPanel.Visibility = page == 3 ? Visibility.Visible : Visibility.Collapsed;
        PageTitle.Text = new[] { "Fahrübersicht", "Controller", "Einstellungen", "Stickdrift" }[page];
        PageEyebrow.Text = new[] { "ETS2", "DUALSENSE", "SETUP", "MESSUNG & TOTZONE" }[page];
        PageSubtitle.Text = new[] { "Telemetrie und Controller in Echtzeit.", "Eingaben prüfen und Effekte testen.", "Widerstand, Licht und Vibration einstellen.", "Ruheposition messen und passende Totzonen berechnen." }[page];
        var buttons = new[] { NavDashboard, NavController, NavSettings, NavDrift };
        for (int i = 0; i < buttons.Length; i++) { buttons[i].Background = new SolidColorBrush(i == page ? Color.FromRgb(43, 43, 43) : Colors.Transparent); buttons[i].Foreground = new SolidColorBrush(i == page ? Colors.White : Color.FromRgb(155, 155, 155)); }
        FrameworkElement target = page == 3 ? DriftPanel : new[] { DashboardPage, ControllerPage, SettingsPage }[page];
        target.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        var translate = new TranslateTransform(); target.RenderTransform = translate;
        translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(280)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }
    void Dashboard_Click(object sender, RoutedEventArgs e) => Navigate(0);
    void Controller_Click(object sender, RoutedEventArgs e) => Navigate(1);
    void Settings_Click(object sender, RoutedEventArgs e) => Navigate(2);
    void Drift_Click(object sender, RoutedEventArgs e) => Navigate(3);
    void Demo_Click(object sender, RoutedEventArgs e) { demo = !demo; DemoButton.Content = demo ? "Demo beenden" : "Demo starten"; }
    void Test_Click(object sender, RoutedEventArgs e)
    {
        if (DriftPanel.IsTesting) { TestStatus.Text = "Driftmessung läuft · Effekte pausiert"; return; }
        if (!controller.Connected) { TestStatus.Text = "Bitte zuerst einen DualSense verbinden."; return; }
        if (!settings.EffectsEnabled) { TestStatus.Text = "Bitte Controller-Effekte in den Einstellungen aktivieren."; return; }
        testUntil = DateTime.UtcNow.AddSeconds(3); test = (string)((Button)sender).Tag;
    }
    void Stop_Click(object sender, RoutedEventArgs e) { test = null; EffectsToggle.IsChecked = false; }
    void Settings_Changed(object sender, RoutedEventArgs e) => CaptureSettings();
    void Slider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => CaptureSettings();
    void Combo_Changed(object sender, SelectionChangedEventArgs e) => CaptureSettings();
    void CaptureSettings()
    {
        if (!ready) return;
        settings = new AppSettings
        {
            EffectsEnabled = EffectsToggle.IsChecked == true, TriggersEnabled = TriggersToggle.IsChecked == true,
            LightsEnabled = LightsToggle.IsChecked == true, RumbleEnabled = RumbleToggle.IsChecked == true,
            Strength = StrengthSlider.Value, Brightness = BrightnessSlider.Value,
            Profile = (string)((ComboBoxItem)ProfileCombo.SelectedItem).Content,
            LightMode = (string)((ComboBoxItem)LightCombo.SelectedItem).Content
        };
        StrengthLabel.Text = $"Effektstärke · {settings.Strength:0} %"; BrightnessLabel.Text = $"LED-Helligkeit · {settings.Brightness:0} %";
        saveTimer.Stop(); saveTimer.Start();
    }
    void SaveSettings()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!); File.WriteAllText(settingsPath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { FooterStatus.Text = "Speichern fehlgeschlagen: " + ex.Message; }
    }
    static void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    void Plugin_Click(object sender, RoutedEventArgs e) => OpenUrl("https://github.com/RenCloud/scs-sdk-plugin/releases");
    void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "ETS2-Installationsordner auswählen" };
        if (dialog.ShowDialog() == true) Process.Start(new ProcessStartInfo("explorer.exe", dialog.FolderName) { UseShellExecute = true });
    }
    async void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (closing) return;
        e.Cancel = true; closing = true; saveTimer.Stop(); SaveSettings(); cancellation.Cancel();
        if (loop != null) await loop;
        ControllerVisual.Dispose();
        cancellation.Dispose(); Close();
    }
}
