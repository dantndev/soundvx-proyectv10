using SQLite;
using SoundVX.Data;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace SoundVX.Services
{
    public class DatabaseService
    {
        private SQLiteAsyncConnection _database;

        public DatabaseService()
        {
        }

        private async Task Init()
        {
            if (_database != null)
                return;

            var dbPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SoundVX.db");
            _database = new SQLiteAsyncConnection(dbPath);

            await _database.CreateTableAsync<Sample>();
            await _database.CreateTableAsync<Collection>();
        }

        public async Task<List<Collection>> GetCollectionsAsync()
        {
            await Init();
            return await _database.Table<Collection>().ToListAsync();
        }

        public async Task AddCollectionAsync(string path)
        {
            await Init();
            var name = new DirectoryInfo(path).Name;
            var collection = new Collection { Path = path, Name = name };
            try
            {
                await _database.InsertAsync(collection);
            }
            catch (SQLiteException)
            {
                // Likely duplicate path, ignore
            }
        }

        public async Task RemoveCollectionAsync(int id)
        {
            await Init();
            await _database.DeleteAsync<Collection>(id);
            // Optional: Remove samples associated with this collection?
            // For now, we'll keep it simple. A full re-scan might be needed.
        }

        public async Task SaveSamplesAsync(IEnumerable<Sample> samples)
        {
            await Init();
            // Bulk insert is faster
            await _database.InsertAllAsync(samples);
        }

        public async Task ClearSamplesForPathAsync(string rootPath)
        {
            await Init();
            // This is a simplified "Clear" logic.
            // Realistically we might want to check if the file path starts with the root path.
            // SQLite doesn't support 'LIKE' in Delete easily without raw query.
            await _database.ExecuteAsync("DELETE FROM Samples WHERE FilePath LIKE ?", rootPath + "%");
        }

        public async Task<List<Sample>> SearchSamplesAsync(string query)
        {
            await Init();
            if (string.IsNullOrWhiteSpace(query))
            {
                return await _database.Table<Sample>().OrderByDescending(s => s.DateAdded).Take(100).ToListAsync();
            }

            // Simple search on Filename, Category, Key
            // Using a raw query for flexibility or Table query
            return await _database.Table<Sample>()
                            .Where(s => s.Filename.Contains(query) ||
                                        s.Category.Contains(query) ||
                                        s.SubCategory.Contains(query) ||
                                        s.Key.Contains(query))
                            .OrderBy(s => s.Filename)
                            .Take(200)
                            .ToListAsync();
        }

        public async Task<List<Sample>> GetAllSamplesAsync()
        {
            await Init();
            return await _database.Table<Sample>().Take(100).ToListAsync();
        }
    }
}
