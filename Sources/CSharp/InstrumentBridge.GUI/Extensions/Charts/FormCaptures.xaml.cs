#nullable disable

using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace InstrumentBridge.Extensions
{
    public partial class FormCaptures : Window
    {
        public List<UISerie> CapturesSelected { get; } = new List<UISerie>();
        private readonly List<CaptureRow> _rows = new List<CaptureRow>();

        public FormCaptures() : this(new List<UISerie>())
        {
        }
        public FormCaptures(List<UISerie> series)
        {
            InitializeComponent();
            int index = 1;
            foreach (var serie in series ?? new List<UISerie>())
            {
                var color = serie.Color;
                _rows.Add(new CaptureRow
                {
                    Index = index++,
                    Series = serie,
                    Brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(color.A, color.R, color.G, color.B))
                });
            }
            dgvCaptures.ItemsSource = _rows;
        }
        private void Checkbox_Checked(object sender, RoutedEventArgs e)
        {
            if (dgvCaptures.ItemsSource == null)
                return;

            foreach (var row in _rows)
                row.IsSelected = true;

            dgvCaptures.Items.Refresh();
        }
        private void Checkbox_Unchecked(object sender, RoutedEventArgs e)
        {
            foreach (var row in _rows)
                row.IsSelected = false;

            dgvCaptures.Items.Refresh();
        }
        private void Button_Click(object sender, RoutedEventArgs e)
        {
            CapturesSelected.Clear();
            CapturesSelected.AddRange(_rows.Where(row => row.IsSelected).Select(row => row.Series));
            DialogResult = true;
        }
        
        private sealed class CaptureRow
        {
            public int Index { get; set; }
            public UISerie Series { get; set; } = null;
            public System.Windows.Media.Brush Brush { get; set; } = System.Windows.Media.Brushes.Transparent;
            public bool IsSelected { get; set; }
        }
    }
}
