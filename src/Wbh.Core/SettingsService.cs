using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace Wbh.Core
{
    /// <summary>Reads and writes the settings file. Uses the JSON serializer that ships with the framework.</summary>
    public static class SettingsStore
    {
        /// <summary>
        /// Loads settings, falling back to defaults when the file is missing or unreadable. An
        /// unreadable file is kept beside the original as "settings.invalid.json" rather than lost.
        /// </summary>
        public static AppSettings Load(string? path, CountryCatalog catalog, out bool fileWasInvalid)
        {
            fileWasInvalid = false;
            if (path == null || !File.Exists(path))
            {
                return AppSettings.CreateDefault(catalog);
            }

            try
            {
                AppSettings? settings;
                using (var stream = File.OpenRead(path))
                {
                    settings = new DataContractJsonSerializer(typeof(AppSettings)).ReadObject(stream) as AppSettings;
                }

                if (settings != null)
                {
                    settings.Normalize(catalog);
                    return settings;
                }
            }
            catch (Exception e) when (e is SerializationException || e is IOException || e is UnauthorizedAccessException || e is InvalidCastException || e is FormatException)
            {
                // Fall through to the invalid-file handling below.
            }

            fileWasInvalid = true;
            KeepInvalidFile(path);
            return AppSettings.CreateDefault(catalog);
        }

        /// <summary>Writes settings to a temporary file and then swaps it in, so a crash cannot leave half a file.</summary>
        public static void Save(string path, AppSettings settings)
        {
            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            var temp = path + ".tmp";
            using (var stream = File.Create(temp))
            using (var writer = JsonReaderWriterFactory.CreateJsonWriter(stream, Encoding.UTF8, ownsStream: false, indent: true))
            {
                new DataContractJsonSerializer(typeof(AppSettings)).WriteObject(writer, settings);
            }

            if (File.Exists(path))
            {
                File.Replace(temp, path, null);
            }
            else
            {
                File.Move(temp, path);
            }
        }

        public static string InvalidFilePath(string path)
        {
            return Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, Path.GetFileNameWithoutExtension(path) + ".invalid" + Path.GetExtension(path));
        }

        private static void KeepInvalidFile(string path)
        {
            try
            {
                var target = InvalidFilePath(path);
                File.Delete(target);
                File.Move(path, target);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // The damaged file stays where it is; the next successful save replaces it.
            }
        }
    }

    /// <summary>
    /// Owns the current settings. Everything that changes a preference goes through
    /// <see cref="Update"/>, which checks the result, saves it, and tells listeners.
    /// </summary>
    public sealed class SettingsService
    {
        private readonly string? _path;

        /// <param name="path">Settings file, or null to keep settings in memory only.</param>
        public SettingsService(string? path, CountryCatalog catalog)
        {
            _path = path;
            Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            Current = SettingsStore.Load(path, catalog, out var invalid);
            LoadedFromInvalidFile = invalid;
        }

        public CountryCatalog Catalog { get; }

        public AppSettings Current { get; }

        /// <summary>True when the settings file existed but could not be read, so defaults are in use.</summary>
        public bool LoadedFromInvalidFile { get; }

        /// <summary>The error from the most recent save, or null when it succeeded.</summary>
        public Exception? LastSaveError { get; private set; }

        /// <summary>Raised after a change that other parts of the application should react to.</summary>
        public event EventHandler? Changed;

        /// <summary>
        /// Applies a change, saves, and notifies. Pass <paramref name="notify"/> as false for state
        /// that nothing else displays (window position, collapsed groups) to avoid needless rebuilds.
        /// </summary>
        public void Update(Action<AppSettings> change, bool notify = true)
        {
            if (change == null) throw new ArgumentNullException(nameof(change));
            change(Current);
            Current.Normalize(Catalog);
            Save();
            if (notify)
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        private void Save()
        {
            if (_path == null)
            {
                return;
            }

            try
            {
                SettingsStore.Save(_path, Current);
                LastSaveError = null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException || e is ArgumentException || e is SerializationException)
            {
                // The change stays in effect for this run; it just is not on disk.
                LastSaveError = e;
            }
        }
    }

    /// <summary>Registers or unregisters the application to start when the user signs in.</summary>
    public interface IStartupRegistration
    {
        bool IsEnabled { get; }

        void SetEnabled(bool enabled);
    }
}
