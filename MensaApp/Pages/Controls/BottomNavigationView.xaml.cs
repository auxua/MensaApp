namespace MensaApp.Pages.Controls;

public partial class BottomNavigationView : ContentView
{
    public static readonly BindableProperty SelectedRouteProperty = BindableProperty.Create(
        nameof(SelectedRoute), typeof(string), typeof(BottomNavigationView), "main",
        propertyChanged: (bindable, _, _) => ((BottomNavigationView)bindable).UpdateSelection());

    public string SelectedRoute
    {
        get => (string)GetValue(SelectedRouteProperty);
        set => SetValue(SelectedRouteProperty, value);
    }

    public BottomNavigationView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            Application.Current!.RequestedThemeChanged += OnRequestedThemeChanged;
            UpdateSelection();
        };
        Unloaded += (_, _) => Application.Current!.RequestedThemeChanged -= OnRequestedThemeChanged;
        UpdateSelection();
    }

    private void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e) => UpdateSelection();

    private void UpdateSelection()
    {
        if (MensaButton is null)
            return;

        SetSelected(MensaButton, SelectedRoute == "main");
        SetSelected(SettingsButton, SelectedRoute == "settings");
        SetSelected(InfoButton, SelectedRoute == "about");
    }

    private static void SetSelected(Button button, bool selected)
    {
        var resources = Application.Current!.Resources;
        bool light = Application.Current.RequestedTheme == AppTheme.Light;
        button.BackgroundColor = selected
            ? (Color)resources[light ? "GlowLightSelected" : "GlowDarkSelected"]
            : Colors.Transparent;
        button.TextColor = (Color)resources[light
            ? selected ? "GlowLightApricot" : "GlowLightMuted"
            : selected ? "GlowApricot" : "GlowMuted"];
        if (button.ImageSource is FontImageSource icon)
            icon.Color = button.TextColor;
    }

    private async void NavigationButton_Clicked(object sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: string route } || route == SelectedRoute)
            return;

        await Shell.Current.GoToAsync($"//{route}");
    }
}
