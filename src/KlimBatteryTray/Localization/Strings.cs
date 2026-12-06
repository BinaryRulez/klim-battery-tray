using System;
using System.Collections.Generic;
using System.Globalization;
using KlimBatteryTray.Config;

namespace KlimBatteryTray.Localization
{
    /// <summary>
    /// User interface texts in English and French.
    /// The language follows Windows by default and can be forced from the tray menu.
    /// To add a language: add a dictionary below and an entry in <see cref="Supported"/>.
    /// </summary>
    internal static class Strings
    {
        /// <summary>Language code → native display name.</summary>
        public static readonly IReadOnlyList<KeyValuePair<string, string>> Supported = new[]
        {
            new KeyValuePair<string, string>("en", "English"),
            new KeyValuePair<string, string>("fr", "Français"),
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            ["menu.version"] = "{0} v{1}",
            ["menu.test"] = " (test)",
            ["menu.refresh"] = "Refresh now",
            ["menu.interval"] = "Refresh interval: {0} s…",
            ["menu.language"] = "Language",
            ["menu.language.system"] = "System default ({0})",
            ["menu.update.check"] = "Check for updates",
            ["menu.update.install"] = "Install update v{0}",
            ["menu.update.auto"] = "Check for updates automatically",
            ["menu.diagnostic"] = "Diagnostic…",
            ["menu.config"] = "Open configuration file",
            ["menu.about"] = "Project page (GitHub)",
            ["menu.quit"] = "Quit (and don't start with Windows)",
            ["menu.quit.test"] = "Quit (test)",

            ["status.level"] = "KLIM Blaze Pro: {0} %",
            ["status.charging"] = " (charging)",
            ["status.stale"] = " (last known)",
            ["status.updated"] = "Updated {0:t}",
            ["status.unknown"] = "KLIM Blaze Pro: battery unknown",
            ["status.unknown.hint"] = "Right-click > Diagnostic",
            ["source.demo"] = "demo",
            ["source.simulation"] = "simulation",

            ["interval.title"] = "Refresh interval",
            ["interval.label"] = "Refresh interval (seconds):",
            ["interval.hint"] = "Whole number between {0} and {1}.",
            ["interval.invalid"] = "“{0}” is not valid.\nEnter a whole number of seconds between {1} and {2}.",
            ["button.ok"] = "OK",
            ["button.cancel"] = "Cancel",

            ["balloon.installed"] = "{0} is installed and runs here. It starts with Windows.",
            ["balloon.updated"] = "Updated to version {0}.",
            ["update.available"] = "Version {0} is available. Right-click > Install update.",
            ["update.none"] = "You have the latest version ({0}).",
            ["update.failed"] = "Update check failed: {0}",
            ["update.downloading"] = "Downloading version {0}…",
            ["update.badchecksum"] = "The downloaded file is corrupted (checksum mismatch). Update cancelled.",
            ["update.installfailed"] = "Update failed: {0}",

            ["install.failed"] = "Installation failed:\n{0}",
            ["uninstall.done"] = "{0} has been uninstalled.",
            ["uninstall.failed"] = "Uninstallation failed:\n{0}",
            ["error.unexpected"] = "Unexpected error:\n{0}\n\nDetails are in {1}",
            ["diagnostic.failed"] = "Diagnostic failed: {0}",
        };

