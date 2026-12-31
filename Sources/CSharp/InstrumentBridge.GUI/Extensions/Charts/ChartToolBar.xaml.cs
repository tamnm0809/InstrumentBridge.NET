#nullable disable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace InstrumentBridge.Extensions
{
    public partial class ChartToolBar : UserControl
    {
        public event EventHandler ZoomOutClicked = null;
        public event EventHandler ZoomInClicked = null;
        public event EventHandler ZoomHeightClicked = null;
        public event EventHandler CaptureDeleteClicked = null;
        public event EventHandler CopyClicked = null;
        public event EventHandler<CaptureItem> CaptureClicked = null;
        public event EventHandler<ChartToolbarState> SelectionChanged = null;

        public double PlotWidth { get; set; }
        public double PlotHeight { get; set; }
        public ChartToolbarState LastToolbarState
        {
            get => _lastToolbarState;
            set
            {
                _lastToolbarState = value;
                SetCheckedToggle(value);
            }
        }
        public List<CaptureItem> CaptureModels { get; private set; } = new List<CaptureItem>();
        public CaptureItem CaptureSelected { get; set; } = null;

        private bool _isChanging;
        private ChartToolbarState _lastToolbarState;
        private readonly DispatcherTimer _copyBadgeTimer = new DispatcherTimer()
        {
            Interval = TimeSpan.FromMilliseconds(1500)
        };

        public ChartToolBar()
        {
            InitializeComponent();
            _copyBadgeTimer.Tick += (_, e) =>
            {
                _copyBadgeTimer.Stop();
                lbCopied.Visibility = Visibility.Collapsed;
            };
        }
        private void btZoomOut_Click(object sender, RoutedEventArgs e)
        {
            _lastToolbarState = ChartToolbarState.ZoomOut;
            ClearCheckBoxes();
            ZoomOutClicked?.Invoke(this, EventArgs.Empty);
        }
        private void btZoomIn_Click(object sender, RoutedEventArgs e)
        {
            _lastToolbarState = ChartToolbarState.ZoomIn;
            ClearCheckBoxes();
            ZoomInClicked?.Invoke(this, EventArgs.Empty);
        }
        private void btZoomHeight_Click(object sender, RoutedEventArgs e)
        {
            _lastToolbarState = ChartToolbarState.ZoomHeight;
            ClearCheckBoxes();
            ZoomHeightClicked?.Invoke(this, EventArgs.Empty);
        }
        private void btCapture_Click(object sender, RoutedEventArgs e)
        {
            ClearCheckBoxes();
            if (CaptureModels.Count > 1)
            {
                var dialog = new FormCaptureSelect(CaptureModels, CaptureSelected)
                {
                    Owner = Window.GetWindow(this)
                };
                if (dialog.ShowDialog() == true && dialog.SelectedCapture != null)
                {
                    CaptureSelected = dialog.SelectedCapture;
                    CaptureClicked?.Invoke(this, dialog.SelectedCapture);
                }
            }
            else if (CaptureModels.FirstOrDefault() is CaptureItem item)
            {
                CaptureSelected = item;
                CaptureClicked?.Invoke(this, item);
            }
        }
        private void btRemoveCapture_Click(object sender, RoutedEventArgs e)
        {
            ClearCheckBoxes();
            CaptureDeleteClicked?.Invoke(this, EventArgs.Empty);
        }
        private void btCopy_Click(object sender, RoutedEventArgs e)
        {
            ClearCheckBoxes();
            CopyClicked?.Invoke(this, EventArgs.Empty);
        }

        private void ckZoomFree_Checked(object sender, RoutedEventArgs e)
        {
            OnToggleChanged(ckZoomFree, ChartToolbarState.SelectionZoomFree);
        }
        private void ckZoomIn_Checked(object sender, RoutedEventArgs e)
        {
            OnToggleChanged(ckZoomIn, ChartToolbarState.SelectionZoomIn);
        }
        private void ckZoomOut_Checked(object sender, RoutedEventArgs e)
        {
            OnToggleChanged(ckZoomOut, ChartToolbarState.SelectionZoomOut);
        }
        private void ckZoomMove_Checked(object sender, RoutedEventArgs e)
        {
            OnToggleChanged(ckZoomMove, ChartToolbarState.SelectionPanning);
        }
        private void ckZoomFree_Unchecked(object sender, RoutedEventArgs e)
        {
            OnToggleUnchecked(ckZoomFree);
        }
        private void ckZoomIn_Unchecked(object sender, RoutedEventArgs e)
        {
            OnToggleUnchecked(ckZoomIn);
        }
        private void ckZoomOut_Unchecked(object sender, RoutedEventArgs e)
        {
            OnToggleUnchecked(ckZoomOut);
        }
        private void ckZoomMove_Unchecked(object sender, RoutedEventArgs e)
        {
            OnToggleUnchecked(ckZoomMove);
        }

        private void OnToggleChanged(ToggleButton source, ChartToolbarState state)
        {
            if (_isChanging)
                return;

            _lastToolbarState = state;
            ClearCheckBoxes(source);
            SelectionChanged?.Invoke(this, state);
        }
        private void OnToggleUnchecked(ToggleButton source)
        {
            if (_isChanging)
                return;

            _lastToolbarState = ChartToolbarState.None;
            ClearCheckBoxes(source);
            SelectionChanged?.Invoke(this, ChartToolbarState.None);
        }
        private void ClearCheckBoxes(ToggleButton ignore = null)
        {
            _isChanging = true;
            var controls = new[] { ckZoomFree, ckZoomIn, ckZoomOut, ckZoomMove };
            foreach (var button in controls)
            {
                if (button != ignore)
                    button.IsChecked = false;
            }

            _isChanging = false;
        }
        private void SetCheckedToggle(ChartToolbarState state)
        {
            _isChanging = true;
            ckZoomFree.IsChecked = false;
            ckZoomIn.IsChecked = false;
            ckZoomOut.IsChecked = false;
            ckZoomMove.IsChecked = false;
            switch (state)
            {
                case ChartToolbarState.SelectionZoomFree:
                    ckZoomFree.IsChecked = true;
                    break;

                case ChartToolbarState.SelectionZoomIn:
                    ckZoomIn.IsChecked = true;
                    break;

                case ChartToolbarState.SelectionZoomOut:
                    ckZoomOut.IsChecked = true;
                    break;

                case ChartToolbarState.SelectionPanning:
                    ckZoomMove.IsChecked = true;
                    break;
            }
            _isChanging = false;
        }
        public void ShowCopiedBadge()
        {
            lbCopied.Visibility = Visibility.Visible;
            _copyBadgeTimer.Stop();
            _copyBadgeTimer.Start();
        }
        public void UpdateCaptureModels(string serialNumber, ScottPlot.Color color)
        {
            if (CaptureModels.All(m => m.SerialNumber != serialNumber))
            {
                CaptureModels.Add(new CaptureItem
                {
                    SerialNumber = serialNumber,
                    CurrentColor = color
                });
            }

            if (CaptureSelected == null)
            {
                CaptureSelected = CaptureModels.FirstOrDefault();
            }
        }
        public void RemoveCaptureModel(string serialNumber)
        {
            CaptureModels.RemoveAll(m => m.SerialNumber == serialNumber);

            if (CaptureSelected != null && CaptureSelected.SerialNumber == serialNumber)
            {
                CaptureSelected = CaptureModels.FirstOrDefault();
            }
        }
    }
}
