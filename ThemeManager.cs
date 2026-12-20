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
        ("Card", "#1A1E22", "#FFFFFF"),        // surface
        ("Hover", "#23282D", "#F0F1F3"),       // surface-2
        ("Line", "#2E343A", "#DFE1E4"),
        ("LineStrong", "#454C53", "#B9BEC3"),
        ("Fg", "#EEF0F2", "#181A1C"),          // ink
        ("Muted", "#A3AAB2", "#575C61"),       // mute
        ("Faint", "#78808A", "#6E747A"),
        ("Ink", "#0B0D0F", "#FFFFFF"),         // texto sobre Fg
        ("Accent", "#D0F466", "#D0F466"),
        ("AccentInk", "#181A1C", "#181A1C"),   // texto sobre o lima
        ("AccentSoft", "#2C3517", "#EEF9CF"),
        ("AccentText", "#D0F466", "#4F6B0E"),  // lima legível como texto (no claro, oliva)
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
    }

    /// <summary>Pincel do tema pelo nome (para código que pinta gráficos).</summary>
    public static Brush B(string key) => (Brush)Application.Current.Resources[key];

    /// <summary>Cor de status por fração usada (0..1): ok até <paramref name="warn"/>, alerta até <paramref name="danger"/>, perigo acima.</summary>
    public static Brush Level(double frac, double warn = 0.75, double danger = 0.9)
        => B(frac >= danger ? "Danger" : frac >= warn ? "Warn" : "Ok");
}
