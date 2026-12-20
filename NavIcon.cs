using System.Windows;

namespace ResetExplode;

/// <summary>Ícone (glifo do Segoe Fluent Icons) de um item do menu lateral: &lt;RadioButton local:Nav.Icon="&amp;#xE80F;"/&gt;.</summary>
public static class Nav
{
    public static readonly DependencyProperty IconProperty =
        DependencyProperty.RegisterAttached("Icon", typeof(string), typeof(Nav), new PropertyMetadata(""));

    public static string GetIcon(DependencyObject o) => (string)o.GetValue(IconProperty);
    public static void SetIcon(DependencyObject o, string v) => o.SetValue(IconProperty, v);
}
