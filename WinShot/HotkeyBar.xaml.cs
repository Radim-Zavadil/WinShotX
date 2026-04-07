using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace WinShot
{
    public partial class HotkeyBar : Window
    {
        public HotkeyBar()
        {
            InitializeComponent();
            Loaded += HotkeyBar_Loaded;
        }

        private void HotkeyBar_Loaded(object sender, RoutedEventArgs e)
        {
            // Center at top of primary screen
            var workArea = SystemParameters.WorkArea;
            Left = workArea.Left + (workArea.Width - ActualWidth) / 2;
            Top = workArea.Top + 60;
        }

        private void BtnArea_Click(object sender, RoutedEventArgs e)
        {
            Close();
            var overlay = new CaptureOverlay(CaptureMode.Area);
            overlay.Show();
        }

        private void BtnFullscreen_Click(object sender, RoutedEventArgs e)
        {
            Close();
            Task.Delay(200).ContinueWith(_ =>
            {
                Dispatcher.Invoke(() =>
                {
                    var bmp = ScreenCapture.CaptureFullscreen();
                    var preview = new PreviewWindow(bmp);
                    preview.Show();
                });
            });
        }

        private void BtnScrolling_Click(object sender, RoutedEventArgs e)
        {
            Close();
            var overlay = new CaptureOverlay(CaptureMode.Scrolling);
            overlay.Show();
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) Close();
        }
    }
}
