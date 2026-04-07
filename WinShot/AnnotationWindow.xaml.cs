using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Forms = System.Windows.Forms;

namespace WinShot
{
    public enum Tool { Arrow, Text, Rect, Circle, Paint, Number }

    public partial class AnnotationWindow : Window
    {
        private readonly System.Drawing.Bitmap _source;
        private Tool   _tool  = Tool.Arrow;
        private System.Windows.Media.Color _color = System.Windows.Media.Color.FromRgb(0, 122, 255);
        private double _size  = 3;
        private int    _numCounter = 1;

        // Drawing state
        private System.Windows.Point _start;
        private bool  _drawing;
        private UIElement? _live;       // shape being previewed
        private Polyline?  _liveLine;   // for paint tool

        // Undo
        private readonly Stack<UIElement> _history = new();

        // ToggleButtons for tool switching
        private readonly List<ToggleButton> _toolBtns = new();

        public AnnotationWindow(System.Drawing.Bitmap source)
        {
            InitializeComponent();
            _source = source;
            Loaded += OnLoaded;
        }

        // ── Init ──────────────────────────────────────────────────────────────

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            BaseImage.Source = PreviewWindow.BitmapToSource(_source);
            DrawCanvas.Width  = _source.Width;
            DrawCanvas.Height = _source.Height;
            BaseImage.Width   = _source.Width;
            BaseImage.Height  = _source.Height;

            var wa = SystemParameters.WorkArea;
            Width  = Math.Min(_source.Width  + 60, wa.Width  - 80);
            Height = Math.Min(_source.Height + 120, wa.Height - 80);
            Left   = wa.Left + (wa.Width  - Width)  / 2;
            Top    = wa.Top  + (wa.Height - Height) / 2;

            // Collect tool toggle buttons for mutual exclusion
            _toolBtns.AddRange(new[] { TBArrow, TBText, TBRect, TBCircle, TBPaint, TBNumber });
        }

        // ── Title bar drag ────────────────────────────────────────────────────

