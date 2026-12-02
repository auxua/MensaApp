using Microsoft.Extensions.DependencyInjection;

namespace MensaApp
{
    public partial class App : Application
    {
        public readonly static string Version = AppInfo.VersionString;
        
        public App()
        {
            InitializeComponent();


            //MensaApp.CrashLogger.Log("Windows App constructor");
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new AppShell());
        }


        #region Settings/Config

        public const string Config_OnlyMainDishes = "Config_OnlyMainDishes";
        private const string Config_PriceGroup = "Config_PriceGroup";

        // 0 = students, 1 = university staff, 2 = external guests.
        public static int PriceGroup
        {
            get
            {
                int group = Preferences.Default.Get(Config_PriceGroup, 0);
                return group is >= 0 and <= 2 ? group : 0;
            }
            set => Preferences.Default.Set(Config_PriceGroup, value is >= 0 and <= 2 ? value : 0);
        }

        public static bool MensaActive(string name)
        {
            if (Preferences.ContainsKey(name))
            {
                string value = Preferences.Get(name, "True");
                return (value == "True");
            }
            // Fallback: Not set yet --> Set to true
            Preferences.Set(name, "True");
            return true;
        }

        public static void MensaActivate(string name)
        {
            Preferences.Set(name, "True");
        }

        public static void MensaDeactivate(string name)
        {
            Preferences.Set(name, "False");
        }

        public static bool getConfig(string name)
        {
            if (Preferences.ContainsKey(name))
            {
                string value = Preferences.Get(name, "False");
                return (value == "True");
            }
            Preferences.Set(name, "False");
            return false;
        }

        public static void setConfig(string name, bool value)
        {
            string v;
            if (value)
            {
                v = "True";
            }
            else
            {
                v = "False";
            }
            Preferences.Set(name, v);
        }


        #endregion
    }
}
