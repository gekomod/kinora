using System.Text;

namespace Kinora.Mock;

/// <summary>Film testowy w formacie Y4M: nie wymaga żadnego kodera.</summary>
public static class TestVideo
{
    public static byte[] Create(int seconds, int width = 160, int height = 90, int fps = 10)
    {
        var output = new MemoryStream();
        output.Write(Encoding.ASCII.GetBytes($"YUV4MPEG2 W{width} H{height} F{fps}:1 Ip A1:1 C420jpeg\n"));
        var frame = new byte[width * height + 2 * ((width + 1) / 2) * ((height + 1) / 2)];
        for (var n = 0; n < seconds * fps; n++)
        {
            var at = 0;
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    double dx = x - width * .5 - Math.Sin(n * .05) * width * .3, dy = y - height * .45;
                    frame[at++] = dx * dx + dy * dy < height * height * .05 ? (byte)225 : (byte)(40 + 70 * y / height + 20 * Math.Sin((x + n) * 12.0 / width));
                }
            for (var c = 0; c < 2; c++)
                for (var y = 0; y < (height + 1) / 2; y++)
                    for (var x = 0; x < (width + 1) / 2; x++) frame[at++] = (byte)(c == 0 ? 165 - 40 * y / height : 120 + 60 * x / width);
            output.Write("FRAME\n"u8);
            output.Write(frame);
        }
        return output.ToArray();
    }
}