        private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left) DragMove();
        }

        // ── Toolbar ───────────────────────────────────────────────────────────

        private void Tool_Checked(object sender, RoutedEventArgs e)
        {
            var btn = (ToggleButton)sender;
            _tool = Enum.Parse<Tool>(btn.Tag.ToString()!);
            foreach (var b in _toolBtns) if (b != btn) b.IsChecked = false;
            DrawCanvas.Cursor = _tool == Tool.Text ? Cursors.IBeam : Cursors.Cross;
        }

        private void SizeSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            _size = e.NewValue;
            if (SizeLabel != null) SizeLabel.Text = ((int)_size).ToString();
        }

        private void ColorSwatch_Click(object sender, MouseButtonEventArgs e)
        {
            var dlg = new Forms.ColorDialog
            {
                Color = System.Drawing.Color.FromArgb(_color.R, _color.G, _color.B),
                FullOpen = true
            };

            if (dlg.ShowDialog() == Forms.DialogResult.OK)
                ApplyColor(System.Windows.Media.Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B));
        }

        private void QuickColor_Click(object sender, MouseButtonEventArgs e)
        {
            var tag = ((Border)sender).Tag.ToString()!;
            var c = (System.Windows.Media.Color)
                System.Windows.Media.ColorConverter.ConvertFromString(tag);
            ApplyColor(c);
        }

        private void ApplyColor(System.Windows.Media.Color c)
        {
            _color = c;
            ColorSwatch.Background = new SolidColorBrush(c);
        }

        // ── Canvas mouse ──────────────────────────────────────────────────────

        private void Canvas_Down(object sender, MouseButtonEventArgs e)
        {
            _start = e.GetPosition(DrawCanvas);
            _drawing = true;
            DrawCanvas.CaptureMouse();

            switch (_tool)
            {
                case Tool.Text:
                    PlaceTextBox(_start);
                    _drawing = false;
                    DrawCanvas.ReleaseMouseCapture();
                    break;

                case Tool.Number:
                    PlaceNumber(_start);
                    _drawing = false;
                    DrawCanvas.ReleaseMouseCapture();
                    break;

                case Tool.Paint:
                    _liveLine = new Polyline
                    {
                        Stroke = Brush(_color),
                        StrokeThickness = _size,
                        StrokeLineJoin  = PenLineJoin.Round,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap   = PenLineCap.Round
                    };
                    _liveLine.Points.Add(_start);
                    DrawCanvas.Children.Add(_liveLine);
                    break;
            }
        }

        private void Canvas_Move(object sender, MouseEventArgs e)
        {
            if (!_drawing) return;
            var pos = e.GetPosition(DrawCanvas);

            switch (_tool)
            {
                case Tool.Arrow:  PreviewArrow(_start, pos);   break;
                case Tool.Rect:   PreviewRect(_start, pos);    break;
                case Tool.Circle: PreviewEllipse(_start, pos); break;
                case Tool.Paint:  _liveLine?.Points.Add(pos);  break;
            }
        }

        private void Canvas_Up(object sender, MouseButtonEventArgs e)
        {
            if (!_drawing) return;
            _drawing = false;
            DrawCanvas.ReleaseMouseCapture();

            if (_live != null)    { _history.Push(_live);     _live     = null; }
            if (_liveLine != null){ _history.Push(_liveLine); _liveLine = null; }
        }

        // ── Shape drawers ─────────────────────────────────────────────────────

        private void PreviewArrow(System.Windows.Point a, System.Windows.Point b)
        {
            if (_live != null) DrawCanvas.Children.Remove(_live);
            _live = BuildArrow(a, b);
            DrawCanvas.Children.Add(_live);
        }

        private UIElement BuildArrow(System.Windows.Point a, System.Windows.Point b)
        {
            var c   = new Canvas();
            var br  = Brush(_color);
            double angle = Math.Atan2(b.Y - a.Y, b.X - a.X);
            double head  = Math.Max(12, _size * 4);
            double spread = 0.45;

            c.Children.Add(new Line
            {
                X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y,
                Stroke = br, StrokeThickness = _size,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap   = PenLineCap.Round
            });

            c.Children.Add(new Polygon
            {
                Fill = br,
                Points = new PointCollection
                {
                    b,
                    new(b.X - head * Math.Cos(angle - spread),
                        b.Y - head * Math.Sin(angle - spread)),
                    new(b.X - head * Math.Cos(angle + spread),
                        b.Y - head * Math.Sin(angle + spread))
                }
            });
            return c;
        }

        private void PreviewRect(System.Windows.Point a, System.Windows.Point b)
        {
            if (_live != null) DrawCanvas.Children.Remove(_live);
            double x = Math.Min(a.X, b.X), y = Math.Min(a.Y, b.Y);
            double w = Math.Abs(b.X - a.X), h = Math.Abs(b.Y - a.Y);
            var r = new System.Windows.Shapes.Rectangle
            {
                Stroke = Brush(_color), StrokeThickness = _size,
                Fill = System.Windows.Media.Brushes.Transparent,
                Width = w, Height = h
            };
            Canvas.SetLeft(r, x); Canvas.SetTop(r, y);
            DrawCanvas.Children.Add(r);
            _live = r;
        }

        private void PreviewEllipse(System.Windows.Point a, System.Windows.Point b)
        {
            if (_live != null) DrawCanvas.Children.Remove(_live);
            double x = Math.Min(a.X, b.X), y = Math.Min(a.Y, b.Y);
            double w = Math.Abs(b.X - a.X), h = Math.Abs(b.Y - a.Y);
            var el = new Ellipse
            {
                Stroke = Brush(_color), StrokeThickness = _size,
                Fill = System.Windows.Media.Brushes.Transparent,
                Width = w, Height = h
            };
            Canvas.SetLeft(el, x); Canvas.SetTop(el, y);
            DrawCanvas.Children.Add(el);
            _live = el;
        }

        private void PlaceTextBox(System.Windows.Point pos)
        {
            var tb = new TextBox
            {
                Text             = "Text",
                Foreground       = Brush(_color),
                Background       = System.Windows.Media.Brushes.Transparent,
                BorderThickness  = new Thickness(1),
                BorderBrush      = new SolidColorBrush(System.Windows.Media.Color.FromArgb(100,255,255,255)),
                FontSize         = Math.Max(14, _size * 4),
                CaretBrush       = Brush(_color),
                MinWidth         = 80,
                FontWeight       = FontWeights.SemiBold
            };
            Canvas.SetLeft(tb, pos.X);
            Canvas.SetTop(tb, pos.Y);
            DrawCanvas.Children.Add(tb);
            tb.Focus(); tb.SelectAll();
            _history.Push(tb);
        }

        private void PlaceNumber(System.Windows.Point pos)
        {
            double sz = Math.Max(28, _size * 8);
            var grid = new Grid { Width = sz, Height = sz };
            grid.Children.Add(new Ellipse { Fill = Brush(_color) });
            grid.Children.Add(new TextBlock
            {
                Text = _numCounter.ToString(),
                Foreground = System.Windows.Media.Brushes.White,
                FontSize   = sz * 0.48,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment   = VerticalAlignment.Center
            });
            Canvas.SetLeft(grid, pos.X - sz / 2);
            Canvas.SetTop(grid,  pos.Y - sz / 2);
            DrawCanvas.Children.Add(grid);
            _history.Push(grid);
            _numCounter++;
        }

        // ── Undo / Reset ──────────────────────────────────────────────────────

        private void BtnUndo_Click(object sender, RoutedEventArgs e)
        {
            if (_history.Count == 0) return;
            var item = _history.Pop();
            DrawCanvas.Children.Remove(item);
            if (item is Grid) _numCounter = Math.Max(1, _numCounter - 1);
        }

        private void BtnResetNum_Click(object sender, RoutedEventArgs e)
            => _numCounter = 1;

        // ── Save ──────────────────────────────────────────────────────────────

        private void BtnSaveAndClose_Click(object sender, RoutedEventArgs e)
        {
            SaveAnnotated();
            Close();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

        private void SaveAnnotated()
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter   = "PNG Image|*.png|JPEG|*.jpg",
                FileName = $"screenshot_edited_{DateTime.Now:yyyyMMdd_HHmmss}"
            };
            if (dlg.ShowDialog() != true) return;

            // Render base image + annotations into one bitmap
            var rtb = new RenderTargetBitmap(
                _source.Width, _source.Height, 96, 96, PixelFormats.Pbgra32);

            // Render base
            var dv = new DrawingVisual();
            using (var ctx = dv.RenderOpen())
                ctx.DrawImage(PreviewWindow.BitmapToSource(_source),
                    new Rect(0, 0, _source.Width, _source.Height));
            rtb.Render(dv);

            // Render annotation canvas
            DrawCanvas.Measure(new System.Windows.Size(_source.Width, _source.Height));
            DrawCanvas.Arrange(new Rect(0, 0, _source.Width, _source.Height));
            rtb.Render(DrawCanvas);

            BitmapEncoder enc = dlg.FileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                ? new JpegBitmapEncoder()
                : new PngBitmapEncoder();

            enc.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = new FileStream(dlg.FileName, FileMode.Create);
            enc.Save(fs);
        }

        // ── Helper ────────────────────────────────────────────────────────────

        private static SolidColorBrush Brush(System.Windows.Media.Color c) => new(c);
    }
}
