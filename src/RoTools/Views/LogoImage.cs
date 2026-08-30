using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace RoTools.Views;

/// <summary>
/// Draws the logo at exactly the pixel size the display asks for.
///
/// The artwork masters are far larger than the 38 px and 76 px the app draws
/// them at, and the default sampler makes that reduction look crunchy. Scaling
/// once, up front, with <see cref="BitmapInterpolationMode.HighQuality"/> and
/// then blitting 1:1 keeps the logo clean at any DPI.
/// </summary>
internal static class LogoImage
{
    public static void Apply(Image? image, string assetUri, double logicalHeight)
    {
        if (image is null) return;

        void Rescale()
        {
            try
            {
                var scaling = TopLevel.GetTopLevel(image)?.RenderScaling ?? 1.0;
                if (scaling <= 0) scaling = 1.0;

                using var stream = AssetLoader.Open(new Uri(assetUri));
                using var source = new Bitmap(stream);

                var height = (int)Math.Round(logicalHeight * scaling);
                var width = (int)Math.Round(height * source.Size.Width / source.Size.Height);
                if (height <= 0 || width <= 0) return;

                image.Source = source.CreateScaledBitmap(
                    new PixelSize(width, height), BitmapInterpolationMode.HighQuality);
            }
            catch (Exception)
            {
                // Keep whatever the XAML already set; a blurry logo beats a crash.
            }
        }

        // Fires once the control has a visual root, which is the first moment
        // the display scaling is knowable.
        image.AttachedToVisualTree += (_, _) => Rescale();
    }
}
