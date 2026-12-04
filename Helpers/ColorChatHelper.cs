using System.Security.Cryptography;
using System.Text;
using Avalonia.Media;

namespace NØTRACE.Helpers;

public static class ColorChatHelper
{
    public static IBrush GetColorByAutor(string value)
    {
        if (string.IsNullOrEmpty(value))
            return Brushes.Gray;

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));

        byte r = hash[0];
        byte g = hash[1];
        byte b = hash[2];

        return new SolidColorBrush(Color.FromRgb(r, g, b));
    }
}