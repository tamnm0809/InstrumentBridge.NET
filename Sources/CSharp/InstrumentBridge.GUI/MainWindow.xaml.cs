using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using InstrumentBridge.Extensions;
using InstrumentBridge.GUI.Themes;
using Microsoft.Win32;

namespace InstrumentBridge.GUI
{
    public partial class MainWindow : Window
    {
        private const int ReconnectDelay = 300;
        private const int BusyDelay = 20;

        private readonly ChartManager _chartManager = new ChartManager();
        private readonly Stopwatch _rateWatch = new Stopwatch();

        private SimulationOption _simulation = SimulationOption.Clean;
        private double _integrationTime = 20;
        private uint _scanToAverage = 1;
        private uint _boxcarWidth = 0;

        private bool _simulationChanged = true;
        private bool _settingsChanged = true;
        private double[] _wavelength = Array.Empty<double>();
        private double[] _spectrum = Array.Empty<double>();

        private CancellationTokenSource? _cancellation;
        private Task? _acquisition;

        private int _spectrumCount;
        private int _rateCount;
        private int _busyCount;
        private int _lostFrameCount;
        private int _reconnectCount;

        public MainWindow()
        {
            InitializeComponent();
            ThemeManager.Apply("Light");
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            InitPlot();

            cbPreset.ItemsSource = new[] { "Clean", "LowLight", "Saturated", "Flaky" };
            cbPreset.SelectedIndex = 0;
            ShowSettings();
            ShowSimulation();

            SimSpecErrorCode code = ApplyChanges();
            if (code == SimSpecErrorCode.Success)
                SetStatus("Connected", "Brush.Success");
            else
                SetStatus("Open failed: " + code, "Brush.Danger");
        }

        private async void Window_Closing(object? sender, CancelEventArgs e)
        {
            if (_acquisition == null)
                return;

            e.Cancel = true;
            _cancellation?.Cancel();
            await _acquisition;
            _ = Dispatcher.BeginInvoke(Close);
        }

        private async void btStart_Click(object sender, RoutedEventArgs e)
        {
            await StartAsync(false);
        }

        private async void btSingle_Click(object sender, RoutedEventArgs e)
        {
            await StartAsync(true);
        }

        private void btStop_Click(object sender, RoutedEventArgs e)
        {
            _cancellation?.Cancel();
        }

        private void btSave_Click(object sender, RoutedEventArgs e)
        {
            double[] spectrum = _spectrum;

            var dialog = new SaveFileDialog
            {
                Filter = "CSV file (*.csv)|*.csv",
                FileName = "spectrum_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".csv"
            };
            if (dialog.ShowDialog(this) != true)
                return;

            try
            {
                SaveCsv(dialog.FileName, _wavelength, spectrum);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                MessageBox.Show(this, ex.Message, "Save failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task StartAsync(bool single)
        {
            if (_acquisition != null)
                return;

            _spectrumCount = 0;
            _busyCount = 0;
            _lostFrameCount = 0;
            _reconnectCount = 0;
            ShowCounters();

            btStart.IsEnabled = false;
            btSingle.IsEnabled = false;
            btStop.IsEnabled = true;
            SetStatus("Running", "Brush.Success");

            _rateCount = 0;
            _rateWatch.Restart();
            _cancellation = new CancellationTokenSource();
            _acquisition = RunAsync(single, _cancellation.Token);
            await _acquisition;

            _acquisition = null;
            _cancellation.Dispose();
            _cancellation = null;

            btStart.IsEnabled = true;
            btSingle.IsEnabled = true;
            btStop.IsEnabled = false;
            lbRate.Text = "";
        }

        private void Setting_Click(object sender, RoutedEventArgs e)
        {
            RequestSettings();
        }

        private void Setting_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            ReadSettings();
        }

        private void Setting_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                ReadSettings();
        }

        private void Simulation_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            ReadSimulation();
        }

        private void Simulation_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                ReadSimulation();
        }

        private void cbPreset_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            uint seed = _simulation.Seed;

            switch (cbPreset.SelectedItem as string)
            {
                case "LowLight":
                    _simulation = SimulationOption.LowLight;
                    break;
                case "Saturated":
                    _simulation = SimulationOption.Saturated;
                    break;
                case "Flaky":
                    _simulation = SimulationOption.Flaky;
                    break;
                default:
                    _simulation = SimulationOption.Clean;
                    break;
            }

