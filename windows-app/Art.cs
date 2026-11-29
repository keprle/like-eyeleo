using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WangYuan
{
    internal static class Art
    {
        internal static readonly string[] Names = { "新海天", "喵都", "希亚", "学姐" };
        private static readonly string[] Keys = { "Sora", "Miyako", "Shia", "Senpai" };
        private static readonly string[] Tints = { "#F2EAFA", "#F0F0F9", "#F8EDDF", "#EAF3EF" };
        private static readonly BitmapSource[] Portraits = new BitmapSource[Keys.Length];
        private static BitmapSource sunset;
        private static BitmapSource courtyard;
        private static BitmapSource group;

        internal static Image Portrait(int character, double height)
        {
            if (character == Preferences.RandomCharacter)
            {
                if (group == null)
                {
                    var original = Load("Group", 460);
                    group = Adjust(new CroppedBitmap(original,
                        new Int32Rect(4, 4, original.PixelWidth - 8, original.PixelHeight - 8)));
                }
                return PortraitImage(group, height);
            }
            if (Portraits[character] == null)
                Portraits[character] = Adjust(Load(Keys[character], 580));
            return PortraitImage(Portraits[character], height);
        }

        private static Image PortraitImage(BitmapSource image, double height)
        {
            return new Image
            {
                Source = image, Height = height, Stretch = Stretch.Uniform,
                IsHitTestVisible = false, Focusable = false
            };
        }

        internal static Brush Tint(int character) { return Ui.Brush(Tints[Math.Max(0, character)]); }

        internal static BitmapSource Sunset()
        {
            if (sunset == null) sunset = Adjust(Load("Sunset", 0), .68, .72);
            return sunset;
        }

        internal static BitmapSource Courtyard()
        {
            if (courtyard == null) courtyard = Adjust(Load("Courtyard", 1000), .66, 1.02, .93);
            return courtyard;
        }

        private static BitmapSource Load(string name, int decodeHeight)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelHeight = decodeHeight;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();
                return image;
            }
        }

        private static BitmapSource Adjust(BitmapSource image, double? saturation = null, double brightness = 1, double contrast = 1)
        {
            var source = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            int stride = source.PixelWidth * 4;
            var pixels = new byte[stride * source.PixelHeight];
            source.CopyPixels(pixels, stride, 0);
            for (int index = 0; index < pixels.Length; index += 4)
            {
                if (saturation.HasValue)
                {
                    double luminance = .213 * pixels[index + 2] + .715 * pixels[index + 1] + .072 * pixels[index];
                    for (int channel = 0; channel < 3; channel++)
                    {
                        double toned = brightness * (saturation.Value * pixels[index + channel] + (1 - saturation.Value) * luminance);
                        pixels[index + channel] = (byte)Math.Max(0, Math.Min(255, contrast * (toned - 127.5) + 127.5));
                    }
                    continue;
                }
                int darkest = Math.Min(pixels[index], Math.Min(pixels[index + 1], pixels[index + 2]));
                if (darkest < 214) continue;
                // Remove the light matte while preserving its original appearance over white.
                double opacity = (255 - darkest) / 41.0;
                if (opacity > 0)
                    for (int channel = 0; channel < 3; channel++)
                        pixels[index + channel] = (byte)(255 - (255 - pixels[index + channel]) / opacity);
                pixels[index + 3] = (byte)(pixels[index + 3] * opacity);
            }
            var result = BitmapSource.Create(source.PixelWidth, source.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            result.Freeze();
            return result;
        }
    }
}
