using SQLite;

namespace SoundVX.Data
{
    [Table("Samples")]
    public class Sample
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public string FilePath { get; set; } = string.Empty;

        public string Filename { get; set; } = string.Empty;

        [Indexed]
        public string Category { get; set; } = "Uncategorized";

        public string SubCategory { get; set; } = string.Empty;

        // Stored as total seconds or ticks? Duration in "MM:SS" string for UI is easier,
        // but double seconds is better for logic. Let's store double Seconds.
        public double DurationSeconds { get; set; }

        // For UI display
        public string DurationDisplay { get; set; } = "00:00";

        [Indexed]
        public int BPM { get; set; }

        [Indexed]
        public string Key { get; set; } = string.Empty;

        public DateTime DateAdded { get; set; } = DateTime.Now;
    }

    [Table("Collections")]
    public class Collection
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed, Unique]
        public string Path { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;
    }
}
