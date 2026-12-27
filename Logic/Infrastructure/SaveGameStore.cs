using System;
using System.IO;
using System.Linq;
using FireCommand.Domain.Management;

namespace FireCommand.Infrastructure
{
    /// <summary>Geladener Spielstand und ob dafür die Sicherungskopie nötig war.</summary>
    public sealed class LoadedGame
    {
        public LoadedGame(FireDepartment department, bool fromBackup)
        {
            Department = department;
            FromBackup = fromBackup;
        }

        public FireDepartment Department { get; }
        public bool FromBackup { get; }
    }

    /// <summary>
    /// Legt Spielstände in nummerierten Plätzen ab. Beim Überschreiben bleibt der vorherige Stand als
    /// Sicherung erhalten, und ein Absturz beim Schreiben beschädigt keinen vorhandenen Stand.
    /// </summary>
    public sealed class SaveGameStore
    {
        public const int SlotCount = 3;

        /// <summary>Platz, den das Spiel nach jedem Tag selbst beschreibt.</summary>
        public const int AutomaticSlot = 0;

        private readonly string _directory;

        public SaveGameStore(string directory)
        {
            _directory = directory;
        }

        public bool Exists(int slot) => File.Exists(PathOf(slot)) || File.Exists(BackupOf(slot));

        /// <returns>Zuletzt beschriebener Platz oder null, wenn es noch keinen Spielstand gibt.</returns>
        public int? LatestSlot() => Enumerable.Range(AutomaticSlot, SlotCount + 1)
            .Where(Exists)
            .OrderByDescending(slot => File.GetLastWriteTimeUtc(File.Exists(PathOf(slot)) ? PathOf(slot) : BackupOf(slot)))
            .Select(slot => (int?)slot)
            .FirstOrDefault();

        /// <returns>Feuerwehr eines Platzes für die Anzeige oder null, wenn er leer oder unlesbar ist.</returns>
        public FireDepartment Peek(int slot) => TryRead(PathOf(slot), out _) ?? TryRead(BackupOf(slot), out _);

        /// <exception cref="IOException">Der Datenträger ist voll oder schreibgeschützt.</exception>
        public void Save(int slot, FireDepartment department)
        {
            Directory.CreateDirectory(_directory);
            string path = PathOf(slot);
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, SaveGameSerializer.Serialize(department));

            // Ein beschädigter Stand darf die gute Sicherung nicht verdrängen.
            if (File.Exists(path) && TryRead(path, out _) != null)
                File.Copy(path, BackupOf(slot), overwrite: true);
            File.Move(temporary, path, overwrite: true);
        }

        /// <exception cref="InvalidSaveGameException">Weder der Stand noch seine Sicherung sind lesbar.</exception>
        public LoadedGame Load(int slot)
        {
            FireDepartment department = TryRead(PathOf(slot), out InvalidSaveGameException problem);
            if (department != null)
                return new LoadedGame(department, false);

            department = TryRead(BackupOf(slot), out _);
            return department != null ? new LoadedGame(department, true) : throw problem;
        }

        private static FireDepartment TryRead(string path, out InvalidSaveGameException problem)
        {
            problem = null;
            try
            {
                return SaveGameSerializer.Deserialize(File.ReadAllText(path));
            }
            catch (InvalidSaveGameException exception)
            {
                problem = exception;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                problem = new InvalidSaveGameException("Der Spielstand lässt sich nicht lesen.", exception);
            }

            return null;
        }

        private string PathOf(int slot)
        {
            if (slot < AutomaticSlot || slot > SlotCount)
                throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.Combine(_directory, slot == AutomaticSlot ? "automatisch.json" : $"spielstand-{slot}.json");
        }

        private string BackupOf(int slot) => PathOf(slot) + ".bak";
    }
}
