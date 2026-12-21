using System.Windows;
using System.Windows.Media;

namespace ResetExplode;

/// <summary>
/// Paleta do design system "Painéis" (Downloads\referencias\referencias\design-systems\02-paineis):
/// escuro = tema Noturno, claro = tema Operação. Um destaque só (lima) para o item ativo, o foco e o número principal;
/// cores de dados (Data1..4) para séries de gráfico; Ok/Warn/Danger só para status.
/// O XAML usa DynamicResource, então a troca de tema vale na hora.
/// </summary>
public static class ThemeManager
{
    public static bool IsLight { get; private set; }

    private static readonly (object Key, string Dark, string Light)[] Palette =
    {
        ("Bg", "#0B0D0F", "#E9EAED"),          // mesa atrás do app
        ("Panel", "#121518", "#F4F5F7"),       // menu lateral
        ("Card", "#B8161A1E", "#C7FFFFFF"),    // cartões translúcidos: o degradê do fundo aparece através (vidro)
        ("Hover", "#23282D", "#F0F1F3"),       // surface-2
        ("Line", "#2E343A", "#DFE1E4"),
        ("LineStrong", "#454C53", "#B9BEC3"),
        ("Fg", "#EEF0F2", "#181A1C"),          // ink
        ("Muted", "#A3AAB2", "#575C61"),       // mute
        ("Faint", "#78808A", "#6E747A"),
        ("Ink", "#0B0D0F", "#FFFFFF"),         // texto sobre Fg
        ("Data2", "#5D9DFF", "#3D7BE0"),
        ("Data3", "#FF7CB5", "#D6478A"),
        ("Data4", "#F3B65C", "#C98419"),
        ("Track", "#2E343A", "#E1E3E6"),
        ("Ok", "#4CC38A", "#1F9D61"),
        ("OkSoft", "#163326", "#DDF3E8"),
        ("Warn", "#F3B65C", "#B7700B"),
        ("WarnSoft", "#3A2D14", "#FBEBD2"),
        ("Danger", "#FF7A7A", "#D93A3F"),
        ("DangerSoft", "#3A1A1C", "#FBE0E1"),
        // Vidro do menu lateral (estilo iPhone): fundo translúcido, borda clara e pílula do item ativo
        ("GlassBg", "#A6111417", "#A6FFFFFF"),
        ("GlassLine", "#22FFFFFF", "#CCFFFFFF"),
        ("GlassIcon", "#14FFFFFF", "#99FFFFFF"),
        ("PillBg", "#1CFFFFFF", "#F2FFFFFF"),
        ("ThumbBrush", "#2E343A", "#CFD3D7"),
        ("ThumbHover", "#5A626A", "#A5ABB1"),
        ("ThumbDrag", "#8A929A", "#7A8086"),
        (SystemColors.ControlBrushKey, "#0B0D0F", "#FFFFFF"),
        (SystemColors.HighlightBrushKey, "#23282D", "#F0F1F3"),
        (SystemColors.InactiveSelectionHighlightBrushKey, "#23282D", "#F0F1F3"),
    };

    public static void Apply(bool light)
    {
        IsLight = light;
        var res = Application.Current.Resources;
        foreach (var (key, dark, lightHex) in Palette)
        {
            var color = (Color)ColorConverter.ConvertFromString(light ? lightHex : dark);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            res[key] = brush;
        }

        // Brilho do vidro: faixa clara no topo do painel que some para baixo
        var sheen = new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromArgb(light ? (byte)0x99 : (byte)0x14, 255, 255, 255), 0),
                new(Color.FromArgb(0, 255, 255, 255), 0.35),
            }, 90);
        sheen.Freeze();
        res["GlassSheen"] = sheen;

        // Cor do app (escolhida nas bolinhas do trilho): destaque, texto sobre ele, fundo suave e versão legível como texto
        var a = (Color)ColorConverter.ConvertFromString(AccentHex);
        var bg = (Color)ColorConverter.ConvertFromString(light ? "#FFFFFF" : "#121518");
        double lum = (0.299 * a.R + 0.587 * a.G + 0.114 * a.B) / 255;
        Put(res, "Accent", a);
        Put(res, "AccentInk", lum > 0.55 ? Color.FromRgb(0x18, 0x1A, 0x1C) : Colors.White);
        Put(res, "AccentSoft", Mix(bg, a, light ? 0.22 : 0.2));
        Put(res, "AccentText", light && lum > 0.45 ? Mix(a, Colors.Black, 0.5) : a);
        AccentColor = a;

        // Fundo em degradê forte (como a referência): cor do app no canto de cima, verde no meio, azul embaixo à direita.
        // Os cartões e o vidro são translúcidos, então essas luzes aparecem através deles.
        res["Orb1"] = Orb(AccentHex, light ? 0x80 : 0x90);
        res["Orb2"] = Orb("#22B573", light ? 0x70 : 0xB0);
        res["Orb3"] = Orb("#2F5BFF", light ? 0x78 : 0xC8);
    }

    /// <summary>Cor do app em hex (as bolinhas do trilho trocam). Padrão: lima do DS.</summary>
    public static string AccentHex { get; set; } = "#D0F466";
    public static Color AccentColor { get; private set; } = Color.FromRgb(0xD0, 0xF4, 0x66);

    /// <summary>Cores oferecidas nas bolinhas do trilho.</summary>
    public static readonly (string Hex, string Name)[] Accents =
    {
        ("#D0F466", "Lima"), ("#FF8A3D", "Laranja"), ("#5D9DFF", "Azul"),
        ("#FF7CB5", "Rosa"), ("#A98BFF", "Roxo"), ("#4CC38A", "Verde"),
    };

    private static void Put(ResourceDictionary res, string key, Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        res[key] = b;
    }

    private static Color Mix(Color x, Color y, double t)
        => Color.FromRgb((byte)(x.R + (y.R - x.R) * t), (byte)(x.G + (y.G - x.G) * t), (byte)(x.B + (y.B - x.B) * t));

    private static Brush Orb(string hex, int alpha)
    {
        var c = (Color)ColorConverter.ConvertFromString(hex);
        var b = new RadialGradientBrush(new GradientStopCollection
        {
            new(Color.FromArgb((byte)alpha, c.R, c.G, c.B), 0),
            new(Color.FromArgb((byte)(alpha * 0.55), c.R, c.G, c.B), 0.45),
            new(Color.FromArgb(0, c.R, c.G, c.B), 1),
        });
        b.Freeze();
        return b;
    }

    /// <summary>Pincel do tema pelo nome (para código que pinta gráficos).</summary>
    public static Brush B(string key) => (Brush)Application.Current.Resources[key];

    /// <summary>Cor de status por fração usada (0..1): ok até <paramref name="warn"/>, alerta até <paramref name="danger"/>, perigo acima.</summary>
    public static Brush Level(double frac, double warn = 0.75, double danger = 0.9)
        => B(frac >= danger ? "Danger" : frac >= warn ? "Warn" : "Ok");
}
