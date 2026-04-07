using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace WinShot
{
    public enum CaptureMode { Area, Scrolling }

    public partial class CaptureOverlay : Window
    {
        private readonly CaptureMode _mode;
        private System.Windows.Point _startPoint;
        private bool _isDragging;
        private System.Windows.Rect _selection;
        private bool _captureStarted;

        // Scroll capture
        private readonly List<Bitmap> _frames = new();
        private DispatcherTimer? _scrollTimer;
        private Bitmap? _lastFrame;

        public CaptureOverlay(CaptureMode mode)
        {
            InitializeComponent();
            _mode = mode;
            Loaded += CaptureOverlay_Loaded;
        }

        private void CaptureOverlay_Loaded(object sender, RoutedEventArgs e)
        {
            // Cover all monitors
            Left   = SystemParameters.VirtualScreenLeft;
            Top    = SystemParameters.VirtualScreenTop;
            Width  = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight;
            WindowState = WindowState.Normal;
        }

        // ─── Mouse interaction ───────────────────────────────────────────────

        private void Canvas_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_captureStarted) return;
            _startPoint = e.GetPosition(MainCanvas);
            _isDragging = true;
            MainCanvas.CaptureMouse();
            SelectionRect.Visibility = Visibility.Visible;
            SizeLabel.Visibility     = Visibility.Visible;
        }

        private void Canvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging) return;
            var pos = e.GetPosition(MainCanvas);
            UpdateSelection(_startPoint, pos);
        }

        private void Canvas_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging) return;
            _isDragging = false;
            MainCanvas.ReleaseMouseCapture();

            if (_selection.Width < 10 || _selection.Height < 10) { Close(); return; }

            if (_mode == CaptureMode.Area)
            {
                DoAreaCapture();
            }
            else
            {
                ShowStartCaptureButton();
            }
        }

        private void UpdateSelection(System.Windows.Point a, System.Windows.Point b)
        {
            double x = Math.Min(a.X, b.X);
            double y = Math.Min(a.Y, b.Y);
            double w = Math.Abs(b.X - a.X);
            double h = Math.Abs(b.Y - a.Y);
            _selection = new System.Windows.Rect(x, y, w, h);

            Canvas.SetLeft(SelectionRect, x);
            Canvas.SetTop(SelectionRect, y);
            SelectionRect.Width  = w;
            SelectionRect.Height = h;

            // Size label above selection
            double lblTop = y - 24;
            if (lblTop < 4) lblTop = y + 4;
            Canvas.SetLeft(SizeLabel, x);
            Canvas.SetTop(SizeLabel, lblTop);
            SizeLabelText.Text = $"{(int)w} × {(int)h}";
        }

        // ─── Area capture ────────────────────────────────────────────────────

        private void DoAreaCapture()
        {
            Hide();
            Task.Delay(120).ContinueWith(_ => Dispatcher.Invoke(() =>
            {
                var bmp = ScreenCapture.CaptureRegion(
                    (int)_selection.Left, (int)_selection.Top,
                    (int)_selection.Width, (int)_selection.Height);
                Close();
                new PreviewWindow(bmp).Show();
            }));
        }

        // ─── Scrolling capture ───────────────────────────────────────────────

        private void ShowStartCaptureButton()
        {
            // Show "Start Capture" button above the selection
            double btnLeft = _selection.Left + (_selection.Width / 2) - 65;
            double btnTop  = _selection.Top - 44;
            if (btnTop < 4) btnTop = _selection.Top + 4;

            Canvas.SetLeft(BtnStartCapture, btnLeft);
            Canvas.SetTop(BtnStartCapture, btnTop);
            BtnStartCapture.Visibility = Visibility.Visible;
            SizeLabel.Visibility       = Visibility.Collapsed;
        }

        private void BtnStartCapture_Click(object sender, RoutedEventArgs e)
        {
            _captureStarted = true;
            BtnStartCapture.Visibility = Visibility.Collapsed;

            // Lock overlay – nearly transparent so user can see content
            Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromArgb(15, 0, 0, 0));

            // Show Cancel / Done above selection
            double ctrlLeft = _selection.Left + (_selection.Width / 2) - 80;
            double ctrlTop  = _selection.Top - 50;
            if (ctrlTop < 4) ctrlTop = _selection.Top + 4;

            Canvas.SetLeft(ScrollControls, ctrlLeft);
            Canvas.SetTop(ScrollControls, ctrlTop);
            ScrollControls.Visibility = Visibility.Visible;

            // Begin capturing frames
            StartFrameCapture();
        }

        private void StartFrameCapture()
        {
            _frames.Clear();
            _scrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _scrollTimer.Tick += (_, _) =>
            {
                var frame = ScreenCapture.CaptureRegion(
                    (int)_selection.Left, (int)_selection.Top,
                    (int)_selection.Width, (int)_selection.Height);

                if (_lastFrame == null || !FramesAreSame(_lastFrame, frame))
                {
                    _frames.Add(frame);
                    _lastFrame = frame;
                }
            };
            _scrollTimer.Start();
        }

        private static bool FramesAreSame(Bitmap a, Bitmap b)
        {
            if (a.Width != b.Width || a.Height != b.Height) return false;
            int step = Math.Max(1, a.Width / 20);
            for (int y = 0; y < a.Height; y += 12)
                for (int x = 0; x < a.Width; x += step)
                    if (a.GetPixel(x, y) != b.GetPixel(x, y)) return false;
            return true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            _scrollTimer?.Stop();
            Close();
        }

        private void BtnDone_Click(object sender, RoutedEventArgs e)
        {
            _scrollTimer?.Stop();
            Hide();

            Task.Delay(100).ContinueWith(_ => Dispatcher.Invoke(() =>
            {
                Bitmap result = _frames.Count == 0
                    ? ScreenCapture.CaptureRegion(
                          (int)_selection.Left, (int)_selection.Top,
                          (int)_selection.Width, (int)_selection.Height)
                    : StitchFrames(_frames);

                Close();
                new PreviewWindow(result).Show();
            }));
        }

        // ─── Frame stitching ─────────────────────────────────────────────────

        private static Bitmap StitchFrames(List<Bitmap> frames)
        {
            if (frames.Count == 1) return frames[0];

            // Build strips: (bitmap, startY in that bitmap)
            var strips = new List<(Bitmap bmp, int startY)> { (frames[0], 0) };
            int totalHeight = frames[0].Height;

            for (int i = 1; i < frames.Count; i++)
            {
                int overlap = FindOverlap(frames[i - 1], frames[i]);
                int newRows = frames[i].Height - overlap;
                if (newRows > 0)
                {
                    strips.Add((frames[i], overlap));
                    totalHeight += newRows;
                }
            }

            var result = new Bitmap(frames[0].Width, totalHeight);
            using var g = Graphics.FromImage(result);
            int currentY = 0;

            foreach (var (bmp, startY) in strips)
            {
                int rowCount = bmp.Height - startY;
                var src = new Rectangle(0, startY, bmp.Width, rowCount);
                var dst = new Rectangle(0, currentY, bmp.Width, rowCount);
                g.DrawImage(bmp, dst, src, GraphicsUnit.Pixel);
                currentY += rowCount;
            }

            return result;
        }

        private static int FindOverlap(Bitmap prev, Bitmap curr)
        {
            int maxOverlap = Math.Min(prev.Height - 4, curr.Height - 4);
            int step = Math.Max(1, curr.Width / 16);

            for (int overlap = maxOverlap; overlap >= 4; overlap--)
            {
                bool match = true;
                int prevStartY = prev.Height - overlap;

                for (int y = 0; y < Math.Min(overlap, 30) && match; y++)
                    for (int x = 0; x < curr.Width; x += step)
                    {
                        var cp = curr.GetPixel(x, y);
                        var pp = prev.GetPixel(x, prevStartY + y);
                        if (Math.Abs(cp.R - pp.R) > 8 ||
                            Math.Abs(cp.G - pp.G) > 8 ||
                            Math.Abs(cp.B - pp.B) > 8)
                        { match = false; break; }
                    }

                if (match) return overlap;
            }
            return 0;
        }

        // ─── Keyboard ────────────────────────────────────────────────────────

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                _scrollTimer?.Stop();
                Close();
            }
        }
    }
}
