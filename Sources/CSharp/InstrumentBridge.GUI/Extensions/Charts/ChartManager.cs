#nullable disable

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace InstrumentBridge.Extensions
{
    public class ChartManager
    {
        #region PUBLIC VARIABLES   
        public List<UISerie> Series
        {
            get => _lstSeries;
        }
        public List<UISerie> Captures
        {
            get => _lstCaptures;
        }

        public int ActivePlotIndex
        {
            get => _activePlotIdx;
            set => _activePlotIdx = value;
        }
        public int ActivePlotAutoScaleIndex
        {
            get => _autoScalePlotIdx;
            set => _autoScalePlotIdx = value;
        }
        public ScottPlot.Plot Plot
        {
            get => _nFPlot != null ? _nFPlot.Plot : null;
        }
        public List<ScottPlot.Plot> Plots
        {
            get => ScottPlot.IMultiplotExtensions.GetPlots(_nFPlot.Multiplot).ToList();
        }

        public ScottPlot.Range XVisibleRange
        {
            get => _xVisibleRange;
            set
            {
                _xVisibleRange = value;
                _hasXVisibleRange = true;

                foreach (var s in _lstSeries.Where(s => s.PlotIndex == _activePlotIdx && !s.IsSecondaryAxes))
                    s.ApplyVisibleRange(_xVisibleRange.Min, _xVisibleRange.Max);

                foreach (var s in _lstCaptures.Where(s => s.PlotIndex == _activePlotIdx))
                    s.ApplyVisibleRange(_xVisibleRange.Min, _xVisibleRange.Max);

                OnZoomIn(null, EventArgs.Empty);
                Refresh();
            }
        }
        public ScottPlot.Range DefaultLimitBottom
        {
            get => _defaultLimitBottom;
            set => _defaultLimitBottom = value;
        }
        public ScottPlot.Range DefaultLimitLeft
        {
            get => _defaultLimitLeft;
            set => _defaultLimitLeft = value;
        }
        public ScottPlot.Range DefaultLimitTop
        {
            get => _defaultLimitTop;
            set => _defaultLimitTop = value;
        }
        public ScottPlot.Range DefaultLimitRight
        {
            get => _defaultLimitRight;
            set => _defaultLimitRight = value;
        }

        public ScottPlot.IAxis LeftAxis
        {
            get => _nFPlot.Plot.Axes.Left;
        }
        public ScottPlot.IAxis BottomAxis
        {
            get => _nFPlot.Plot.Axes.Bottom;
        }
        public ScottPlot.IAxis TopAxis
        {
            get => _nFPlot.Plot.Axes.Top;
        }
        public ScottPlot.IAxis RightAxis
        {
            get => _nFPlot.Plot.Axes.Right;
        }

        public ScottPlot.Plottables.VerticalLine Annotation
        {
            get => _anno;
        }
        public ScottPlot.Coordinates DragStartCoord
        {
            get => _dragStartCoord;
        }
        public ContextMenu ContextMenu
        {
            get
            {
                if (_nFPlot == null)
                    return new ContextMenu();

                return _nFPlot.ContextMenu;
            }
            set
            {
                if (_nFPlot != null)
                    _nFPlot.ContextMenu = value;
            }
        }
        #endregion

        #region PUBLIC METHODS
        public void Register(ScottPlot.WPF.WpfPlot plot, ChartToolBar toolbar = null, ChartFooter footer = null)
        {
            _nFPlot = plot;
            _toolbar = toolbar;
            _footer = footer;

            // Initializes
            InitChart();
            InitEvents();
            InitAnno();
            UpdatePlotSize();
        }
        public void RegisterLayout(ScottPlot.WPF.WpfPlot plot, List<PlotLayoutItem> layouts, ChartToolBar toolbar = null, ChartFooter footer = null)
        {
            _nFPlot = plot;
            _toolbar = toolbar;
            _footer = footer;

            InitChart();
            InitEvents();

            // Create multiPlot
            var multiPlot = new ScottPlot.Multiplot();
            ScottPlot.IMultiplotExtensions.AddPlots(multiPlot, layouts.Count);

            // Create layout
            var grid = new ScottPlot.MultiplotLayouts.CustomGrid();
            foreach (var item in layouts)
                grid.Set(ScottPlot.IMultiplotExtensions.GetPlot(multiPlot, item.PlotIndex), item.Cell);

            // Apply layout
            multiPlot.Layout = grid;
            _nFPlot.Multiplot = multiPlot;

            InitAnno();
            UpdatePlotSize();
            Refresh();
        }
        public void Refresh()
        {
            _nFPlot?.Refresh();
        }

        public void AddSignalSeries(string serialNumber, string legend = "", Dictionary<string, double[]> axisData = null)
        {
            if (!IsValidPlot())
                return;

            axisData = axisData ?? new Dictionary<string, double[]>();

            var color = GetSeriesColor();
            var s = new UISerie(serialNumber, ToListDict(axisData));
            if (s != null)
            {
                // Create signalXY
                var signal = _nFPlot.Plot.Add.SignalXY(s.XData, s.YData, color);
                if (signal == null)
                    return;

                signal.LegendText = !string.IsNullOrWhiteSpace(legend) ? legend : serialNumber;

                // Set to UISerie
                s.Plottable = signal;

                // Add to list
                _lstSeries.Add(s);
                _nFPlot.Plot.ShowLegend();
                _nFPlot.Plot.MoveToFront(_anno);

                // Add model to footer
                if (_footer != null)
                    _footer.UpdateModel(serialNumber, axisData);

                // Add model to toolbar (captures)
                if (_toolbar != null && !string.IsNullOrWhiteSpace(serialNumber))
                    _toolbar.UpdateCaptureModels(serialNumber, color);

                Refresh();
            }
        }
        public void AddSignalSeries(string serialNumber, double[] x, double[] y, string legend = "", Dictionary<string, double[]> axisData = null)
        {
            if (!IsValidPlot())
                return;

            axisData = axisData ?? new Dictionary<string, double[]>();

            var color = GetSeriesColor();
            var s = new UISerie(serialNumber, ToListDict(axisData));
            if (s != null)
            {
                // Set data to UISerie
                s.XData = x.ToList();
                s.YData = y.ToList();

                // Create signalXY
                var signal = _nFPlot.Plot.Add.SignalXY(s.XData, s.YData, color);
                if (signal == null)
                    return;

                signal.LegendText = !string.IsNullOrWhiteSpace(legend) ? legend : serialNumber;

                // Set to UISerie
                s.Plottable = signal;

                // Add to list
                _lstSeries.Add(s);
                _nFPlot.Plot.ShowLegend();
                _nFPlot.Plot.MoveToFront(_anno);

                // Add model to footer
                if (_footer != null)
                    _footer.UpdateModel(serialNumber, axisData);

                // Add model to toolbar (captures)
                if (_toolbar != null && !string.IsNullOrWhiteSpace(serialNumber))
                    _toolbar.UpdateCaptureModels(serialNumber, color);

                Refresh();
            }
        }
        public void AddScatterSeries(string serialNumber, string legend = "", Dictionary<string, double[]> axisData = null)
        {
            if (!IsValidPlot())
                return;

            axisData = axisData ?? new Dictionary<string, double[]>();

            var color = GetSeriesColor();
            var s = new UISerie(serialNumber, ToListDict(axisData));
            if (s != null)
            {
                // Create scatter
                var scatter = _nFPlot.Plot.Add.ScatterPoints(s.XData, s.YData, color);
                if (scatter == null)
                    return;

                scatter.MarkerSize = 7;
                scatter.MarkerShape = ScottPlot.MarkerShape.FilledCircle;
                scatter.LegendText = !string.IsNullOrWhiteSpace(legend) ? legend : serialNumber;

                // Set to UISerie
                s.Plottable = scatter;

                // Add to list
                _lstSeries.Add(s);
                _nFPlot.Plot.ShowLegend();
                _nFPlot.Plot.MoveToFront(s.Plottable);
                _nFPlot.Plot.MoveToFront(_anno);

                // Add model to footer
                if (_footer != null)
                    _footer.UpdateModel(serialNumber, axisData);

                Refresh();
            }
        }
        public void AddScatterSeries(string serialNumber, int[] indices, double[] y, string legend = "", Dictionary<string, double[]> axisData = null)
        {
            if (!IsValidPlot())
                return;

            axisData = axisData ?? new Dictionary<string, double[]>();

            var color = GetSeriesColor();
            var s = new UISerie(serialNumber, ToListDict(axisData));
            if (s != null)
            {
                var xData = new List<double>();
                var currentKey = _footer != null ? _footer.CurrentAxisKey : UISerie.PixelAxisKey;
                if (currentKey != UISerie.PixelAxisKey && axisData.TryGetValue(currentKey, out var arr))
                    xData = indices.Select(i => (i >= 0 && i < arr.Length) ? arr[i] : double.NaN).ToList();
                else
                    xData = indices.Select(i => (double)i).ToList();

                // Set data to UISerie
                s.PeakIndices = indices.ToList();
                s.XData = xData;
                s.YData = y.ToList();

                // Create scatter
                var scatter = _nFPlot.Plot.Add.ScatterPoints(s.XData, s.YData, color);
                if (scatter == null)
                    return;

                scatter.MarkerSize = 7;
                scatter.MarkerShape = ScottPlot.MarkerShape.FilledCircle;
                scatter.LegendText = !string.IsNullOrWhiteSpace(legend) ? legend : serialNumber;

                // Set to UISerie
                s.Plottable = scatter;

                // Add to list
                _lstSeries.Add(s);
                _nFPlot.Plot.ShowLegend();
                _nFPlot.Plot.MoveToFront(_anno);

                Refresh();
            }
        }

        public void AddSignalSeries(int idxPlot, string serialNumber, string legend = "", Dictionary<string, double[]> axisData = null)
        {
            if (!IsValidPlot() || !IsMultiplot || (idxPlot >= ScottPlot.IMultiplotExtensions.Count(_nFPlot.Multiplot)))
                return;

            axisData = axisData ?? new Dictionary<string, double[]>();

            var plot = ScottPlot.IMultiplotExtensions.GetPlot(_nFPlot.Multiplot, idxPlot);
            if (plot == null)
                return;

            var color = GetSeriesColor();
            var s = new UISerie(serialNumber, ToListDict(axisData), idxPlot);
            if (s != null)
            {
                // Create signalXY
                var signal = plot.Add.SignalXY(s.XData, s.YData, color);
                if (signal == null)
                    return;

                signal.LegendText = !string.IsNullOrWhiteSpace(legend) ? legend : serialNumber;

                // Set to UISerie
                s.Plottable = signal;

                // Add to list
                _lstSeries.Add(s);
                plot.ShowLegend();
                plot.MoveToFront(s.Plottable);

                // Only move annotation to front if it belongs to this subplot
                if (_annoPlot == plot && _anno != null)
                    plot.MoveToFront(_anno);

                // Add model to toolbar (captures)
                if (_toolbar != null && !string.IsNullOrWhiteSpace(serialNumber))
                    _toolbar.UpdateCaptureModels(serialNumber, color);

                // Add model to footer
                if (_footer != null)
                    _footer.UpdateModel(serialNumber, axisData);

                Refresh();
            }
        }
        public void AddScatterSeries(int idxPlot, string serialNumber, string legend = "", Dictionary<string, double[]> axisData = null)
        {
            if (!IsValidPlot() || !IsMultiplot || (idxPlot >= ScottPlot.IMultiplotExtensions.Count(_nFPlot.Multiplot)))
                return;

            axisData = axisData ?? new Dictionary<string, double[]>();

            var plot = ScottPlot.IMultiplotExtensions.GetPlot(_nFPlot.Multiplot, idxPlot);
            if (plot == null)
                return;

            var color = GetSeriesColor();
            var s = new UISerie(serialNumber, ToListDict(axisData), idxPlot);
            if (s != null)
            {
                // Create scatter
                var scatter = plot.Add.ScatterPoints(s.XData, s.YData, color);
                if (scatter == null)
                    return;

                scatter.MarkerSize = 7;
                scatter.LineWidth = 1;
                scatter.MarkerShape = ScottPlot.MarkerShape.FilledCircle;
                scatter.LegendText = !string.IsNullOrWhiteSpace(legend) ? legend : serialNumber;

                // Set to UISerie
                s.Plottable = scatter;

                // Add to list
                _lstSeries.Add(s);
                plot.ShowLegend();
                plot.MoveToFront(s.Plottable);

                // Only move annotation to front if it belongs to this subplot
                if (_annoPlot == plot && _anno != null)
                    plot.MoveToFront(_anno);

                Refresh();
            }
        }

        public void UpdateSeries(int idxSeries, double[] x, double[] y)
        {
            if (!IsValidPlot() || idxSeries >= _lstSeries.Count)
                return;

            if (x == null || y == null ||
                x.Length != y.Length)
                return;

            // Get series and update data
            var s = _lstSeries[idxSeries];
            s.UpdateSeries(x, y);

            // Series on the secondary axes only scales its own axes
            if (s.IsSecondaryAxes)
            {
                FitSecondaryAxes(s);
                Refresh();
                return;
            }

            // Apply visible range
            if (_hasXVisibleRange && s.PlotIndex == _activePlotIdx)
                s.ApplyVisibleRange(_xVisibleRange.Min, _xVisibleRange.Max);

            // Update annotation if the updated series is primary series
            if (_anno != null && _anno.IsVisible)
                UpdateAnnotation();

            // If not bound, bind and zoom to fit — target the plot that owns this series
            if (!s.IsBound && s.PlotIndex == _activePlotIdx)
            {
                s.IsBound = true;
                var owningPlot = GetPlotOwning(s.Plottable);
                if (owningPlot != null)
                    _activePlot = owningPlot;
                OnZoomIn(null, EventArgs.Empty);
            }

            // Auto scale just for plot 1
            if (s.Plottable.IsVisible && s.PlotIndex == _autoScalePlotIdx)
                AutoScale();

            Refresh();
        }
        public void UpdateSeriesWithAutoScale(int idxSeries, double[] x, double[] y)
        {
            if (!IsValidPlot() || idxSeries >= _lstSeries.Count)
                return;

            if (x == null || y == null ||
                x.Length != y.Length)
                return;

            // Get series and update data
            var s = _lstSeries[idxSeries];
            s.UpdateSeries(x, y);

            // Update annotation if the updated series is primary series
            if (_anno != null && _anno.IsVisible)
                UpdateAnnotation();

            if (s.Plottable.IsVisible)
                AutoScale();

            Refresh();
        }
        public void UpdateSeries(int idxSeries, double[] y)
        {
            if (!IsValidPlot() || idxSeries >= _lstSeries.Count)
                return;

            if (_footer == null)
                return;

            // Get series and update data
            var s = _lstSeries[idxSeries];

            var model = _footer.Models.FirstOrDefault(m => m.SerialNumber == s.SerialNumber);
            if (model == null)
                return;

            var xData = model.GetCurrentSource(_footer.CurrentAxisKey);
            if (xData == null || y == null ||
                xData.Length != y.Length)
                return;

            s.UpdateSeries(xData, y);

            // Apply visible range 
            if (_hasXVisibleRange && s.PlotIndex == _activePlotIdx)
                s.ApplyVisibleRange(_xVisibleRange.Min, _xVisibleRange.Max);

            // Update annotation if the updated series is primary series
            if (_anno != null && _anno.IsVisible)
                UpdateAnnotation();

            // If not bound, bind and zoom to fit — target the plot that owns this series
            if (!s.IsBound)
            {
                s.IsBound = true;
                var owningPlot = GetPlotOwning(s.Plottable);
                if (owningPlot != null)
                    _activePlot = owningPlot;
                OnZoomIn(null, EventArgs.Empty);
            }

            // Auto scale just for plot 1
            if (s.PlotIndex == _autoScalePlotIdx)
                AutoScale();

            Refresh();
        }
        public void UpdateSeries(int idxSeries, int[] peakIndices, double[] x, double[] y)
        {
            if (!IsValidPlot() || idxSeries >= _lstSeries.Count)
                return;

            if (x == null || y == null || x.Length != y.Length)
                return;

            // Get series and update data
            var s = _lstSeries[idxSeries];
            s.PeakIndices = peakIndices.ToList();
            s.UpdateSeries(x, y);

            // Apply visible range 
            if (_hasXVisibleRange && s.PlotIndex == _activePlotIdx)
                s.ApplyVisibleRange(_xVisibleRange.Min, _xVisibleRange.Max);

            // Update annotation if the updated series is primary series
            if (_anno != null && _anno.IsVisible)
                UpdateAnnotation();

            // If not bound, bind and zoom to fit — target the plot that owns this series
            if (!s.IsBound)
            {
                s.IsBound = true;
                var owningPlot = GetPlotOwning(s.Plottable);
                if (owningPlot != null)
                    _activePlot = owningPlot;
                OnZoomIn(null, EventArgs.Empty);
            }

            // Auto scale just for plot 1
            if (s.PlotIndex == _autoScalePlotIdx)
                AutoScale();

            Refresh();
        }

        public void SetVisibleSeriesAt(int idxSer, bool isVisible)
        {
            if (!IsValidPlot() || idxSer >= _lstSeries.Count)
                return;

            var s = _lstSeries[idxSer];
            if (s.Plottable != null)
            {
                // Check if visibility is already set
                if (s.Plottable.IsVisible == isVisible)
                    return;

                // Clear data if series hidden
                if (!isVisible)
                    s.ClearSeries();

                // Set visibility
                s.Plottable.IsVisible = isVisible;
                s.IsBound = false;

                if (s.IsSecondaryAxes)
                    ShowSecondaryAxes(s);
            }

            Refresh();
        }
        public void SetSecondaryAxes(int idxSeries)
        {
            if (!IsValidPlot() || idxSeries >= _lstSeries.Count)
                return;

            var s = _lstSeries[idxSeries];
            var plot = GetPlotOwning(s.Plottable);
            if (plot == null)
                return;

            // Draw the series on the top and right axes
            s.Plottable.Axes.XAxis = plot.Axes.Top;
            s.Plottable.Axes.YAxis = plot.Axes.Right;
            s.IsSecondaryAxes = true;
            ShowSecondaryAxes(s);

            // Series on the secondary axes can not be captured
            if (_toolbar != null)
                _toolbar.RemoveCaptureModel(s.SerialNumber);

            Refresh();
        }
        public void SetVisibleSeries(bool isVisible)
        {
            for (int i = 0; i < _lstSeries.Count; i++)
                SetVisibleSeriesAt(i, isVisible);

            Refresh();
        }

        public void RemoveSeriesAt(int idxSeries)
        {
            if (!IsValidPlot() || idxSeries >= _lstSeries.Count)
                return;

            var series = _lstSeries[idxSeries];
            if (series.Plottable != null)
                GetPlotOwning(series.Plottable)?.Remove(series.Plottable);

            _lstSeries.RemoveAt(idxSeries);
            Refresh();
        }
        public void ClearDataSerieAt(int idxSeries)
        {
            if (!IsValidPlot() || idxSeries >= _lstSeries.Count)
                return;

            // Clear data in series but keep the plottable to avoid issue when update data later
            var s = _lstSeries[idxSeries];
            s.ClearSeries();

            // Update annotation when clear data
            if (_anno != null && _anno.IsVisible)
                UpdateAnnotation();

            Refresh();
        }
        public void ClearSeries()
        {
            foreach (var d in _lstSeries)
            {
                if (d.Plottable != null)
                    GetPlotOwning(d.Plottable).Remove(d.Plottable);
            }

            _lstSeries.Clear();
            Refresh();
        }
        public void ClearCaprures()
        {
            foreach (var d in _lstCaptures)
            {
                if (d.Plottable != null)
                    GetPlotOwning(d.Plottable).Remove(d.Plottable);
            }

            _lstCaptures.Clear();
            Refresh();
        }

        public void DisableAnnotation()
        {
            if (_anno != null && _annoPlot != null)
                _annoPlot.Remove(_anno);

            if (_dragRect != null && _annoPlot != null)
                _annoPlot.Remove(_dragRect);

            _anno = null;
            _dragRect = null;
            _annoPlot = null;
            _idxAnno = -1;

            Refresh();
        }
        public int GetNearestIndex(double[] xs, double x)
        {
            return FindNearestIndex(xs, x);
        }
        public void ClearXVisibleRange()
        {
            if (!_hasXVisibleRange)
                return;

            _hasXVisibleRange = false;

            foreach (var s in _lstSeries)
                s.ClearVisibleRange();
            foreach (var s in _lstCaptures)
                s.ClearVisibleRange();

            OnZoomIn(null, EventArgs.Empty);
            Refresh();
        }

        public void CloseFooter()
        {
            if (!IsValidPlot() || _footer == null)
                return;

            _footer.Visibility = Visibility.Collapsed;
            OnFooterClosed(null, EventArgs.Empty);
        }

        public void ApplyTheme(ScottPlot.WPF.WpfPlot plot, ScottPlot.Color bgColor, ScottPlot.Color axesColor, ScottPlot.Color gridColor)
        {
            plot.Plot.FigureBackground.Color = bgColor;
            plot.Plot.DataBackground.Color = bgColor;
            plot.Plot.Grid.MajorLineColor = gridColor;
            plot.Plot.Axes.Color(axesColor);
            plot.Refresh();
        }
        #endregion

        #region PRIVATE AVARIBLES 

        private readonly string FontName = "Segoe UI";
        private readonly float FontSize = 12;
        private readonly double ZoomFactor = 0.7;
        private readonly int ThresholdDrag = 8;
        private readonly System.Windows.Input.Cursor _zoomCursorFree = CursorHelper.CreateCursorFromGlyph("\uE71E", 30, 10, 10);
        private readonly System.Windows.Input.Cursor _zoomCursorIn = CursorHelper.CreateCursorFromGlyph("\uE8A3", 30, 10, 10);
        private readonly System.Windows.Input.Cursor _zoomCursorOut = CursorHelper.CreateCursorFromGlyph("\uE71F", 30, 10, 10);
        private readonly System.Windows.Input.Cursor _zoomCursorHand = CursorHelper.CreateCursorFromGlyph("\uE815", 30, 10, 10);
        private readonly List<ScottPlot.Color> ColorSeries = new List<ScottPlot.Color>
        {
            ScottPlot.Color.FromHex("#268FDD"), // blue
            ScottPlot.Color.FromHex("#34A853"), // green
            ScottPlot.Color.FromHex("#FB8C00"), // orange
            ScottPlot.Color.FromHex("#D164FF"), // purple
            ScottPlot.Color.FromHex("#E53935"), // red
            ScottPlot.Color.FromHex("#00897B"), // teal
            ScottPlot.Color.FromHex("#6D4C41"), // brown
            ScottPlot.Color.FromHex("#546E7A"), // blue grey
            ScottPlot.Color.FromHex("#D81B60"), // pink
            ScottPlot.Color.FromHex("#CF6EFF"), // indigo
        };
        private readonly List<ScottPlot.Color> ColorCaptures = new List<ScottPlot.Color>
        {
            ScottPlot.Color.FromHex("#80CBC4"), // teal pastel
            ScottPlot.Color.FromHex("#BCAAA4"), // brown pastel
            ScottPlot.Color.FromHex("#B0BEC5"), // blue grey pastel
            ScottPlot.Color.FromHex("#F48FB1"), // pink pastel
            ScottPlot.Color.FromHex("#B39DDB"), // indigo pastel
            ScottPlot.Color.FromHex("#A8C8F0"), // blue pastel 
            ScottPlot.Color.FromHex("#A8D8B8"), // green pastel
            ScottPlot.Color.FromHex("#FFCC80"), // orange pastel
            ScottPlot.Color.FromHex("#CE93D8"), // purple pastel 
            ScottPlot.Color.FromHex("#C585FF"), // red pastel
        };

        private ScottPlot.WPF.WpfPlot _nFPlot = default;
        private ChartToolBar _toolbar = default;
        private ChartFooter _footer = default;

        //private double _lastDataMin = double.MaxValue;
        //private double _lastDataMax = double.MinValue;
        private int _activePlotIdx = 0;
        private int _autoScalePlotIdx = 1;
        private ScottPlot.Plot _activePlot = default;
        private ScottPlot.Plot _annoPlot = default;

        private ScottPlot.Plottables.VerticalLine _anno = default;
        private int _idxAnno = -1;

        private bool _isDragging = false;
        private ScottPlot.Coordinates _dragStartPixel;
        private ScottPlot.Coordinates _dragStartCoord;
        private ScottPlot.Plottables.Rectangle _dragRect = null;

        private List<UISerie> _lstSeries = new List<UISerie>();
        private List<UISerie> _lstCaptures = new List<UISerie>();
        private List<ScottPlot.Color> _usedSeriesColors = new List<ScottPlot.Color>();
        private List<ScottPlot.Color> _usedCaptureColors = new List<ScottPlot.Color>();

        private bool _hasXVisibleRange = false;
        private ScottPlot.Range _xVisibleRange = new ScottPlot.Range(0, 1);
        private ScottPlot.Range _defaultLimitLeft = new ScottPlot.Range(-500, 65000);
        private ScottPlot.Range _defaultLimitBottom = new ScottPlot.Range(0, 1000);
        private ScottPlot.Range _defaultLimitRight = new ScottPlot.Range(0, 65000);
        private ScottPlot.Range _defaultLimitTop = new ScottPlot.Range(0, 1000);
        #endregion

        #region INITIALIZED
        private void InitChart()
        {
            if (_nFPlot == null)
                return;

            // Title
            _nFPlot.Plot.Title(false);
            _nFPlot.Plot.Font.Set(FontName);
            _nFPlot.Plot.Axes.Title.Label.Text = "Chart Spectrum";
            _nFPlot.Plot.Axes.Title.Label.FontSize = FontSize + 3;
            _nFPlot.Plot.Axes.Title.Label.Bold = true;

            // Color 
            _nFPlot.Plot.FigureBackground.Color = ScottPlot.Colors.White;
            _nFPlot.Plot.DataBackground.Color = ScottPlot.Colors.White;

            // Axis 
            var axises = new List<ScottPlot.IAxis> {
                _nFPlot.Plot.Axes.Top,
                _nFPlot.Plot.Axes.Right,
                _nFPlot.Plot.Axes.Bottom,
                _nFPlot.Plot.Axes.Left
            };
            foreach (var axis in axises)
            {
                axis.Label.FontName = FontName;
                axis.Label.FontSize = FontSize;
                axis.FrameLineStyle.Color = ScottPlot.Color.FromColor(Color.LightSlateGray);
            }
            _nFPlot.Plot.Axes.Top.Label.Text = "";
            //_wpfPlot?.Plot.Axes.Top.Min = _defaultLimitTop.Min;
            //_wpfPlot?.Plot.Axes.Top.Max = _defaultLimitTop.Max;
            //_wpfPlot?.Plot.Axes.Top.IsVisible = false;

            _nFPlot.Plot.Axes.Right.Label.Text = "";
            //_wpfPlot?.Plot.Axes.Right.Min = _defaultLimitRight.Min;
            //_wpfPlot?.Plot.Axes.Right.Max = _defaultLimitRight.Max;
            //_wpfPlot?.Plot.Axes.Right.IsVisible = false;

            _nFPlot.Plot.Axes.Bottom.Label.Text = "Wavelength (nm)";
            _nFPlot.Plot.Axes.Bottom.Min = _defaultLimitBottom.Min;
            _nFPlot.Plot.Axes.Bottom.Max = 2000;
            _defaultLimitLeft = new ScottPlot.Range(-500, 65535);

            _nFPlot.Plot.Axes.Left.Label.Text = "Intensity (count)";
            _nFPlot.Plot.Axes.Left.Min = _defaultLimitLeft.Min;
            _nFPlot.Plot.Axes.Left.Max = _defaultLimitLeft.Max;

            // Interactions
            _nFPlot.UserInputProcessor.UserActionResponses.Clear();
            _nFPlot.UserInputProcessor.UserActionResponses.Add(new ScottPlot.Interactivity.UserActionResponses.MouseDragPan(ScottPlot.Interactivity.StandardMouseButtons.Left));
            _nFPlot.UserInputProcessor.DoubleLeftClickBenchmark(false);
            _nFPlot.UserInputProcessor.Disable();

            // Legend
            _nFPlot.Plot.Legend.Alignment = ScottPlot.Alignment.UpperRight;
            _nFPlot.Plot.Legend.Orientation = ScottPlot.Orientation.Horizontal;
            _nFPlot.Plot.Legend.FontName = FontName;
            _nFPlot.Plot.Legend.FontSize = FontSize;

            Refresh();
        }
        private void InitEvents()
        {
            if (_nFPlot == null)
                return;

            _nFPlot.MouseMove -= OnChartMouseMove;
            _nFPlot.MouseMove += OnChartMouseMove;
            _nFPlot.MouseDown -= OnChartMouseDown;
            _nFPlot.MouseDown += OnChartMouseDown;
            _nFPlot.MouseUp -= OnChartMouseUp;
            _nFPlot.MouseUp += OnChartMouseUp;

            if (_toolbar == null)
                return;

            _toolbar.ZoomOutClicked -= OnZoomOut;
            _toolbar.ZoomOutClicked += OnZoomOut;
            _toolbar.ZoomInClicked -= OnZoomIn;
            _toolbar.ZoomInClicked += OnZoomIn;
            _toolbar.ZoomHeightClicked -= OnZoomHeight;
            _toolbar.ZoomHeightClicked += OnZoomHeight;
            _toolbar.CaptureClicked -= OnCapture;
            _toolbar.CaptureClicked += OnCapture;
            _toolbar.CaptureDeleteClicked -= OnCaptureDelete;
            _toolbar.CaptureDeleteClicked += OnCaptureDelete;
            _toolbar.CopyClicked -= OnCopy;
            _toolbar.CopyClicked += OnCopy;
            _toolbar.SelectionChanged -= OnSelectionChanged;
            _toolbar.SelectionChanged += OnSelectionChanged;

            // Size changed if the plot is resized by user or by docking/undocking
            _nFPlot.SizeChanged -= OnChartSizeChanged;
            _nFPlot.SizeChanged += OnChartSizeChanged;

            if (_footer == null)
                return;

            _footer.CloseFooter -= OnFooterClosed;
            _footer.CloseFooter += OnFooterClosed;
            _footer.ChangeAxis -= OnFooterChangedAxis;
            _footer.ChangeAxis += OnFooterChangedAxis;
            _footer.ChangedByValue -= OnFooterChangedByValue;
            _footer.ChangedByValue += OnFooterChangedByValue;
            _footer.ChangedByIndex -= OnFooterChangedByIndex;
            _footer.ChangedByIndex += OnFooterChangedByIndex;
            _footer.ChangeModel -= OnFooterChangedModel;
            _footer.ChangeModel += OnFooterChangedModel;
        }
        private void InitAnno()
        {
            if (_nFPlot.Multiplot != null)
            {
                var subplot = ScottPlot.IMultiplotExtensions.GetPlot(_nFPlot.Multiplot, _activePlotIdx);
                _activePlot = subplot ?? _nFPlot.Plot;
            }
            else
            {
                _activePlot = _nFPlot.Plot;
            }

            EnsureAnnotationOnPlot(_activePlot);
        }
        #endregion

        #region EVENTS
        private void OnZoomOut(object sender, EventArgs e)
        {
            if (!IsValidPlot() || _lstSeries.Count <= 0)
                return;

            var plot = _activePlot ?? _nFPlot.Plot;

            // Get plot in form 
            var limits = plot.Axes.GetDataLimits();
            var padding = 20;
            var validSeries = _lstSeries.Where(s => !s.IsSecondaryAxes && s.XData != null && s.XData.Count > 0 && GetPlotOwning(s.Plottable) == plot).ToList();
            if (validSeries.Count > 0)
            {
                var minX = validSeries.Min(s => s.XData.Min());
                var maxX = validSeries.Max(s => s.XData.Max());
                plot.Axes.SetLimitsX(minX - padding, maxX + padding);
            }
            else
            {
                plot.Axes.SetLimitsX(_defaultLimitBottom.Min - padding, _defaultLimitBottom.Max + padding);
            }

            // Calculating and set limit for Y Axis
            var maxY = _defaultLimitLeft.Max;
            var minY = Math.Min(_defaultLimitLeft.Min, limits.YRange.Min);
            //minY = minY - Math.Abs((maxY - minY) * 0.4);

            plot.Axes.SetLimitsY(minY, maxY);

            // The right axis has no default range: fit it to its visible series
            var rightSeries = validSeries.Where(s => s.Plottable.IsVisible && s.YData.Count > 0 && s.Plottable.Axes.YAxis == plot.Axes.Right).ToList();
            if (rightSeries.Count > 0)
            {
                var minRight = rightSeries.Min(s => s.YData.Min());
                var maxRight = rightSeries.Max(s => s.YData.Max());
                var paddingRight = (maxRight - minRight) * 0.10;
                plot.Axes.SetLimitsY(minRight - paddingRight, maxRight + paddingRight, plot.Axes.Right);
            }

            Refresh();

            if (_toolbar != null)
                _toolbar.LastToolbarState = ChartToolbarState.None;
            ApplyInteractionMode();
        }
        private void OnZoomIn(object sender, EventArgs e)
        {
            if (!IsValidPlot() || _lstSeries.Count <= 0)
                return;

            // Get min & max of series in list
            var validSeries = _lstSeries.Where(s => s.Plottable.IsVisible && !s.IsSecondaryAxes &&
                                               GetPlotOwning(s.Plottable) == _activePlot &&
                                               s.XData != null && s.XData.Count > 0 &&
                                               s.YData != null && s.YData.Count > 0).ToList();
            if (validSeries.Count == 0)
            {
                if (_toolbar != null)
                    _toolbar.LastToolbarState = ChartToolbarState.None;

                ApplyInteractionMode();
                return;
            }

            double xMin, xMax;
            if (_hasXVisibleRange)
            {
                xMin = _xVisibleRange.Min;
                xMax = _xVisibleRange.Max;
            }
            else
            {
                xMin = validSeries.Min(s => s.XData.Min());
                xMax = validSeries.Max(s => s.XData.Max());
            }

            var paddingX = (xMax - xMin) * 0.05;
            _activePlot.Axes.SetLimitsX(xMin - paddingX, xMax + paddingX);

            // Each Y axis (left, right) scales on its own series
            foreach (var g in validSeries.GroupBy(s => s.Plottable.Axes.YAxis ?? _activePlot.Axes.Left))
            {
                var (minY, maxY) = GetYRangeInXWindow(g.ToList(), xMin, xMax);
                var paddingY = (maxY - minY) * 0.10;
                _activePlot.Axes.SetLimitsY(minY - paddingY, maxY + paddingY, g.Key);
            }

            Refresh();

            if (_toolbar != null)
                _toolbar.LastToolbarState = ChartToolbarState.None;

            ApplyInteractionMode();
        }
        private void OnZoomHeight(object sender, EventArgs e)
        {
            if (!IsValidPlot() || _lstSeries.Count == 0)
                return;

            var validSeries = _lstSeries.Where(s => !s.IsSecondaryAxes && GetPlotOwning(s.Plottable) == _activePlot && s.YData != null && s.YData.Count > 0).ToList();
            if (validSeries.Count == 0)
            {
                if (_toolbar != null)
                    _toolbar.LastToolbarState = ChartToolbarState.None;
                ApplyInteractionMode();
                return;
            }

            var currentLimits = _activePlot.Axes.GetLimits();
            _activePlot.Axes.SetLimitsX(currentLimits.Left, currentLimits.Right);

            // Each Y axis (left, right) scales on its own series
            foreach (var g in validSeries.GroupBy(s => s.Plottable.Axes.YAxis ?? _activePlot.Axes.Left))
            {
                var minY = g.Min(s => s.YData.Min());
                var maxY = g.Max(s => s.YData.Max());
                var paddingY = (maxY - minY) * 0.10;
                _activePlot.Axes.SetLimitsY(minY - paddingY, maxY + paddingY, g.Key);
            }

            Refresh();

            if (_toolbar != null)
                _toolbar.LastToolbarState = ChartToolbarState.None;
            ApplyInteractionMode();
        }
        private void OnCapture(object sender, CaptureItem ct)
        {
            if (!IsValidPlot() || _lstSeries.Count <= 0 || ct == null)
            {
                _toolbar.LastToolbarState = ChartToolbarState.None;
                ApplyInteractionMode();
                return;
            }

            var pSeries = _lstSeries.FirstOrDefault(s => s.SerialNumber == ct.SerialNumber && s.Plottable.IsVisible);
            if (pSeries == null ||
                pSeries.XData == null || pSeries.YData == null ||
                pSeries.XData.Count <= 0 || pSeries.YData.Count <= 0 ||
                !pSeries.IsBound || pSeries.IsSecondaryAxes || pSeries.Plottable is ScottPlot.Plottables.Scatter)
                return;

            // Capture must be added to the same subplot that owns the source series
            var targetPlot = GetPlotOwning(pSeries.Plottable) ?? _nFPlot.Plot;

            var color = GetCaptureColor();
            var c = new UISerie(pSeries.SerialNumber, pSeries.AxisData, pSeries.PlotIndex);
            c.LastUpdateTime = DateTime.Now;
            c.XData = pSeries.XData.ToList();
            c.YData = pSeries.YData.ToList();
            c.IsBound = true;
            c.Plottable = targetPlot.Add.SignalXY(c.XData, c.YData, color);
            c.Plottable.Axes.XAxis = targetPlot.Axes.Bottom;
            c.Plottable.Axes.YAxis = targetPlot.Axes.Left;
            c.LegendText = "";

            // Apply visible range
            if (_hasXVisibleRange && c.PlotIndex == _activePlotIdx)
                c.ApplyVisibleRange(_xVisibleRange.Min, _xVisibleRange.Max);

            var count = _lstCaptures.Count(x => x.SerialNumber.StartsWith(pSeries.SerialNumber));
            c.SerialNumber = $"{pSeries.SerialNumber}_Captures_{count + 1}";

            _lstCaptures.Add(c);
            targetPlot.MoveToTop(pSeries.Plottable);
            if (_annoPlot == targetPlot && _anno != null)
                targetPlot.MoveToTop(_anno);

            UpdateAnnotation();
            Refresh();
        }
        private void OnCaptureDelete(object sender, EventArgs e)
        {
            if (!IsValidPlot() || _lstCaptures.Count <= 0)
            {
                _toolbar.LastToolbarState = ChartToolbarState.None;
                ApplyInteractionMode();
                return;
            }

            if (_lstCaptures.Count == 1)
            {
                var c = _lstCaptures[0];

                // Remove from whichever plot actually owns the capture plottable
                if (c.Plottable != null)
                    GetPlotOwning(c.Plottable)?.Remove(c.Plottable);

                _lstCaptures.RemoveAt(0);
            }
            else
            {
                var f = new FormCaptures(_lstCaptures) { Owner = Window.GetWindow(_nFPlot) };
                {
                    if (f.ShowDialog() == true && f.CapturesSelected.Count > 0)
                    {
                        foreach (var d in f.CapturesSelected)
                        {
                            // Remove from whichever plot actually owns each capture plottable
                            if (d.Plottable != null)
                                GetPlotOwning(d.Plottable)?.Remove(d.Plottable);

                            _lstCaptures.Remove(d);
                        }
                    }
                }
            }

            UpdateAnnotation();
            Refresh();
        }
        private void OnCopy(object sender, EventArgs e)
        {
            try
            {
                if (!IsValidPlot() || _lstSeries.Count <= 0)
                {
                    _toolbar.LastToolbarState = ChartToolbarState.None;
                    ApplyInteractionMode();
                    return;
                }

                var sb = new StringBuilder();

                // Get max visible count in the list series and captures
                var maxCount = _lstSeries.Concat(_lstCaptures).Max(s => s.VisibleEnd - s.VisibleStart + 1);
                if (maxCount <= 0)
                    return;

                // Group captures by their primary series
                var groups = new Dictionary<string, List<UISerie>>();
                foreach (var s in _lstSeries)
                {
                    if (s.Plottable is ScottPlot.Plottables.Scatter)
                        continue;

                    var list = new List<UISerie>();
                    foreach (var c in _lstCaptures)
                    {
                        if (c.SerialNumber.StartsWith($"{s.SerialNumber}_Captures_"))
                            list.Add(c);
                    }
                    groups[s.SerialNumber] = list;
                }

                // Header: Wavelengths, X, Y, Capture_X, Capture_Y
                foreach (var s in _lstSeries)
                {
                    if (s.XData.Count <= 0 || s.YData.Count <= 0)
                        continue;

                    if (!groups.ContainsKey(s.SerialNumber))
                        continue;

                    // Series on the secondary axes has no wavelengths
                    if (!s.IsSecondaryAxes)
                        sb.Append("Wavelengths\t");

                    var name = !string.IsNullOrEmpty(s.SerialNumber) ? s.SerialNumber : s.LegendText;
                    var xName = s.IsSecondaryAxes ? s.Plottable.Axes.XAxis.Label.Text : "Wavelengths";
                    sb.Append($"{name}_{xName}\t{name}_Intensity\t");

                    var captures = groups[s.SerialNumber];
                    for (int i = 0; i < captures.Count; i++)
                    {
                        var c = captures[i];
                        sb.Append($"{c.SerialNumber}_X_{c.LastUpdateTime:HHmmssfff}");
                        sb.Append("\t");
                        sb.Append($"{c.SerialNumber}_Y_{c.LastUpdateTime:HHmmssfff}");
                        sb.Append("\t");
                    }
                }
                sb.AppendLine();

                // Only copy the points in the visible range of each serie
                string GetCell(UISerie s, List<double> data, int row)
                {
                    var idx = s.VisibleStart + row;
                    return idx <= s.VisibleEnd && idx < data.Count ? data[idx].ToString() : "";
                }

                // Data rows, skip Scatter series (not in groups dict)
                for (int row = 0; row < maxCount; row++)
                {
                    foreach (var s in _lstSeries)
                    {
                        if (s.XData.Count <= 0 || s.YData.Count <= 0)
                            continue;

                        if (!groups.ContainsKey(s.SerialNumber))
                            continue;

                        var wlList = s.AxisData.TryGetValue("wavelengths", out var wl) ? wl : new List<double>();
                        if (!s.IsSecondaryAxes)
                            sb.Append($"{GetCell(s, wlList, row)}\t");

                        sb.Append($"{GetCell(s, s.XData, row)}");
                        sb.Append("\t");
                        sb.Append($"{GetCell(s, s.YData, row)}");
                        sb.Append("\t");

                        // Captures
                        var captures = groups[s.SerialNumber];
                        foreach (var c in captures)
                        {
                            sb.Append($"{GetCell(c, c.XData, row)}");
                            sb.Append("\t");
                            sb.Append($"{GetCell(c, c.YData, row)}");
                            sb.Append("\t");
                        }
                    }
                    sb.AppendLine();
                }

                // Show copied badge
                _toolbar.ShowCopiedBadge();

                // Copy to clipboard
                Clipboard.SetText(sb.ToString());
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        private void OnSelectionChanged(object sender, ChartToolbarState newState)
        {
            _toolbar.LastToolbarState = newState;
            ApplyInteractionMode(newState);
        }

        private void OnChartMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging || _dragRect == null)
                return;

            var position = e.GetPosition(_nFPlot);
            var activePlot = GetActivePlot((float)position.X, (float)position.Y);
            if (activePlot == null)
                return;

            var currentCoord = activePlot.GetCoordinates((float)position.X, (float)position.Y);
            _dragRect.CoordinateRect = new ScottPlot.CoordinateRect(
                Math.Min(_dragStartCoord.X, currentCoord.X),  // xMin
                Math.Max(_dragStartCoord.X, currentCoord.X),  // xMax
                Math.Min(_dragStartCoord.Y, currentCoord.Y),  // yMin
                Math.Max(_dragStartCoord.Y, currentCoord.Y));

            Refresh();
        }
        private void OnChartMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || _toolbar.LastToolbarState != ChartToolbarState.SelectionZoomFree)
                return;

            var position = e.GetPosition(_nFPlot);
            var activePlot = GetActivePlot((float)position.X, (float)position.Y);
            if (activePlot == null)
                return;

            _activePlot = activePlot;
            EnsureAnnotationOnPlot(activePlot);

            _dragStartPixel = new ScottPlot.Coordinates(position.X, position.Y);
            _dragStartCoord = activePlot.GetCoordinates((float)position.X, (float)position.Y);

            _isDragging = true;
            _nFPlot.CaptureMouse();

            if (_dragRect != null)
                _dragRect.IsVisible = true;
        }
        private void OnChartMouseUp(object sender, MouseButtonEventArgs e)
        {
            var position = e.GetPosition(_nFPlot);
            var activePlot = GetActivePlot((float)position.X, (float)position.Y);
            if (activePlot == null)
                return;

            if (!IsValidPlot() || _lstSeries.Count <= 0)
            {
                if (_isDragging)
                {
                    _isDragging = false;
                    _nFPlot.ReleaseMouseCapture();

                    if (_dragRect != null)
                        _dragRect.IsVisible = false;

                    var endPixel = new System.Drawing.Point((int)position.X, (int)position.Y);
                    if (Math.Abs(endPixel.X - _dragStartPixel.X) < ThresholdDrag &&
                        Math.Abs(endPixel.Y - _dragStartPixel.Y) < ThresholdDrag)
                    {
                        Refresh();
                        return;
                    }

                    var endCoord = activePlot.GetCoordinates((float)endPixel.X, (float)endPixel.Y);
                    activePlot.Axes.SetLimitsX(Math.Min(_dragStartCoord.X, endCoord.X), Math.Max(_dragStartCoord.X, endCoord.X));
                    activePlot.Axes.SetLimitsY(Math.Min(_dragStartCoord.Y, endCoord.Y), Math.Max(_dragStartCoord.Y, endCoord.Y));

                    Refresh();
                }
                return;
            }

            _activePlot = activePlot;

            // Left axis before the zoom: the right axis follows the same change
            var leftMin = activePlot.Axes.Left.Min;
            var leftMax = activePlot.Axes.Left.Max;

            if (_isDragging)
            {
                _isDragging = false;
                _nFPlot.ReleaseMouseCapture();

                if (_dragRect != null)
                    _dragRect.IsVisible = false;

                var endPixel = new System.Drawing.Point((int)position.X, (int)position.Y);
                if (Math.Abs(endPixel.X - _dragStartPixel.X) < ThresholdDrag &&
                    Math.Abs(endPixel.Y - _dragStartPixel.Y) < ThresholdDrag)
                {
                    Refresh();
                    return;
                }

                var endCoord = activePlot.GetCoordinates((float)endPixel.X, (float)endPixel.Y);
                activePlot.Axes.SetLimitsX(Math.Min(_dragStartCoord.X, endCoord.X), Math.Max(_dragStartCoord.X, endCoord.X));
                activePlot.Axes.SetLimitsY(Math.Min(_dragStartCoord.Y, endCoord.Y), Math.Max(_dragStartCoord.Y, endCoord.Y));
                FollowLeftAxisY(activePlot, leftMin, leftMax);
            }
            else if (_toolbar.LastToolbarState == ChartToolbarState.SelectionZoomIn)
            {
                var clickCoord = activePlot.GetCoordinates((float)position.X, (float)position.Y);
                var limits = activePlot.Axes.GetLimits();

                var xHalf = (limits.Right - limits.Left) * ZoomFactor / 2;
                var yHalf = (limits.Top - limits.Bottom) * ZoomFactor / 2;
                activePlot.Axes.SetLimitsX(clickCoord.X - xHalf, clickCoord.X + xHalf);
                activePlot.Axes.SetLimitsY(clickCoord.Y - yHalf, clickCoord.Y + yHalf);
                FollowLeftAxisY(activePlot, leftMin, leftMax);
            }
            else if (_toolbar.LastToolbarState == ChartToolbarState.SelectionZoomOut)
            {
                var clickCoord = activePlot.GetCoordinates((float)position.X, (float)position.Y);
                var limits = activePlot.Axes.GetLimits();

                var xHalf = (limits.Right - limits.Left) / ZoomFactor / 2;
                var yHalf = (limits.Top - limits.Bottom) / ZoomFactor / 2;

                // Clamp to defaultLimit
                var xMin = Math.Max(clickCoord.X - xHalf, _defaultLimitBottom.Min);
                var xMax = Math.Min(clickCoord.X + xHalf, _defaultLimitBottom.Max);
                var yMin = Math.Max(clickCoord.Y - yHalf, _defaultLimitLeft.Min);
                var yMax = Math.Min(clickCoord.Y + yHalf, _defaultLimitLeft.Max);
                activePlot.Axes.SetLimitsX(xMin, xMax);
                activePlot.Axes.SetLimitsY(yMin, yMax);
                FollowLeftAxisY(activePlot, leftMin, leftMax);
            }
            else
            {
                if (_toolbar != null && _toolbar.LastToolbarState == ChartToolbarState.SelectionPanning)
                    return;

                if (!_isDragging && e.ChangedButton == MouseButton.Right)
                {
                    _dragStartCoord = activePlot.GetCoordinates((float)position.X, (float)position.Y);
                }
                else if (e.ChangedButton == MouseButton.Left)
                {
                    var clickCoord = activePlot.GetCoordinates((float)position.X, (float)position.Y);
                    ShowVerticalAnnotation(clickCoord.X);
                }
            }
            Refresh();
        }
        private void FollowLeftAxisY(ScottPlot.Plot plot, double leftMinBefore, double leftMaxBefore)
        {
            // Only when a visible series draws on the right axis with the bottom X axis (PSD has its own top X axis)
            var hasRightSeries = _lstSeries.Any(s => s.Plottable.IsVisible && !s.IsSecondaryAxes && s.Plottable.Axes.YAxis == plot.Axes.Right);
            if (!hasRightSeries)
                return;

            var leftSpan = leftMaxBefore - leftMinBefore;
            if (leftSpan == 0)
                return;

            // Move and zoom the right axis by the same fraction as the left axis
            var right = plot.Axes.Right;
            var rightMin = right.Min;
            var rightSpan = right.Max - right.Min;
            var newMin = rightMin + (plot.Axes.Left.Min - leftMinBefore) / leftSpan * rightSpan;
            var newMax = rightMin + (plot.Axes.Left.Max - leftMinBefore) / leftSpan * rightSpan;
            plot.Axes.SetLimitsY(newMin, newMax, right);
        }
        private void OnChartSizeChanged(object sender, EventArgs e)
        {
            UpdatePlotSize();
            Refresh();
        }

        private void OnFooterClosed(object sender, EventArgs e)
        {
            if (!IsValidPlot() || _anno == null)
                return;

            _anno.IsVisible = false;
            _idxAnno = -1;

            Refresh();
        }
        private void OnFooterChangedAxis(object sender, EventArgs e)
        {
            if (_footer == null)
                return;

            var axisKey = _footer.CurrentAxisKey;
            foreach (var s in _lstSeries.Where(s => !s.IsSecondaryAxes))
                s.SwitchAxis(axisKey);

            foreach (var s in _lstCaptures)
                s.SwitchAxis(axisKey);

            // Update annotation
            if (_anno != null && _anno.IsVisible && _idxAnno >= 0)
            {
                var primary = GetSerie();
                if (primary != null && primary.XData.Count > 0)
                {
                    var idx = MathExt.Clamp(_idxAnno, 0, primary.XData.Count - 1);
                    _idxAnno = idx;
                    ShowVerticalAnnotation(primary.XData[idx]);
                }
            }

            // Update title bottom chart
            var axisDef = _footer.AvailableAxes.FirstOrDefault(a => a.Key == axisKey);
            _nFPlot.Plot.Axes.Bottom.Label.Text = axisDef != null ? axisDef.DisplayName : axisKey;

            Refresh();
            OnZoomIn(null, EventArgs.Empty);
        }
        private void OnFooterChangedByIndex(object sender, int idx)
        {
            if (_anno == null || !_anno.IsVisible)
                return;

            var primary = GetSerie();
            if (primary == null || primary.XData.Count == 0)
                return;

            // Clamp index to valid range
            var clampedIdx = MathExt.Clamp(idx, 0, primary.XData.Count - 1);
            _idxAnno = clampedIdx;

            ShowVerticalAnnotation(primary.XData[clampedIdx]);
            Refresh();
        }
        private void OnFooterChangedByValue(object sender, double value)
        {
            ShowVerticalAnnotation(value);
            Refresh();
        }
        private void OnFooterChangedModel(object sender, EventArgs e)
        {
            UpdateAnnotation();
            Refresh();
        }
        #endregion

        #region HELPERS
        private bool IsValidPlot()
        {
            return _nFPlot != null;
        }
        private bool IsMultiplot => _nFPlot?.Multiplot != null;
        private ScottPlot.Plot GetActivePlot(float x, float y)
        {
            if (!IsValidPlot())
                return null;

            if (_nFPlot.Multiplot != null)
            {
                var activePlot = ScottPlot.IMultiplotExtensions.GetPlot(_nFPlot.Multiplot, _activePlotIdx);
                if (activePlot == null)
                    return null;

                var dataRect = activePlot.RenderManager.LastRender.DataRect;
                if (x >= dataRect.Left && x <= dataRect.Right &&
                    y >= dataRect.Top && y <= dataRect.Bottom)
                    return activePlot;

                return null;
            }

            return _nFPlot.Plot;
        }
        private ScottPlot.Plot GetPlotOwning(ScottPlot.IPlottable plottable)
        {
            if (!IsValidPlot() || plottable == null)
                return null;

            if (_nFPlot.Multiplot != null)
            {
                foreach (var p in ScottPlot.IMultiplotExtensions.GetPlots(_nFPlot.Multiplot))
                {
                    if (p.PlottableList.Contains(plottable))
                        return p;
                }

                return null;
            }

            return _nFPlot.Plot.PlottableList.Contains(plottable) ? _nFPlot.Plot : null;
        }
        private (double minY, double maxY) GetYRangeInXWindow(List<UISerie> series, double xMin, double xMax)
        {
            var minY = double.MaxValue;
            var maxY = double.MinValue;

            foreach (var s in series)
            {
                if (s.XData == null || s.XData.Count == 0)
                    continue;

                var xs = s.XData.ToArray();

                var idxStart = Array.BinarySearch(xs, xMin);
                if (idxStart < 0)
                    idxStart = Math.Max(0, ~idxStart - 1);

                var idxEnd = Array.BinarySearch(xs, xMax);
                if (idxEnd < 0)
                    idxEnd = Math.Min(xs.Length - 1, ~idxEnd);

                if (idxStart > idxEnd)
                    continue;

                for (int i = idxStart; i <= idxEnd; i++)
                {
                    var v = s.YData[i];
                    if (double.IsNaN(v))
                        continue;

                    if (v < minY)
                        minY = v;

                    if (v > maxY)
                        maxY = v;
                }
            }

            return minY == double.MaxValue ? (0, 1) : (minY, maxY);
        }

        private UISerie GetSerie()
        {
            if (!IsValidPlot())
                return null;

            var plot = _activePlot ?? _nFPlot.Plot;
            if (_footer == null)
                return _lstSeries.FirstOrDefault(s => s.Plottable.IsVisible && !s.IsSecondaryAxes && s.Plottable is ScottPlot.Plottables.SignalXY);

            var item = _footer.SelectedModel as ModelItem;
            if (item == null)
                return null;

            // Get selected model in footer and find corresponding series
            return _lstSeries.FirstOrDefault(s => s.Plottable is ScottPlot.Plottables.SignalXY sig &&
                                             s.Plottable.IsVisible && !s.IsSecondaryAxes &&
                                             s.SerialNumber == item.SerialNumber);
        }
        private ScottPlot.Color GetSeriesColor()
        {
            // Cycle through palette — reset when all colors have been used
            if (_usedSeriesColors.Count >= ColorSeries.Count)
                _usedSeriesColors.Clear();

            var color = ColorSeries.First(c => !_usedSeriesColors.Contains(c));
            _usedSeriesColors.Add(color);
            return color;
        }
        private ScottPlot.Color GetCaptureColor()
        {
            // Cycle through palette — reset when all colors have been used
            if (_usedCaptureColors.Count >= ColorCaptures.Count)
                _usedCaptureColors.Clear();

            var color = ColorCaptures.First(c => !_usedCaptureColors.Contains(c));
            _usedCaptureColors.Add(color);
            return color;
        }
        private void EnsureAnnotationOnPlot(ScottPlot.Plot plot)
        {
            if (plot == null)
                return;

            if (plot == _annoPlot && _anno != null && _dragRect != null)
                return;

            // Remove from the plot they used to belong to
            if (_annoPlot != null)
            {
                if (_anno != null)
                    _annoPlot.Remove(_anno);

                if (_dragRect != null)
                    _annoPlot.Remove(_dragRect);
            }

            // Create on the new plot
            _anno = plot.Add.VerticalLine(0, 1, ScottPlot.Colors.Red, ScottPlot.LinePattern.Dashed);
            _anno.IsVisible = false;
            _anno.IsDraggable = false;
            _anno.Text = "n/a";
            _anno.LabelBold = false;
            _anno.LabelFontSize = 12;
            _anno.LabelFontName = FontName;

            _dragRect = plot.Add.Rectangle(0, 0, 0, 0);
            _dragRect.FillColor = ScottPlot.Colors.SteelBlue.WithAlpha(0.2);
            _dragRect.LineColor = ScottPlot.Colors.SteelBlue;
            _dragRect.LineWidth = 1;
            _dragRect.IsVisible = false;
            plot.MoveToFront(_dragRect);

            _annoPlot = plot;
            _idxAnno = -1;
        }
        private void ApplyInteractionMode(ChartToolbarState state = ChartToolbarState.None)
        {
            _nFPlot.UserInputProcessor.IsEnabled = (state == ChartToolbarState.SelectionPanning);

            // Update cursor
            switch (state)
            {
                case ChartToolbarState.SelectionZoomFree:
                    _nFPlot.Cursor = _zoomCursorFree;
                    break;

                case ChartToolbarState.SelectionZoomIn:
                    _nFPlot.Cursor = _zoomCursorIn;
                    break;

                case ChartToolbarState.SelectionZoomOut:
                    _nFPlot.Cursor = _zoomCursorOut;
                    break;

                case ChartToolbarState.SelectionPanning:
                    _nFPlot.Cursor = _zoomCursorHand;
                    break;

                default:
                    _nFPlot.Cursor = System.Windows.Input.Cursors.Arrow;
                    break;
            }
        }

        private Dictionary<string, List<double>> ToListDict(Dictionary<string, double[]> axisData)
        {
            var result = new Dictionary<string, List<double>>();
            if (axisData != null)
                foreach (var kv in axisData)
                    result[kv.Key] = kv.Value.ToList();

            return result;
        }

        private void UpdateAnnotation()
        {
            if (_anno == null || !_anno.IsVisible || _lstSeries.Count == 0 || _idxAnno < 0)
                return;

            var primary = GetSerie();
            if (primary == null || primary.XData.Count <= 0)
                return;

            var idx = FindNearestIndex(primary.XData.ToArray(), _anno.X);
            var snappedX = primary.XData[idx];
            if (_hasXVisibleRange && primary.Plottable is ScottPlot.Plottables.SignalXY sig)
            {
                var clampMin = sig.MinRenderIndex;
                var clampMax = Math.Min(sig.MaxRenderIndex, primary.XData.Count - 1);
                idx = Math.Max(clampMin, Math.Min(clampMax, idx));
            }
            _idxAnno = idx;
            ShowVerticalAnnotation(snappedX);
        }
        private void UpdatePlotSize()
        {
            if (_toolbar == null || _nFPlot == null)
                return;

            _toolbar.PlotWidth = _nFPlot.Width;
            _toolbar.PlotHeight = _nFPlot.Height / (_nFPlot.Multiplot != null ? ScottPlot.IMultiplotExtensions.GetPlots(_nFPlot.Multiplot).Count() : 1);
        }
        private void FitSecondaryAxes(UISerie s)
        {
            var plot = GetPlotOwning(s.Plottable);
            if (plot == null || s.XData.Count == 0 || s.YData.Count == 0)
                return;

            var minX = s.XData.Min();
            var maxX = s.XData.Max();
            var minY = s.YData.Min();
            var maxY = s.YData.Max();

            var paddingX = Math.Max(maxX - minX, 1) * 0.05;
            var paddingY = maxY > minY ? (maxY - minY) * 0.1 : Math.Max(Math.Abs(maxY), 1) * 0.1;

            plot.Axes.SetLimitsX(minX - paddingX, maxX + paddingX, plot.Axes.Top);
            plot.Axes.SetLimitsY(minY - paddingY, maxY + paddingY, plot.Axes.Right);
        }
        private void ShowSecondaryAxes(UISerie s)
        {
            var plot = GetPlotOwning(s.Plottable);
            if (plot == null)
                return;

            // Show label and ticks of the secondary axes only when its series is visible
            var show = s.Plottable.IsVisible;
            plot.Axes.Top.Label.IsVisible = show;
            plot.Axes.Top.TickLabelStyle.IsVisible = show;
            plot.Axes.Right.Label.IsVisible = show;
            plot.Axes.Right.TickLabelStyle.IsVisible = show;
        }
        private void AutoScale()
        {
            if (!IsValidPlot() || _lstSeries.Count <= 0)
                return;

            var plot = _nFPlot.Plot;
            _autoScalePlotIdx = 0;
            if (_nFPlot.Multiplot != null && ScottPlot.IMultiplotExtensions.Count(_nFPlot.Multiplot) <= 0)
            {
                _autoScalePlotIdx = 1;
                plot = ScottPlot.IMultiplotExtensions.GetPlot(_nFPlot.Multiplot, _autoScalePlotIdx);
            }

            var validSeries = _lstSeries
                .Where(s =>
                    s.PlotIndex == _autoScalePlotIdx &&
                    s.Plottable.IsVisible && !s.IsSecondaryAxes &&
                    s.XData != null && s.XData.Count > 0 &&
                    s.YData != null && s.YData.Count > 0)
                .ToList();

            if (validSeries.Count == 0)
                return;

            var minX = validSeries.Min(s => s.XData.Min());
            var maxX = validSeries.Max(s => s.XData.Max());

            //var isFirst = _lastDataMin == double.MaxValue || _lastDataMax == double.MinValue;
            //var lastRange = isFirst ? 0 : Math.Max(_lastDataMax - _lastDataMin, 1);

            //var threshold = lastRange * ReScaleThreshold;
            //var needRescale = isFirst || maxY > _lastDataMax + threshold || minY < _lastDataMin - threshold ||
            //                  maxY < _lastDataMax - threshold || minY > _lastDataMin + threshold;

            //if (!needRescale)
            //    return;

            //_lastDataMin = minY;
            //_lastDataMax = maxY;

            //(minY, maxY) = GetYRangeInXWindow(validSeries, minX, maxX);

            var paddingX = Math.Max(maxX - minX, 1) * 0.05;
            plot.Axes.SetLimitsX(minX - paddingX, maxX + paddingX);

            // Each Y axis (left, right) scales on its own series
            foreach (var g in validSeries.GroupBy(s => s.Plottable.Axes.YAxis ?? plot.Axes.Left))
            {
                var minY = g.Min(s => s.YData.Min());
                var maxY = g.Max(s => s.YData.Max());
                var paddingY = Math.Max(maxY - minY, 1) * 0.2;
                plot.Axes.SetLimitsY(minY - paddingY, maxY + paddingY, g.Key);
            }

            Refresh();
        }
        private void ShowVerticalAnnotation(double xClick)
        {
            if (_anno == null || _lstSeries.Count <= 0)
                return;

            if (_hasXVisibleRange)
                xClick = Math.Max(_xVisibleRange.Min, Math.Min(_xVisibleRange.Max, xClick));

            // Initialize  
            var others = new List<CaptureItem>();
            var primaryIdx = 0;
            var snappedX = xClick;
            var min = double.MinValue;
            var max = double.MaxValue;

            // Find nearest point in primary series
            var pSerie = GetSerie();
            if (pSerie != null)
            {
                var xs = pSerie.XData.ToArray();
                var idx = FindNearestIndex(xs, xClick);
                if (_hasXVisibleRange && pSerie.Plottable is ScottPlot.Plottables.SignalXY sig)
                {
                    var clampMin = sig.MinRenderIndex;
                    var clampMax = Math.Min(sig.MaxRenderIndex, xs.Length - 1);
                    idx = Math.Max(clampMin, Math.Min(clampMax, idx));
                }

                if (idx < pSerie.XData.Count)
                {
                    snappedX = pSerie.XData[idx];
                    primaryIdx = idx;
                    min = pSerie.XData.Min();
                    max = pSerie.XData.Max();
                    others.Add(new CaptureItem
                    {
                        SerialNumber = !string.IsNullOrEmpty(pSerie.SerialNumber) ? pSerie.SerialNumber : pSerie.LegendText,
                        CurrentValue = pSerie.YData[idx],
                        CurrentColor = pSerie.Color,
                    });
                }
            }

            // Find nearest point in other series
            var validSeries = _lstSeries.Where(s => GetPlotOwning(s.Plottable) == _activePlot && s.Plottable.IsVisible && !s.IsSecondaryAxes && s.XData.Count > 0 && s.YData.Count > 0).ToList();
            if (validSeries.Count > 0)
            {
                for (int i = 0; i < validSeries.Count; i++)
                {
                    var s = validSeries[i];
                    if (s == pSerie || s.Plottable is ScottPlot.Plottables.Scatter)
                        continue;

                    //if (s.Plottable is ScottPlot.Plottables.Scatter)
                    //{
                    //    if (s.XData.Count == 0)
                    //        continue;

                    //    var nearestIdx = FindNearestIndex(s.XData.ToArray(), snappedX);
                    //    if (nearestIdx >= s.YData.Count)
                    //        continue;

                    //    // Calculate distance in pixel and filter out points that are too far from the annotation line (e.g., > 0.2% of visible range)
                    //    var distance = Math.Abs(s.XData[nearestIdx] - snappedX);
                    //    var visibleRange = _wpfPlot.Plot.Axes.GetLimits().HorizontalRange;
                    //    var threshold = visibleRange.Span * 0.002; // 0.2% of visible range

                    //    if (distance > threshold) continue;

                    //    var cScatter = s.Color.ToSDColor();
                    //    others.Add(new ChartItem
                    //    {
                    //        Name = !string.IsNullOrEmpty(s.SerialNumber) ? s.SerialNumber : s.LegendText,
                    //        Value = s.YData[nearestIdx],
                    //        Color = new SolidColorBrush(Color.FromArgb(cScatter.A, cScatter.R, cScatter.G, cScatter.B)),
                    //    });
                    //    continue;
                    //}

                    var xs = s.XData.ToArray();
                    var idx = FindNearestIndex(xs, xClick);
                    if (_hasXVisibleRange && s.Plottable is ScottPlot.Plottables.SignalXY sig)
                    {
                        var clampMin = sig.MinRenderIndex;
                        var clampMax = Math.Min(sig.MaxRenderIndex, xs.Length - 1);
                        idx = Math.Max(clampMin, Math.Min(clampMax, idx));
                    }

                    if (snappedX < s.XData[0] || snappedX > s.XData[s.XData.Count - 1])
                        continue;

                    others.Add(new CaptureItem
                    {
                        SerialNumber = !string.IsNullOrEmpty(s.SerialNumber) ? s.SerialNumber : s.LegendText,
                        CurrentValue = s.YData[idx],
                        CurrentColor = s.Color,
                    });
                }
            }

            var validCaptures = _lstCaptures.Where(s => s.Plottable.IsVisible && s.XData.Count > 0 && s.YData.Count > 0).ToList();
            foreach (var c in validCaptures)
            {
                if (snappedX < c.XData[0] || snappedX > c.XData[c.XData.Count - 1])
                    continue;

                var xs = c.XData.ToArray();
                var idx = FindNearestIndex(xs, snappedX);
                if (_hasXVisibleRange && c.Plottable is ScottPlot.Plottables.SignalXY sig)
                {
                    var clampMin = sig.MinRenderIndex;
                    var clampMax = Math.Min(sig.MaxRenderIndex, xs.Length - 1);
                    idx = Math.Max(clampMin, Math.Min(clampMax, idx));
                }

                if (idx >= c.YData.Count)
                    continue;

                others.Add(new CaptureItem
                {
                    SerialNumber = c.SerialNumber,
                    CurrentValue = c.YData[idx],
                    CurrentColor = c.Color,
                });
            }

            // Update annotation
            _idxAnno = primaryIdx;
            _anno.X = snappedX;
            _anno.IsVisible = pSerie != null;
            _anno.Text = $"{snappedX:0.###}";

            // Update footer
            if (_footer != null)
                _footer.ShowValue(others, snappedX, primaryIdx);
        }
        private int FindNearestIndex(double[] xs, double x)
        {
            var i = Array.BinarySearch(xs, x);

            if (i >= 0)
                return i;

            i = -(i + 1);

            if (i == 0)
                return 0;

            if (i >= xs.Length)
                return xs.Length - 1;

            return Math.Abs(xs[i] - x) < Math.Abs(xs[i - 1] - x) ? i : i - 1;
        }
        #endregion
    }
}
