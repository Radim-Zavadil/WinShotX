using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace WinShot
{
    public partial class PreviewWindow : Window
    {
        private readonly Bitmap _bitmap;

        // Static list so all PreviewWindows share pin state
        private static readonly List<PinnedWindow> _pins = new();

        public PreviewWindow(Bitmap bitmap)
        {
            InitializeComponent();
            _bitmap = bitmap;
            Loaded += PreviewWindow_Loaded;
        }

        private void PreviewWindow_Loaded(object sender, RoutedEventArgs e)
        {
            Thumb.Source = BitmapToSource(_bitmap);

            var wa = SystemParameters.WorkArea;

            // Start below screen, slide up
            Left = wa.Left + 12;
            double finalTop = wa.Bottom - ActualHeight - 12;
            Top = wa.Bottom + 10;

            var anim = new DoubleAnimation(wa.Bottom + 10, finalTop,
                new Duration(TimeSpan.FromMilliseconds(260)))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            BeginAnimation(TopProperty, anim);
        }

        // ─── Actions ─────────────────────────────────────────────────────────

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

        private void BtnCopy_Click(object sender, RoutedEventArgs e)
        {
            using var ms = new MemoryStream();
            _bitmap.Save(ms, ImageFormat.Png);
            ms.Seek(0, SeekOrigin.Begin);
            var src = BitmapFrame.Create(ms,
                BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            Clipboard.SetImage(src);
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "PNG Image|*.png|JPEG Image|*.jpg",
                FileName = $"screenshot_{DateTime.Now:yyyyMMdd_HHmmss}"
            };
            if (dlg.ShowDialog() == true)
            {
                var fmt = dlg.FileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                          ? ImageFormat.Jpeg : ImageFormat.Png;
                _bitmap.Save(dlg.FileName, fmt);
            }
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            Close();
            new AnnotationWindow(_bitmap).Show();
        }

        private void BtnPin_Click(object sender, RoutedEventArgs e)
        {
            var pin = new PinnedWindow(_bitmap);
            _pins.Add(pin);
            pin.Closed += (_, _) => { _pins.Remove(pin); RepositionPins(); };
            RepositionPins();
            pin.Show();
            Close();
        }

        private static void RepositionPins()
        {
            var wa = SystemParameters.WorkArea;
            double bottom = wa.Bottom - 12;
            foreach (var p in _pins)
            {
                p.Left = wa.Left + 12;
                p.Top  = bottom - p.Height;
                bottom -= p.Height + 6;
            }
        }

        // ─── Shared helper ───────────────────────────────────────────────────

        public static BitmapSource BitmapToSource(Bitmap bmp)
        {
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            ms.Seek(0, SeekOrigin.Begin);
            return BitmapFrame.Create(ms,
                BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        }
    }
}
