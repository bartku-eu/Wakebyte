using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Wakebyte.Services;
using Avalonia.Input;
using Avalonia.VisualTree;
using System.Linq;
namespace Wakebyte;

internal static class Dialogs
{
    internal static void CloseOnEscape(Window window, Func<bool>? canClose = null)
    {
        window.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            var combo = window.GetVisualDescendants().OfType<ComboBox>().FirstOrDefault(x => x.IsDropDownOpen);
            if (combo is not null) { combo.IsDropDownOpen = false; e.Handled = true; return; }
            if (canClose?.Invoke() == false) return;
            window.Close(); e.Handled = true;
        };
    }
    internal static ScrollViewer Scroll(Control content)
    {
        var scroll = new ScrollViewer { Content = content, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        scroll.Classes.Add("quiet"); QuietScrolling.Attach(scroll); return scroll;
    }
    internal static Grid Layout(Control heading, Control body, Control footer)
    {
        var layout = new Grid { Margin = new Thickness(22, 18), RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        heading.Margin = new Thickness(0, 0, 14, 14); body.Margin = new Thickness(0, 0, 0, 14);
        layout.Children.Add(heading); Grid.SetRow(body, 1); layout.Children.Add(body); Grid.SetRow(footer, 2); layout.Children.Add(footer); return layout;
    }
    internal static async Task<bool> Confirm(Window owner, string title, string message, string accept, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var dialog = new Window { Title = title, Width = 540, Height = 460, MinWidth = 320, MinHeight = 280, CanResize = true, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var yes = new Button { Content = accept }; yes.Classes.Add("primary"); var no = new Button { Content = L.T("anuluj") };
        yes.Click += (_, _) => dialog.Close(true); no.Click += (_, _) => dialog.Close(false);
        var footer = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Children = { no, yes } }; no.Margin = new Thickness(0, 0, 10, 0);
        dialog.Content = Layout(new TextBlock { Text = title, FontSize = 23, FontWeight = FontWeight.SemiBold }, Scroll(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 10, 0) }), footer);
        WindowBar.Decorate(dialog);
        using var registration = ct.Register(() => Dispatcher.UIThread.Post(() => dialog.Close(false)));
        return await dialog.ShowDialog<bool>(owner);
    }
    internal static async Task Info(Window owner, string title, string message)
    {
        var dialog = new Window { Title = title, Width = 620, Height = 420, MinWidth = 320, MinHeight = 260, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var close = new Button { Content = L.T("zamknij"), HorizontalAlignment = HorizontalAlignment.Right }; close.Click += (_, _) => dialog.Close();
        dialog.Content = Layout(new TextBlock { Text = title, FontSize = 23, FontWeight = FontWeight.SemiBold }, Scroll(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 10, 0) }), close);
        WindowBar.Decorate(dialog); CloseOnEscape(dialog); await dialog.ShowDialog(owner);
    }
}
internal sealed class SshLogin : Window
{
    internal SshLogin(Computer computer, SavedSecret? saved, bool vaultAvailable, bool allowRemember, bool needsSudoPassword)
    {
        Title = L.T("logowanie_ssh"); Width = 540; Height = 650; MinWidth = 360; MinHeight = 320; CanResize = true; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var user = new TextBox { Text = saved?.User ?? computer.User, PlaceholderText = L.T("nazwa_uzytkownika") };
        var password = new TextBox { Text = saved?.Secret ?? "", PasswordChar = '●', PlaceholderText = computer.Auth == "Klucz SSH" ? L.T("haslo_klucza_opcjonalnie") : L.T("haslo") };
        var sudo = new TextBox { PasswordChar = '●', PlaceholderText = L.T("haslo_konta_do_sudo"), IsVisible = needsSudoPassword };
        var rememberUser = new CheckBox { Content = L.T("zapamietaj_uzytkownika"), IsChecked = computer.RememberUser, IsEnabled = allowRemember };
        var remember = new CheckBox { Content = computer.Auth == "Klucz SSH" ? L.T("zapamietaj_haslo_klucza_w_magazynie_systemowym") : L.T("zapamietaj_haslo_w_magazynie_systemowym_opcjonalnie"), IsChecked = computer.RememberSecret && allowRemember, IsEnabled = vaultAvailable && allowRemember };
        var error = new TextBlock { Classes = { "danger" }, TextWrapping = TextWrapping.Wrap };
        var next = new Button { Content = L.T("polacz") }; next.Classes.Add("primary");
        var cancel = new Button { Content = L.T("anuluj"), Margin = new Thickness(0,0,10,0) };
        next.Click += (_, _) => {
            if (string.IsNullOrWhiteSpace(user.Text) || (computer.Auth != "Klucz SSH" && string.IsNullOrEmpty(password.Text)) || (needsSudoPassword && string.IsNullOrEmpty(sudo.Text))) { error.Text = L.T("uzupelnij_wymagane_dane_logowania"); return; }
            if (user.Text.Contains('\r') || user.Text.Contains('\n') || (needsSudoPassword && (sudo.Text!.Contains('\n') || sudo.Text.Contains('\r')))) { error.Text = L.T("dane_nie_moga_zawierac_znakow_nowej_linii"); return; }
            Close(new LoginCredentials(user.Text.Trim(), password.Text ?? "", rememberUser.IsChecked == true && allowRemember, remember.IsChecked == true && allowRemember && vaultAvailable, sudo.Text ?? ""));
        };
        cancel.Click += (_, _) => Close();
        Closed += (_, _) => { password.Text = ""; sudo.Text = ""; };
        var content = new StackPanel { Spacing = 12, Margin = new Thickness(0,0,10,0), Children = {
            new TextBlock { Text = $"{computer.Name} · {computer.EffectiveSshHost}:{computer.SshPort}", Classes = { "muted" } },
            new TextBlock { Text = L.T("uzytkownik") }, user,
            new TextBlock { Text = computer.Auth == "Klucz SSH" ? L.F("klucz", computer.KeyPath) : L.T("haslo") }, password,
            new TextBlock { Text = L.T("haslo_sudo_tylko_na_te_operacje"), IsVisible = needsSudoPassword }, sudo, rememberUser, remember,
            new TextBlock { Text = !allowRemember ? L.T("zapisz_komputer_przed_zapamietaniem_danych_logowania") : vaultAvailable ? L.T("bez_zaznaczenia_opcji_haslo_pozostaje_tylko_w_pamieci_biezacej_o") : L.T("magazyn_poswiadczen_niedostepny_logowanie_bez_zapamietywania_poz"), Classes = { "muted" } }, error
        } };
        var footer = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, next } };
        Content = Dialogs.Layout(new TextBlock { Text = Title, FontSize = 25, FontWeight = FontWeight.SemiBold }, Dialogs.Scroll(content), footer); WindowBar.Decorate(this);
    }
}
