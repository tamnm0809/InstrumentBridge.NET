#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace InstrumentBridge.Extensions
{
    public enum ChartToolbarState
    {
        None = 0,
        ZoomOut,
        ZoomIn,
        ZoomHeight,
        SelectionZoomFree,
        SelectionZoomOut,
        SelectionZoomIn,
        SelectionPanning
    }

    public class UISerie
    {
        public const string PixelAxisKey = "pixels";

        private List<double> _xList = new List<double>();
        private List<double> _yList = new List<double>();
        private readonly Dictionary<string, List<double>> _axisData = new Dictionary<string, List<double>>();

        public int PlotIndex { get; set; } = -1;
        public string SerialNumber { get; set; } = string.Empty;
        public DateTime LastUpdateTime { get; set; }
        public bool IsBound { get; set; }
        public bool IsSecondaryAxes { get; set; }
        public ScottPlot.IPlottable Plottable { get; set; }

        public List<int> PeakIndices { get; set; } = new List<int>();
        public List<double> XData
        {
            get => _xList;
            set => _xList = value;
        }
        public List<double> YData
        {
            get => _yList;
            set => _yList = value;
        }
        public Dictionary<string, List<double>> AxisData => _axisData;

        public ScottPlot.Color Color
        {
            get
            {
                if (Plottable is ScottPlot.Plottables.SignalXY)
                {
                    var s = Plottable as ScottPlot.Plottables.SignalXY;
                    if (s != null)
                        return s.Color;
                }
                else if (Plottable is ScottPlot.Plottables.Scatter)
                {
                    var s = Plottable as ScottPlot.Plottables.Scatter;
                    if (s != null)
                        return s.Color;
                }

                return ScottPlot.Colors.Transparent;
            }
        }

        public string LegendText
        {
            get
            {
                if (Plottable is ScottPlot.Plottables.SignalXY)
                {
                    var s = Plottable as ScottPlot.Plottables.SignalXY;
                    if (s != null)
                        return s.LegendText;
                }
                else if (Plottable is ScottPlot.Plottables.Scatter)
                {
                    var s = Plottable as ScottPlot.Plottables.Scatter;
                    if (s != null)
                        return s.LegendText;
                }

                return string.Empty;
            }
            set
            {
                if (Plottable is ScottPlot.Plottables.SignalXY s)
                {
                    if (s != null)
                        s.LegendText = value;
                }
                else if (Plottable is ScottPlot.Plottables.Scatter c)
                {
                    if (c != null)
                        c.LegendText = value;
                }
            }
        }

        public UISerie(string serialNumber, Dictionary<string, List<double>> axisData, int plotIdx = 0)
        {
            PlotIndex = plotIdx;
            SerialNumber = serialNumber;
            LastUpdateTime = DateTime.Now;

            if (axisData != null)
            {
                foreach (var kv in axisData)
                {
                    var list = new List<double>();
                    list.AddRange((kv.Value ?? new List<double>()).ToArray());
                    _axisData[kv.Key] = list;
                }
            }
        }

        public UISerie(string serialNumber, List<double> wavelengths, int plotIdx = 0)
            : this(serialNumber, new Dictionary<string, List<double>> {
                {
                    "wavelengths", wavelengths }
                }, plotIdx)
        {
        }

        public void UpdateSeries(double[] xData, double[] yData)
        {
            if (xData == null || yData == null)
                return;

            if (xData.Length == 0 || yData.Length == 0)
                return;

            LastUpdateTime = DateTime.Now;

            if (Plottable is ScottPlot.Plottables.Scatter scatter)
            {
                _xList.Clear();
                _yList.Clear();
                _xList.AddRange(PeakIndices.Select(idx => idx >= 0 && idx < xData.Length ? xData[idx] : double.NaN));
                _yList.AddRange(PeakIndices.Select(idx => idx >= 0 && idx < yData.Length ? ToFinite(yData[idx]) : double.NaN));
            }
            else
            {
                if (_xList != null && _yList != null)
                {
                    _xList.Clear();
                    _yList.Clear();
                    _xList.AddRange(xData);
                    _yList.AddRange(yData.Select(ToFinite));
                    ClearVisibleRange();
                }
            }
        }

        private static double ToFinite(double value)
        {
            return double.IsNaN(value) || double.IsInfinity(value) ? 0 : value;
        }
        public void ApplyVisibleRange(double xMin, double xMax)
        {
            if (!(Plottable is ScottPlot.Plottables.SignalXY signal))
                return;

            if (_xList == null || _xList.Count == 0)
                return;

            var xs = _xList.ToArray();

            var s = Array.BinarySearch(xs, xMin);
            if (s < 0)
                s = Math.Max(0, ~s - 1);

            var e = Array.BinarySearch(xs, xMax);
            if (e < 0)
                e = Math.Min(xs.Length - 1, ~e);

            if (s > e)
                return;

            signal.MinRenderIndex = s;
            signal.MaxRenderIndex = e;
        }
        public int VisibleStart => Plottable is ScottPlot.Plottables.SignalXY signal ? signal.MinRenderIndex : 0;
        public int VisibleEnd => Plottable is ScottPlot.Plottables.SignalXY signal ? Math.Min(signal.MaxRenderIndex, _xList.Count - 1) : _xList.Count - 1;
        public void ClearVisibleRange()
        {
            if (!(Plottable is ScottPlot.Plottables.SignalXY signal))
                return;

            if (_xList != null && _xList.Count > 0)
            {
                signal.MinRenderIndex = 0;
                signal.MaxRenderIndex = _xList.Count - 1;
            }
        }
        public void ClearSeries()
        {
            _xList?.Clear();
            _yList?.Clear();
            IsBound = false;
        }
        public void SwitchAxis(string axisKey)
        {
            if (Plottable is ScottPlot.Plottables.SignalXY s)
            {
                if (axisKey == PixelAxisKey)
                {
                    _xList.Clear();
                    for (int i = 0; i < _yList.Count; i++)
                        _xList.Add(i);
                }
                else
                {
                    if (!_axisData.TryGetValue(axisKey, out var axis) || axis == null || axis.Count <= 0)
                        return;

                    _xList.Clear();
                    _xList.AddRange(axis);
                }
            }
            else if (Plottable is ScottPlot.Plottables.Scatter c)
            {
                if (axisKey == PixelAxisKey)
                {
                    _xList.Clear();
                    _xList.AddRange(PeakIndices.Select(idx => (double)idx));
                }
                else
                {
                    if (!_axisData.TryGetValue(axisKey, out var axis) || axis == null || axis.Count <= 0)
                        return;

                    _xList.Clear();
                    foreach (var idx in PeakIndices)
                        _xList.Add(idx >= 0 && idx < axis.Count ? axis[idx] : double.NaN);
                }
            }
        }
    }

    public class PlotLayoutItem
    {
        public int PlotIndex { get; set; }
        public ScottPlot.GridCell Cell { get; set; }

        public PlotLayoutItem()
        {

        }
        public PlotLayoutItem(int idx, ScottPlot.GridCell cell)
        {
            PlotIndex = idx;
            Cell = cell;
        }
    }

    public class AxisDefinition
    {
        public string Key { get; set; }      // "pixels", "wavelengths", "raman_shift", ...
        public string DisplayName { get; set; } // "Pixels", "Wavelengths (nm)", "Raman shift (cm⁻¹)"
    }

    public class ModelItem
    {
        public string SerialNumber { get; set; }
        public Dictionary<string, double[]> AxisData { get; }

        public ModelItem()
        {
            SerialNumber = string.Empty;
            AxisData = new Dictionary<string, double[]>();
        }

        public double[] GetCurrentSource(string axisKey)
        {

            return AxisData.TryGetValue(axisKey, out var data) ? data : Array.Empty<double>();
        }
    }

    public class CaptureItem
    {
        public string SerialNumber { get; set; }
        public double CurrentValue { get; set; }
        public ScottPlot.Color CurrentColor { get; set; }

        public CaptureItem()
        {
            SerialNumber = string.Empty;
            CurrentValue = 0;
            CurrentColor = new ScottPlot.Color();
        }

    }

    public class MathExt
    {
        public static int Clamp(int value, int min, int max)
        {
            return Math.Max(min, Math.Min(value, max));
        }
    }

    public static class CursorHelper
    {
        public static Cursor CreateCursorFromGlyph(string glyph, double size = 32, int hotspotX = 0, int hotspotY = 0)
        {
            switch (glyph)
            {
                case "\uE815": return Cursors.Hand;
                case "\uE8A3":
                case "\uE71F": return Cursors.Cross;
                default: return null;
            }
        }
    }
}
