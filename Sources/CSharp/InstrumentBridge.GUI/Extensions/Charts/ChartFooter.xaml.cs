#nullable disable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace InstrumentBridge.Extensions
{
    public partial class ChartFooter : UserControl
    {
        public event EventHandler CloseFooter = null;
        public event EventHandler ChangeAxis = null;
        public event EventHandler ChangeModel = null;
        public event EventHandler<int> ChangedByIndex = null;
        public event EventHandler<double> ChangedByValue = null;

        public BindingList<ModelItem> Models => _models;
        public ModelItem SelectedModel
        {
            get => _selectedModel ?? _models.FirstOrDefault();
            private set
            {
                _selectedModel = value;
                if (!Equals(cbModels.SelectedItem, value)) 
                    cbModels.SelectedItem = value;
            }
        }
        public List<AxisDefinition> AvailableAxes => _availableAxes;
        public string CurrentAxisKey
        {
            get => _currentAxisDef?.Key ?? string.Empty;
            set
            {
                int idx = _availableAxes.FindIndex(a => a.Key == value);
                if (idx < 0) 
                    return;

                _currentAxisDef = _availableAxes[idx];
                _suppressAxisEvent = true;
                cbAxis.SelectedIndex = idx;
                _suppressAxisEvent = false;
                UpdateAxisLabel();
            }
        }
        public double[] Sources
        {
            get
            {
                return  SelectedModel?.GetCurrentSource(_currentAxisDef?.Key ?? string.Empty) ?? Array.Empty<double>();
            }
        }

        private readonly List<AxisDefinition> _availableAxes = new List<AxisDefinition>();
        private readonly BindingList<ModelItem> _models = new BindingList<ModelItem>();
        private ModelItem _selectedModel = null;
        private AxisDefinition _currentAxisDef = null;
        private int _currentAnnoIdx = -1;
        private double _currentSnapIdx = double.NaN;
        private bool _suppressAxisEvent;
        private List<CaptureItem> _currentCaptures = new List<CaptureItem>();

        private const int CaptureRenderIntervalMs = 100;
        private readonly DispatcherTimer _renderTimer;
        private DateTime _lastRender = DateTime.MinValue;
        private List<CaptureItem> _pendingCaptures;

        public ChartFooter()
        {
            InitializeComponent();
            _renderTimer = new DispatcherTimer(DispatcherPriority.Render, Dispatcher);
            _renderTimer.Tick += (s, e) =>
            {
                _renderTimer.Stop();
                RenderCaptures(_pendingCaptures);
            };
            SetAvailableAxes(new List<AxisDefinition>
            { 
                new AxisDefinition()
                {
                    Key = "wavelengths",
                    DisplayName = "Wavelengths (nm)"
                }
            });
            cbModels.ItemsSource = _models;
        }

        public void UpdateModel(string serial, Dictionary<string, double[]> axisData = null)
        {
            if (string.IsNullOrWhiteSpace(serial))
                return;

            var existing = _models.FirstOrDefault(m => m.SerialNumber == serial);
            if (existing == null)
            {
                existing = new ModelItem
                {
                    SerialNumber = serial
                };
                _models.Add(existing);
            }

            if (axisData != null)
            {
                foreach (var kv in axisData)
                {
                    existing.AxisData[kv.Key] = kv.Value;
                }
            }

            if (cbModels.SelectedIndex < 0 && _models.Count > 0)
                cbModels.SelectedIndex = 0;
        }

        public void ShowValue(List<CaptureItem> captures = null, double value = 0.0, int idx = -1)
        {
            Visibility = Visibility.Visible;
            _currentAnnoIdx = idx;
            if (_currentSnapIdx != value)
            {
                _currentSnapIdx = value;
                tbX.Text = value.ToString("0.###");
            }

            ScheduleRender(captures);
        }
        private void ScheduleRender(List<CaptureItem> captures)
        {
            _pendingCaptures = captures;
            if (_renderTimer.IsEnabled)
                return;

            TimeSpan elapsed = DateTime.UtcNow - _lastRender;
            if (elapsed.TotalMilliseconds >= CaptureRenderIntervalMs)
            {
                RenderCaptures(captures);
                return;
            }

            _renderTimer.Interval = TimeSpan.FromMilliseconds(CaptureRenderIntervalMs) - elapsed;
            _renderTimer.Start();
        }

        public void SetAvailableAxes(List<AxisDefinition> axes = null)
        {
            _availableAxes.Clear();
            if (axes != null)
                _availableAxes.AddRange(axes);

            InitCombobox();
        }
        public void AddAxis(AxisDefinition axis)
        {
            if (axis == null ||
                string.IsNullOrWhiteSpace(axis.Key) ||
                _availableAxes.Any(a => a.Key == axis.Key))
                return;

            _availableAxes.Add(axis);
            InitCombobox();
        }
        public void AddAxes(List<AxisDefinition> axes = null)
        {
            if (axes == null)
                return;

            foreach (var axis in axes)
            {
                if (axis != null &&
                    !string.IsNullOrWhiteSpace(axis.Key) &&
                    !_availableAxes.Any(a => a.Key == axis.Key))
                {
                    _availableAxes.Add(axis);
                }
            }

            InitCombobox();
        }
        public void ClearAxes()
        {
            _availableAxes.Clear();
            _currentAxisDef = null;
            InitCombobox();
        }

        private void InitCombobox()
        {
            _suppressAxisEvent = true;
            cbAxis.ItemsSource = null;
            cbAxis.ItemsSource = _availableAxes;

            int idx = _availableAxes.FindIndex(a => a.Key == _currentAxisDef?.Key);
            if (_availableAxes.Count > 0)
            {
                if (idx < 0) idx = 0;
                _currentAxisDef = _availableAxes[idx];
                cbAxis.SelectedIndex = idx;
            }
            else
            {
                cbAxis.SelectedIndex = -1;
            }

            _suppressAxisEvent = false;
            UpdateAxisLabel();
        }
        private void UpdateAxisLabel()
        {
            lbAxis.Text = _currentAxisDef?.DisplayName ?? string.Empty;
        }

        private void Comboboxes_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sender == cbAxis && cbAxis.SelectedItem is AxisDefinition axis)
            {
                _currentAxisDef = axis;
                UpdateAxisLabel();
                if (!_suppressAxisEvent)
                    ChangeAxis?.Invoke(this, EventArgs.Empty);
            }
            else if (sender == cbModels && cbModels.SelectedItem is ModelItem model && _selectedModel != model)
            {
                _selectedModel = model;
                ChangeModel?.Invoke(this, EventArgs.Empty);
            }
        }
        private void BtClose_Click(object sender, RoutedEventArgs e)
        {
            Visibility = Visibility.Collapsed;
            CloseFooter?.Invoke(this, EventArgs.Empty);
        }
        private void Buttons_Click(object sender, RoutedEventArgs e)
        {
            if (sender == btPrev && _currentAnnoIdx > 0)
                ChangedByIndex?.Invoke(this, _currentAnnoIdx - 1);

            else if (sender == btNext && _currentAnnoIdx < Sources.Length - 1)
                ChangedByIndex?.Invoke(this, _currentAnnoIdx + 1);
        }
        private void Textbox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                CommitValue();
                e.Handled = true;
            }
        }
        private void Textbox_LostFocus(object sender, RoutedEventArgs e)
        {
            CommitValue();
        }
        private void CommitValue()
        {
            var values = Sources;
            if (values.Length == 0)
                return;

            if (!double.TryParse(tbX.Text, out var value) || value < 0 || value > values[values.Length - 1])
            {
                tbX.Text = _currentSnapIdx.ToString("0.###");
                return;
            }

            _currentSnapIdx = value;
            ChangedByValue?.Invoke(this, value);
        }
        private void PCaptures_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            RenderCaptures(_currentCaptures);
        }
        private void RenderCaptures(List<CaptureItem> captures = null)
        {
            _currentCaptures = captures ?? new List<CaptureItem>();
            _lastRender = DateTime.UtcNow;

            // Labels reused: only their text / color change while the values update
            while (captureItems.Children.Count > _currentCaptures.Count)
                captureItems.Children.RemoveAt(captureItems.Children.Count - 1);

            for (int i = 0; i < _currentCaptures.Count; i++)
            {
                var item = _currentCaptures[i];
                TextBlock label;
                if (i < captureItems.Children.Count)
                {
                    label = (TextBlock)captureItems.Children[i];
                }
                else
                {
                    label = new TextBlock
                    {
                        Margin = new Thickness(0, 0, 14, 2),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    captureItems.Children.Add(label);
                }

                string text = $"{item.SerialNumber}: {item.CurrentValue:0.###}";
                if (label.Text != text)
                    label.Text = text;

                var color = Color.FromArgb(
                    item.CurrentColor.A,
                    item.CurrentColor.R,
                    item.CurrentColor.G,
                    item.CurrentColor.B);
                if (!(label.Foreground is SolidColorBrush brush) || brush.Color != color)
                    label.Foreground = new SolidColorBrush(color);
            }
        }
    }
}