        private static readonly Dictionary<string, string> Fr = new Dictionary<string, string>
        {
            ["menu.version"] = "{0} v{1}",
            ["menu.test"] = " (test)",
            ["menu.refresh"] = "Actualiser maintenant",
            ["menu.interval"] = "Délai d'actualisation : {0} s…",
            ["menu.language"] = "Langue",
            ["menu.language.system"] = "Langue du système ({0})",
            ["menu.update.check"] = "Rechercher une mise à jour",
            ["menu.update.install"] = "Installer la mise à jour v{0}",
            ["menu.update.auto"] = "Rechercher les mises à jour automatiquement",
            ["menu.diagnostic"] = "Diagnostic…",
            ["menu.config"] = "Ouvrir le fichier de configuration",
            ["menu.about"] = "Page du projet (GitHub)",
            ["menu.quit"] = "Quitter (et ne plus lancer au démarrage)",
            ["menu.quit.test"] = "Quitter (test)",

            ["status.level"] = "KLIM Blaze Pro : {0} %",
            ["status.charging"] = " (en charge)",
            ["status.stale"] = " (dernière valeur)",
            ["status.updated"] = "Màj {0:t}",
            ["status.unknown"] = "KLIM Blaze Pro : batterie inconnue",
            ["status.unknown.hint"] = "Clic droit > Diagnostic",
            ["source.demo"] = "démo",
            ["source.simulation"] = "simulation",

            ["interval.title"] = "Délai d'actualisation",
            ["interval.label"] = "Délai d'actualisation (en secondes) :",
            ["interval.hint"] = "Nombre entier entre {0} et {1}.",
            ["interval.invalid"] = "« {0} » n'est pas valide.\nIndiquez un nombre entier de secondes entre {1} et {2}.",
            ["button.ok"] = "OK",
            ["button.cancel"] = "Annuler",

            ["balloon.installed"] = "{0} est installé et tourne ici. Il démarre avec Windows.",
            ["balloon.updated"] = "Mis à jour en version {0}.",
            ["update.available"] = "La version {0} est disponible. Clic droit > Installer la mise à jour.",
            ["update.none"] = "Vous avez la dernière version ({0}).",
            ["update.failed"] = "Échec de la recherche de mise à jour : {0}",
            ["update.downloading"] = "Téléchargement de la version {0}…",
            ["update.badchecksum"] = "Le fichier téléchargé est corrompu (somme de contrôle incorrecte). Mise à jour annulée.",
            ["update.installfailed"] = "Échec de la mise à jour : {0}",

            ["install.failed"] = "Échec de l'installation :\n{0}",
            ["uninstall.done"] = "{0} a été désinstallé.",
            ["uninstall.failed"] = "Échec de la désinstallation :\n{0}",
            ["error.unexpected"] = "Erreur inattendue :\n{0}\n\nDétails dans {1}",
            ["diagnostic.failed"] = "Échec du diagnostic : {0}",
        };

        private static Dictionary<string, string> current = En;

        /// <summary>Code of the active language ("en" or "fr").</summary>
        public static string CurrentLanguage { get; private set; } = "en";

        /// <summary>Culture used to format numbers and times in the active language.</summary>
        public static CultureInfo Culture { get; private set; } = CultureInfo.CurrentCulture;

        /// <summary>Language Windows would pick ("fr" for any French locale, otherwise "en").</summary>
        public static string SystemLanguage =>
            string.Equals(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, "fr", StringComparison.OrdinalIgnoreCase) ? "fr" : "en";

        /// <summary>Applies the saved choice ("" = system).</summary>
        public static void Initialize() => Apply(Settings.Language);

        public static void Apply(string choice)
        {
            string lang = string.IsNullOrEmpty(choice) ? SystemLanguage : choice;
            if (lang != "fr") lang = "en";
            CurrentLanguage = lang;
            current = lang == "fr" ? Fr : En;
            Culture = string.Equals(CultureInfo.CurrentCulture.TwoLetterISOLanguageName, lang, StringComparison.OrdinalIgnoreCase)
                ? CultureInfo.CurrentCulture
                : CultureInfo.GetCultureInfo(lang);
        }

        public static string NativeName(string code)
        {
            foreach (var pair in Supported)
                if (pair.Key == code) return pair.Value;
            return code;
        }

        public static string T(string key, params object[] args)
        {
            if (!current.TryGetValue(key, out string text) && !En.TryGetValue(key, out text)) text = key;
            return args.Length == 0 ? text : string.Format(Culture, text, args);
        }

        /// <summary>Keys missing in a language (must be empty: checked by --self-test in CI).</summary>
        internal static IEnumerable<string> MissingKeys()
        {
            foreach (var key in En.Keys)
                if (!Fr.ContainsKey(key)) yield return "fr:" + key;
            foreach (var key in Fr.Keys)
                if (!En.ContainsKey(key)) yield return "en:" + key;
        }
    }
}
