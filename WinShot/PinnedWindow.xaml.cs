using System.Drawing;
using System.Windows;
using System.Windows.Input;

namespace WinShot
{
    public partial class PinnedWindow : Window
    {
        public PinnedWindow(Bitmap bitmap)
        {
            InitializeComponent();
            PinnedImage.Source = PreviewWindow.BitmapToSource(bitmap);

            // Size proportionally, max 300px wide
            double ratio = (double)bitmap.Height / bitmap.Width;
            Width  = 300;
            Height = 300 * ratio + 12;

            MouseLeftButtonDown += Window_DragStart;
        }

        private void Window_DragStart(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left) DragMove();
        }

        private void Window_MouseEnter(object sender, MouseEventArgs e)
            => BtnUnpin.Visibility = Visibility.Visible;

        private void Window_MouseLeave(object sender, MouseEventArgs e)
            => BtnUnpin.Visibility = Visibility.Collapsed;

        private void BtnUnpin_Click(object sender, RoutedEventArgs e) => Close();
    }
}
