#nullable disable

using Microsoft.Win32;
using System;
using System.Windows;

namespace InstrumentBridge.GUI.Themes
{
    public class ThemeManager
    {
        public event Action<string> ThemeChanged = null;

        /// <summary>
        /// Raised after the Dark/Light token dictionary has been swapped, including when
        /// Windows changes its app theme while "System" is selected. The argument is the
        /// effective theme ("Dark" or "Light"). Use it to refresh anything that cannot use
        /// DynamicResource (e.g. ScottPlot colors).
        /// </summary>
        public static event Action<string> ThemeApplied = null;

        private const string LightTheme = "/InstrumentBridge.GUI;component/Themes/Light.xaml";
        private const string DarkTheme = "/InstrumentBridge.GUI;component/Themes/Dark.xaml";
        private static bool _listeningForSystemTheme;

        public static string SelectedTheme { get; private set; } = "Dark";
        public static bool IsDark { get; private set; } = true;

        public static void Apply(string theme)
        {
            switch(theme)
            {
                case "Dark":
                    SelectedTheme = "Dark";
                    break;
                    
                case "Light":
                    SelectedTheme = "Light";
                    break;
                    
                case "System":
                    SelectedTheme = "System";
                    break;
            } 

            ApplyThemeResources(SelectedTheme == "System" ? GetSystemThemeName() : SelectedTheme);
            ListenForSystemTheme(SelectedTheme == "System");
        }

        public void ChangeTheme(string theme)
        {
            Apply(theme);
            ThemeChanged?.Invoke(SelectedTheme);
        }

        private static void ApplyThemeResources(string theme)
        {
            IsDark = theme == "Dark";

            var mergedDictionaries = Application.Current.Resources.MergedDictionaries;
            var themeIndex = -1;

            for (var i = 0; i < mergedDictionaries.Count; i++)
            {
                var source = mergedDictionaries[i].Source?.OriginalString;
                if (source?.EndsWith("/Themes/Dark.xaml", StringComparison.OrdinalIgnoreCase) == true
                    || source?.EndsWith("/Themes/Light.xaml", StringComparison.OrdinalIgnoreCase) == true)
                {
                    themeIndex = i;
                    break;
                }
            }

            var sourceUri = new Uri(theme == "Dark" ? DarkTheme : LightTheme, UriKind.Relative);
            var newDictionary = new ResourceDictionary { Source = sourceUri };

            if (themeIndex >= 0)
                mergedDictionaries[themeIndex] = newDictionary;
            else
                mergedDictionaries.Add(newDictionary);

            ThemeApplied?.Invoke(theme);
        }

        private static void ListenForSystemTheme(bool listen)
        {
            if (listen == _listeningForSystemTheme)
                return;

            if (listen)
                SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            else
                SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;

            _listeningForSystemTheme = listen;
        }

        private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (SelectedTheme != "System" || e.Category != UserPreferenceCategory.General)
                return;

            System.Windows.Application.Current?.Dispatcher.BeginInvoke(
                new Action(() => ApplyThemeResources(GetSystemThemeName())));
        }

        private static string GetSystemThemeName()
        {
            try
            {
                var appsUseLightTheme = Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme",
                    0);

                return appsUseLightTheme is int value && value != 0 ? "Light" : "Dark";
            }
            catch
            {
                return "Dark";
            }
        }
    }
}
