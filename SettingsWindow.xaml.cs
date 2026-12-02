using System.Windows;
using System.Windows.Input;
using DeskPetHub.Models;
using DeskPetHub.Rendering;
using DeskPetHub.Services;

namespace DeskPetHub;

public partial class SettingsWindow : Window
{
    private readonly SpriteBank _sprites;
    private PetSettings _settings;
    private PetTheme _viewingTheme;
    private bool _suppressEvents;

    public event Action<PetTheme, PetSlot>? SelectionChanged;
    public event Action<double>? ScaleChanged;
    public event Action<double>? OpacityChanged;
    public event Action<bool>? DeskPropsChanged;
    public event Action<bool>? EasterEggSettingChanged;
    public event Action<bool>? TopmostChanged;
    public event Action<bool>? ClickThroughChanged;
    public event Action? TriggerEasterEggRequested;
    public event Action? ResetPositionRequested;
    public event Action? ExitAppRequested;

    public SettingsWindow(SpriteBank sprites, PetSettings settings)
    {
        InitializeComponent();
        _sprites = sprites;
        _settings = settings;
        _viewingTheme = settings.Theme;
        SyncFromSettings(settings);
    }

    public void SyncFromSettings(PetSettings settings)
    {
        _settings = settings;
        _viewingTheme = settings.Theme;
        _suppressEvents = true;
        try
        {
            SliderScale.Value = settings.Scale;
            TxtScaleVal.Text = $"{Math.Round(settings.Scale * 100)}%";
            SliderOpacity.Value = settings.Opacity;
            TxtOpacityVal.Text = $"{Math.Round(settings.Opacity * 100)}%";
            ChkDeskProps.IsChecked = settings.ShowDeskProps;
            ChkEasterEgg.IsChecked = settings.ShowTrioEasterEgg;
            ChkTopmost.IsChecked = settings.AlwaysOnTop;
            ChkClickThrough.IsChecked = settings.ClickThrough;
            ChkAutoStart.IsChecked = SettingsStore.IsAutoStartEnabled();
            RefreshThemeTabAndCards();
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    private void RefreshThemeTabAndCards()
    {
        TabTomJerry.Tag = _viewingTheme == PetTheme.TomAndJerry ? "Active" : null;
        TabFriends.Tag = _viewingTheme == PetTheme.Friends ? "Active" : null;
        TabHarryPotter.Tag = _viewingTheme == PetTheme.HarryPotter ? "Active" : null;

        ImgSlot0.Source = _sprites.GetAvatar(PetCatalog.GetAvatarResourceKey(_viewingTheme, PetSlot.Char1));
        ImgSlot1.Source = _sprites.GetAvatar(PetCatalog.GetAvatarResourceKey(_viewingTheme, PetSlot.Char2));
        ImgSlot2.Source = _sprites.GetAvatar(PetCatalog.GetAvatarResourceKey(_viewingTheme, PetSlot.Char3));
        ImgSlot3.Source = _sprites.GetAvatar(PetCatalog.GetAvatarResourceKey(_viewingTheme, PetSlot.Trio));

        TxtSlot0.Text = PetCatalog.GetDisplayName(_viewingTheme, PetSlot.Char1);
        TxtSlot1.Text = PetCatalog.GetDisplayName(_viewingTheme, PetSlot.Char2);
        TxtSlot2.Text = PetCatalog.GetDisplayName(_viewingTheme, PetSlot.Char3);
        TxtSlot3.Text = PetCatalog.GetDisplayName(_viewingTheme, PetSlot.Trio);

        bool isActiveTheme = _settings.Theme == _viewingTheme;
        CardSlot0.Tag = isActiveTheme && _settings.Slot == PetSlot.Char1 ? "Active" : null;
        CardSlot1.Tag = isActiveTheme && _settings.Slot == PetSlot.Char2 ? "Active" : null;
        CardSlot2.Tag = isActiveTheme && _settings.Slot == PetSlot.Char3 ? "Active" : null;
        CardSlot3.Tag = isActiveTheme && _settings.Slot == PetSlot.Trio ? "Active" : null;
    }

    private void SelectCard(PetSlot slot)
    {
        _settings.Theme = _viewingTheme;
        _settings.Slot = slot;
        RefreshThemeTabAndCards();
        SelectionChanged?.Invoke(_viewingTheme, slot);
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void TabTomJerry_Click(object sender, RoutedEventArgs e) { _viewingTheme = PetTheme.TomAndJerry; RefreshThemeTabAndCards(); }
    private void TabFriends_Click(object sender, RoutedEventArgs e) { _viewingTheme = PetTheme.Friends; RefreshThemeTabAndCards(); }
    private void TabHarryPotter_Click(object sender, RoutedEventArgs e) { _viewingTheme = PetTheme.HarryPotter; RefreshThemeTabAndCards(); }

    private void CardSlot0_Click(object sender, RoutedEventArgs e) => SelectCard(PetSlot.Char1);
    private void CardSlot1_Click(object sender, RoutedEventArgs e) => SelectCard(PetSlot.Char2);
    private void CardSlot2_Click(object sender, RoutedEventArgs e) => SelectCard(PetSlot.Char3);
    private void CardSlot3_Click(object sender, RoutedEventArgs e) => SelectCard(PetSlot.Trio);

    private void SliderScale_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents || TxtScaleVal == null) return;
        TxtScaleVal.Text = $"{Math.Round(e.NewValue * 100)}%";
        ScaleChanged?.Invoke(e.NewValue);
    }

    private void BtnScale80_Click(object sender, RoutedEventArgs e) => SliderScale.Value = 0.80;
    private void BtnScale100_Click(object sender, RoutedEventArgs e) => SliderScale.Value = 1.00;
    private void BtnScale125_Click(object sender, RoutedEventArgs e) => SliderScale.Value = 1.25;

    private void SliderOpacity_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents || TxtOpacityVal == null) return;
        TxtOpacityVal.Text = $"{Math.Round(e.NewValue * 100)}%";
        OpacityChanged?.Invoke(e.NewValue);
    }

    private void ChkDeskProps_Click(object sender, RoutedEventArgs e) => DeskPropsChanged?.Invoke(ChkDeskProps.IsChecked == true);
    private void ChkEasterEgg_Click(object sender, RoutedEventArgs e) => EasterEggSettingChanged?.Invoke(ChkEasterEgg.IsChecked == true);
    private void ChkTopmost_Click(object sender, RoutedEventArgs e) => TopmostChanged?.Invoke(ChkTopmost.IsChecked == true);
    private void ChkClickThrough_Click(object sender, RoutedEventArgs e) => ClickThroughChanged?.Invoke(ChkClickThrough.IsChecked == true);
    private void ChkAutoStart_Click(object sender, RoutedEventArgs e) => SettingsStore.SetAutoStart(ChkAutoStart.IsChecked == true);

    private void BtnEasterEgg_Click(object sender, RoutedEventArgs e) => TriggerEasterEggRequested?.Invoke();
    private void BtnResetPos_Click(object sender, RoutedEventArgs e) => ResetPositionRequested?.Invoke();
    private void BtnExit_Click(object sender, RoutedEventArgs e) => ExitAppRequested?.Invoke();
    private void BtnClose_Click(object sender, RoutedEventArgs e) => Hide();
}
