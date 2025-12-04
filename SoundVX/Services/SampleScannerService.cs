using NAudio.Wave;
using SoundVX.Data;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace SoundVX.Services
{
    public class SampleScannerService
    {
        private readonly DatabaseService _databaseService;

        public SampleScannerService(DatabaseService databaseService)
        {
            _databaseService = databaseService;
        }

        public async Task ScanCollectionAsync(string rootPath)
        {
            if (!Directory.Exists(rootPath)) return;

            // Clear existing samples for this path to avoid duplicates (naive approach)
            // In a production app, we would sync (add new, remove missing).
            await _databaseService.ClearSamplesForPathAsync(rootPath);

            var samples = new ConcurrentBag<Sample>();

            await Task.Run(() =>
            {
                var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true };
                var files = Directory.EnumerateFiles(rootPath, "*.*", options)
                    .Where(f => f.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ||
                                f.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) ||
                                f.EndsWith(".flac", StringComparison.OrdinalIgnoreCase) ||
                                f.EndsWith(".aiff", StringComparison.OrdinalIgnoreCase));

                Parallel.ForEach(files, (file) =>
                {
                    try
                    {
                        var sample = AnalyzeFile(file, rootPath);
                        if (sample != null)
                        {
                            samples.Add(sample);
                        }
                    }
                    catch
                    {
                        // Swallow individual file errors (corrupt headers, etc.)
                    }
                });
            });

            await _databaseService.SaveSamplesAsync(samples);
        }

        private Sample AnalyzeFile(string filePath, string rootPath)
        {
            var fileInfo = new FileInfo(filePath);
            var sample = new Sample
            {
                FilePath = filePath,
                Filename = fileInfo.Name,
                DateAdded = DateTime.Now
            };

            // Categorization Heuristics
            ClassifySample(sample);

            // Audio Metadata (Duration)
            try
            {
                using (var reader = new AudioFileReader(filePath))
                {
                    sample.DurationSeconds = reader.TotalTime.TotalSeconds;
                    sample.DurationDisplay = reader.TotalTime.ToString(@"mm\:ss");
                }
            }
            catch (Exception)
            {
                // Fallback if NAudio fails or format not supported fully
                sample.DurationDisplay = "--:--";
            }

            // Extract Key/BPM from Filename if possible (e.g. "Kick 128bpm Fm.wav")
            ExtractMetadataFromFilename(sample);

            return sample;
        }

        private void ClassifySample(Sample sample)
        {
            var path = sample.FilePath;
            var parent = Path.GetDirectoryName(path);
            var filename = sample.Filename;

            // Tier 1: Deep Path Analysis (Keywords in path)
            if (ContainsKeyword(path, "Kicks")) { sample.Category = "Drums"; sample.SubCategory = "Kicks"; }
            else if (ContainsKeyword(path, "Snares")) { sample.Category = "Drums"; sample.SubCategory = "Snares"; }
            else if (ContainsKeyword(path, "Claps")) { sample.Category = "Drums"; sample.SubCategory = "Claps"; }
            else if (ContainsKeyword(path, "Hats") || ContainsKeyword(path, "HiHats")) { sample.Category = "Drums"; sample.SubCategory = "Hats"; }
            else if (ContainsKeyword(path, "Percs") || ContainsKeyword(path, "Percussion")) { sample.Category = "Drums"; sample.SubCategory = "Percs"; }
            else if (ContainsKeyword(path, "Bass")) { sample.Category = "Bass"; }
            else if (ContainsKeyword(path, "Vocals") || ContainsKeyword(path, "Acaps")) { sample.Category = "Vocals"; }
            else if (ContainsKeyword(path, "FX") || ContainsKeyword(path, "Foley")) { sample.Category = "FX"; }
            else if (ContainsKeyword(path, "Loops")) { sample.Category = "Loops"; }

            // Tier 2: Fallback - Parent Name
            else
            {
                var parentName = new DirectoryInfo(parent).Name;
                sample.Category = parentName; // Default category to folder name
            }

            // Tier 3: Filename Analysis (if still "Uncategorized" or generic, but Tier 2 covers most)
            // If Tier 2 set it to something generic like "Samples", try filename.
            if (sample.Category.Equals("Samples", StringComparison.OrdinalIgnoreCase) ||
                sample.Category.Equals("Audio", StringComparison.OrdinalIgnoreCase))
            {
                if (ContainsKeyword(filename, "Kick")) { sample.Category = "Drums"; sample.SubCategory = "Kicks"; }
                else if (ContainsKeyword(filename, "Snare")) { sample.Category = "Drums"; sample.SubCategory = "Snares"; }
            }
        }

        private bool ContainsKeyword(string text, string keyword)
        {
            return text.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void ExtractMetadataFromFilename(Sample sample)
        {
            // Simple Regex for BPM (e.g., 128bpm, 128 BPM)
            var bpmMatch = Regex.Match(sample.Filename, @"(\d{2,3})\s*bpm", RegexOptions.IgnoreCase);
            if (bpmMatch.Success && int.TryParse(bpmMatch.Groups[1].Value, out int bpm))
            {
                sample.BPM = bpm;
            }

            // Simple Key detection is hard without a library, skipping for now or very basic:
            // Look for "Cm", "F#", etc surrounded by spaces or underscores? Too risky for false positives.
        }
    }
}
