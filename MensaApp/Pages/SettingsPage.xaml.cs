namespace MensaApp.Pages;

public partial class SettingsPage : ContentPage
{
	public SettingsPage(SettingsPageModel model)
	{
		InitializeComponent();
		BindingContext = model;
        ThemeSegmentedControl.SelectedIndex = Application.Current!.UserAppTheme switch
        {
            AppTheme.Light => 0,
            AppTheme.Dark => 2,
            _ => 1
        };
    }

    private void ThemeSegmentedControl_SelectionChanged(object? sender, Syncfusion.Maui.Toolkit.SegmentedControl.SelectionChangedEventArgs e)
    {
        Application.Current!.UserAppTheme = e.NewIndex switch
        {
            0 => AppTheme.Light,
            2 => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };
    }
}
