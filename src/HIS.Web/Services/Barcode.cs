using System.Text;

namespace HIS.Web.Services;

/// <summary>Mã vạch Code 128 bộ B (ký tự ASCII in được) dạng SVG, dùng cho nhãn ống bệnh phẩm</summary>
public static class Code128
{
    public static readonly string[] Patterns =
    {
        "212222","222122","222221","121223","121322","131222","122213","122312","132212","221213","221312","231212","112232","122132","122231",
        "113222","123122","123221","223211","221132","221231","213212","223112","312131","311222","321122","321221","312212","322112","322211",
        "212123","212321","232121","111323","131123","131321","112313","132113","132311","211313","231113","231311","112133","112331","132131",
        "113123","113321","133121","313121","211331","231131","213113","213311","213131","311123","311321","331121","312113","312311","332111",
        "314111","221411","431111","111224","111422","121124","121421","141122","141221","112214","112412","122114","122411","142112","142211",
        "241211","221114","413111","241112","134111","111242","121142","121241","114212","124112","124211","411212","421112","421211","212141",
        "214121","412121","111143","111341","131141","114113","114311","411113","411311","113141","114131","311141","411131","211412","211214",
        "211232","2331112"
    };

    private const int StartB = 104, Stop = 106;

    /// <summary>Dãy giá trị ký hiệu: bắt đầu, dữ liệu, số kiểm tra, kết thúc</summary>
    public static int[] Encode(string text)
    {
        if (string.IsNullOrEmpty(text) || text.Any(c => c < 32 || c > 126)) throw new ArgumentException("Code 128 B chỉ nhận ký tự ASCII in được.", nameof(text));
        var values = new List<int> { StartB };
        values.AddRange(text.Select(c => c - 32));
        var check = values.Select((v, i) => v * Math.Max(1, i)).Sum() % 103;
        values.Add(check);
        values.Add(Stop);
        return values.ToArray();
    }

    public static string Svg(string text, int height = 40)
    {
        var bars = new StringBuilder();
        var x = 10; // vùng trắng hai đầu 10 mô-đun
        foreach (var value in Encode(text))
        {
            var black = true;
            foreach (var width in Patterns[value])
            {
                var w = width - '0';
                if (black) bars.Append($"<rect x=\"{x}\" y=\"0\" width=\"{w}\" height=\"{height}\"/>");
                x += w; black = !black;
            }
        }
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {x + 10} {height}\" width=\"100%\" height=\"{height}\" preserveAspectRatio=\"none\" shape-rendering=\"crispEdges\">{bars}</svg>";
    }
}
