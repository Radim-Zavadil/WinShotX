using System.Drawing;
using System.Drawing.Imaging;
using System.Windows;

namespace WinShot
{
    public static class ScreenCapture
    {
        public static Bitmap CaptureFullscreen()
        {
            int x = (int)SystemParameters.VirtualScreenLeft;
            int y = (int)SystemParameters.VirtualScreenTop;
            int width = (int)SystemParameters.VirtualScreenWidth;
            int height = (int)SystemParameters.VirtualScreenHeight;
            return CaptureRegion(x, y, width, height);
        }

        public static Bitmap CaptureRegion(int x, int y, int width, int height)
        {
            if (width <= 0) width = 1;
            if (height <= 0) height = 1;

            var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.CopyFromScreen(x, y, 0, 0, new System.Drawing.Size(width, height));
            return bmp;
        }
    }
}
