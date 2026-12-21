using System.Windows;
using System.Windows.Media.Animation;

namespace ResetExplode;

// Tela de Boas-Vindas: na primeira vez que o programa abre, explica o principal e pergunta
// se ele pode iniciar com o Windows. Só depois dessa resposta a tarefa de logon é criada (ou removida).
public partial class MainWindow
{
    private void InitWelcome()
    {
        bool forced = Environment.GetCommandLineArgs().Skip(1)
            .Any(a => string.Equals(a, "--boas-vindas", StringComparison.OrdinalIgnoreCase));
        if (StartupBoot.IsStartupLaunch || (_settings.WelcomeDone && !forced)) return;

        WelcomeStartup.IsChecked = _settings.StartWithWindows;
        WelcomeAutoRam.IsChecked = _settings.AutoRamClean;
        WelcomeAutoUpdate.IsChecked = _settings.AutoUpdate;
        WelcomeLogo.Source = TitleLogo.Source; // logo certo para o tema claro ou escuro

        WelcomeOverlay.Opacity = 0;
        WelcomeOverlay.Visibility = Visibility.Visible;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        WelcomeOverlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
        WelcomeShift.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
            new DoubleAnimation(24, 0, TimeSpan.FromMilliseconds(420)) { EasingFunction = ease });
    }

    private void WelcomeStart_Click(object sender, RoutedEventArgs e) => CloseWelcome();

    private void WelcomeStartupPage_Click(object sender, RoutedEventArgs e)
    {
        CloseWelcome();
        NavStartup.IsChecked = true; // tela Inicialização, onde se marca MINIMIZADO
    }

    private void CloseWelcome()
    {
        _settings.StartWithWindows = WelcomeStartup.IsChecked == true;
        _settings.AutoRamClean = WelcomeAutoRam.IsChecked == true;
        _settings.AutoUpdate = WelcomeAutoUpdate.IsChecked == true;
        _settings.WelcomeDone = true;
        _settings.Save();
        StartupBoot.SyncLogonTask(_settings.StartWithWindows);

        // Mantém as opções da tela Início iguais ao que foi escolhido aqui.
        ChkStartWindows.IsChecked = _settings.StartWithWindows;
        ChkAutoRam.IsChecked = _settings.AutoRamClean;
        ChkAutoUpdate.IsChecked = _settings.AutoUpdate;

        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(200));
        fade.Completed += (_, _) => WelcomeOverlay.Visibility = Visibility.Collapsed;
        WelcomeOverlay.BeginAnimation(OpacityProperty, fade);
    }
}