            _simulation.Seed = seed;
            ShowSimulation();
            RequestSimulation();
        }

        private async Task RunAsync(bool single, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                SimSpecErrorCode code = ApplyChanges();
                if (code == SimSpecErrorCode.Success)
                {
                    var result = await App.Runtime.GetSpectrumAsync(token);
                    code = result.Code;

                    if (code == SimSpecErrorCode.Success)
                        ShowSpectrum(result.Spectrum);
                }

                if (!await HandleErrorAsync(code))
                {
                    SetStatus("Stopped: " + code, "Brush.Danger");
                    return;
                }

                ShowCounters();
                if (single && code == SimSpecErrorCode.Success)
                {
                    SetStatus("Single spectrum done", "Brush.Success");
                    return;
                }

                await Dispatcher.Yield(DispatcherPriority.Background);
            }

            SetStatus("Stopped", "Brush.Gray");
        }

        private async Task<bool> HandleErrorAsync(SimSpecErrorCode code)
        {
            switch (code)
            {
                case SimSpecErrorCode.Success:
                case SimSpecErrorCode.SpectrometerCanceled:
                    return true;

                case SimSpecErrorCode.SpectrometerBusy:
                    _busyCount++;
                    await Task.Delay(BusyDelay);
                    return true;

                case SimSpecErrorCode.IOTimeout:
                    _lostFrameCount++;
                    return true;

                case SimSpecErrorCode.IOConnectionFailed:
                    SetStatus("Connection lost, reconnecting", "Brush.Warning");
                    await Task.Delay(ReconnectDelay);
                    if (App.Runtime.Reconnect() == SimSpecErrorCode.Success)
                    {
                        _reconnectCount++;
                        SetStatus("Running", "Brush.Success");
                    }
                    return true;

                default:
                    return false;
            }
        }

        private SimSpecErrorCode ApplyChanges()
        {
            SimSpecErrorCode code;

            if (_simulationChanged)
            {
                code = OpenSimulation();
                if (code != SimSpecErrorCode.Success)
                    return code;

                _simulationChanged = false;
                _settingsChanged = true;
            }

            if (_settingsChanged)
            {
                code = ApplySettings();
                if (code != SimSpecErrorCode.Success)
                    return code;

                _settingsChanged = false;
            }

            return SimSpecErrorCode.Success;
        }

        private SimSpecErrorCode OpenSimulation()
        {
            App.Runtime.CloseSystem();

            SimSpecErrorCode code = App.Runtime.ConfigureSimulation(_simulation);
            if (code != SimSpecErrorCode.Success)
                return code;

            code = App.Runtime.OpenSystem();
            if (code != SimSpecErrorCode.Success)
                return code;

            code = App.Runtime.GetSerialNumber(out string serial);
            if (code != SimSpecErrorCode.Success)
                return code;

            code = App.Runtime.GetWavelength(out double[] wavelength);
            if (code != SimSpecErrorCode.Success)
                return code;

            lbSerial.Text = serial;
            _wavelength = wavelength;
            if (_chartManager.Series.Count == 0)
                AddSeries(serial);

            return SimSpecErrorCode.Success;
        }

        private SimSpecErrorCode ApplySettings()
        {
            SimSpecErrorCode code = App.Runtime.SetIntegrationTime((uint)Math.Round(_integrationTime * 1000));
            if (code != SimSpecErrorCode.Success)
                return code;

            code = App.Runtime.SetScanToAverage(_scanToAverage);
            if (code != SimSpecErrorCode.Success)
                return code;

            code = App.Runtime.SetBoxcarWidth(_boxcarWidth);
            if (code != SimSpecErrorCode.Success)
                return code;

            code = App.Runtime.SetElectricDarkCorrection(tgDark.IsChecked == true);
            if (code != SimSpecErrorCode.Success)
                return code;

            return App.Runtime.SetLampEnable(tgLamp.IsChecked == true);
        }

        private void RequestSettings()
        {
            _settingsChanged = true;
            if (_acquisition != null)
                App.Runtime.CancelSpectrum();
        }

        private void RequestSimulation()
        {
            _simulationChanged = true;
            if (_acquisition != null)
                App.Runtime.CancelSpectrum();
        }

        private void ReadSettings()
        {
            if (!TryReadDouble(tbIntegration, out double integrationTime) || integrationTime < 1 || integrationTime > 65535 ||
                !TryReadUInt(tbAverage, out uint scanToAverage) || scanToAverage < 1 ||
                !TryReadUInt(tbBoxcar, out uint boxcarWidth) || boxcarWidth > 2048)
            {
                ShowSettings();
                lbInvalidInput.Text = "Value not accepted. Integration 1-65535 ms, scans 1 or more, boxcar 0-2048.";
                return;
            }

            lbInvalidInput.Text = "";
            if (integrationTime == _integrationTime && scanToAverage == _scanToAverage && boxcarWidth == _boxcarWidth)
                return;

            _integrationTime = integrationTime;
            _scanToAverage = scanToAverage;
            _boxcarWidth = boxcarWidth;
            RequestSettings();
        }

        private void ReadSimulation()
        {
            if (!TryReadUInt(tbSeed, out uint seed) ||
                !TryReadDouble(tbSignalScale, out double signalScale) || signalScale < 0 ||
                !TryReadDouble(tbReadNoise, out double readNoise) || readNoise < 0 ||
                !TryReadUInt(tbBusy, out uint busy) || busy > 100 ||
                !TryReadUInt(tbDisconnect, out uint disconnect) || disconnect > 100 ||
                !TryReadUInt(tbLostFrame, out uint lostFrame) || lostFrame > 100 ||
                busy + disconnect + lostFrame > 100)
            {
                ShowSimulation();
                lbInvalidInput.Text = "Value not accepted. No negative values, fault rates up to 100% in total.";
                return;
            }

            lbInvalidInput.Text = "";
            if (seed == _simulation.Seed && signalScale == _simulation.SignalScale && readNoise == _simulation.ReadNoise &&
                busy == _simulation.BusyPercent && disconnect == _simulation.DisconnectPercent && lostFrame == _simulation.LostFramePercent)
                return;

            _simulation.Seed = seed;
            _simulation.SignalScale = signalScale;
            _simulation.ReadNoise = readNoise;
            _simulation.BusyPercent = (int)busy;
            _simulation.DisconnectPercent = (int)disconnect;
            _simulation.LostFramePercent = (int)lostFrame;
            RequestSimulation();
        }

        private void ShowSettings()
        {
            tbIntegration.Text = _integrationTime.ToString(CultureInfo.InvariantCulture);
            tbAverage.Text = _scanToAverage.ToString();
            tbBoxcar.Text = _boxcarWidth.ToString();
        }

        private void ShowSimulation()
        {
            tbSeed.Text = _simulation.Seed.ToString();
            tbSignalScale.Text = _simulation.SignalScale.ToString(CultureInfo.InvariantCulture);
            tbReadNoise.Text = _simulation.ReadNoise.ToString(CultureInfo.InvariantCulture);
            tbBusy.Text = _simulation.BusyPercent.ToString();
            tbDisconnect.Text = _simulation.DisconnectPercent.ToString();
            tbLostFrame.Text = _simulation.LostFramePercent.ToString();
        }

        private void ShowSpectrum(double[] spectrum)
        {
            _spectrum = spectrum;
            btSave.IsEnabled = true;
            _chartManager.UpdateSeries(0, _wavelength, spectrum);

            App.Runtime.IsSaturated(out bool saturated);
            bdSaturated.Visibility = saturated ? Visibility.Visible : Visibility.Collapsed;

            int index = Array.IndexOf(spectrum, spectrum.Max());
            lbMaxIntensity.Text = spectrum[index].ToString("N0", CultureInfo.InvariantCulture);
            lbMaxWavelength.Text = "counts at " + _wavelength[index].ToString("F1", CultureInfo.InvariantCulture) + " nm";

            _spectrumCount++;
            _rateCount++;
            if (_rateWatch.ElapsedMilliseconds >= 1000)
            {
                double rate = _rateCount / _rateWatch.Elapsed.TotalSeconds;
                lbRate.Text = rate.ToString("F1", CultureInfo.InvariantCulture) + " spectra/s";
                _rateCount = 0;
                _rateWatch.Restart();
            }
        }

        private void ShowCounters()
        {
            lbSpectra.Text = _spectrumCount.ToString();
            lbBusy.Text = _busyCount.ToString();
            lbLostFrames.Text = _lostFrameCount.ToString();
            lbReconnects.Text = _reconnectCount.ToString();
        }

        private void SetStatus(string text, string brushKey)
        {
            lbStatus.Text = text;
            elStatus.Fill = (Brush)FindResource(brushKey);
        }

        private void InitPlot()
        {
            _chartManager.Register(plotSpectrum, toolSpectrum, footerSpectrum);
            _chartManager.ApplyTheme(
                plotSpectrum,
                GetPlotColor("Theme.Brush.Surface"),
                GetPlotColor("Theme.Brush.Foreground"),
                GetPlotColor("Theme.Brush.Hover"));
        }

        private void AddSeries(string serial)
        {
            _chartManager.AddSignalSeries(
                serial,
                "Intensity",
                new Dictionary<string, double[]> { { "wavelengths", _wavelength } });

            _chartManager.Series[0].IsBound = true;
            _chartManager.DefaultLimitBottom = new ScottPlot.Range(200, 1100);
            _chartManager.DefaultLimitLeft = new ScottPlot.Range(-1500, 68000);
            _chartManager.Plot.Axes.SetLimits(180, 1120, -1500, 68000);
            _chartManager.Refresh();
        }

        private ScottPlot.Color GetPlotColor(string brushKey)
        {
            Color color = ((SolidColorBrush)FindResource(brushKey)).Color;
            return new ScottPlot.Color(color.R, color.G, color.B, color.A);
        }

        private static void SaveCsv(string path, double[] wavelength, double[] spectrum)
        {
            var text = new StringBuilder();
            text.AppendLine("Wavelength (nm),Intensity (count)");
            for (int i = 0; i < spectrum.Length; i++)
            {
                text.Append(wavelength[i].ToString("F3", CultureInfo.InvariantCulture));
                text.Append(',');
                text.AppendLine(spectrum[i].ToString("F2", CultureInfo.InvariantCulture));
            }

            File.WriteAllText(path, text.ToString());
        }

        private static bool TryReadDouble(TextBox textBox, out double value)
        {
            return double.TryParse(textBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
        }

        private static bool TryReadUInt(TextBox textBox, out uint value)
        {
            return uint.TryParse(textBox.Text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }
    }
}
