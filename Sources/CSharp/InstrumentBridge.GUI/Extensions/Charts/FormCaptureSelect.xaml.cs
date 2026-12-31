#nullable disable

using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace InstrumentBridge.Extensions
{
    public partial class FormCaptureSelect : Window
    {
        public CaptureItem SelectedCapture { get; private set; } = null;
        private readonly List<CaptureRow> _rows = new List<CaptureRow>();

        public FormCaptureSelect() : this(new List<CaptureItem>(), null) { }
        public FormCaptureSelect(List<CaptureItem> models, CaptureItem preSelected = null)
        {
            InitializeComponent();
            SelectedCapture = preSelected;
            int index = 1;
            foreach (var model in models ?? new List<CaptureItem>())
            {
                var color = model.CurrentColor;
                _rows.Add(new CaptureRow
                {
                    Index = index++,
                    Capture = model,
                    Brush = new SolidColorBrush(Color.FromArgb(color.A, color.R, color.G, color.B))
                });
            }
            dgvModels.ItemsSource = _rows;
            dgvModels.SelectedItem = _rows.FirstOrDefault(row => row.Capture == preSelected);
        }
        private void OK_Click(object sender, RoutedEventArgs e)
        {
            var row = dgvModels.SelectedItem as CaptureRow;
            if (row == null)
            {
                MessageBox.Show(this, "Select a model first.", "Selection required", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            SelectedCapture = row.Capture;
            DialogResult = true;
        }
        private sealed class CaptureRow
        {
            public int Index { get; set; }
            public CaptureItem Capture { get; set; } = null;
            public Brush Brush { get; set; } = Brushes.Transparent;
        }
    }
}
