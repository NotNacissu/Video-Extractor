
using System.Collections.ObjectModel;
using VideoExtractor.Models;
using System;
using System.IO;

namespace VideoExtractor.Services
{
    public class DownloadManager
    {
        // Stores all downloads currently in the queue.
        public ObservableCollection<DownloadItem> Downloads { get; }
            = new ObservableCollection<DownloadItem>();

        // Adds a new download to the queue, if there is not a duplicate
        public bool TryAddDownload(
        string url,
        string title,
        DownloadSettings settings,
        string size)
        {
            if (string.IsNullOrWhiteSpace(url))
                return false;

            string normalizedUrl = url.Trim();
            string normalizedDirectory = Path.GetFullPath(
                settings.OutputDirectory
            );

            foreach (var existing in Downloads)
            {
                // Failed and cancelled downloads can be retried.
                if (existing.Status == "Failed" ||
                    existing.Status == "Cancelled")
                {
                    continue;
                }

                bool sameUrl = string.Equals(
                    existing.Url.Trim(),
                    normalizedUrl,
                    StringComparison.Ordinal
                );

                bool sameFormat = string.Equals(
                    existing.Format,
                    settings.Format,
                    StringComparison.OrdinalIgnoreCase
                );

                bool sameDirectory = string.Equals(
                    Path.GetFullPath(existing.OutputDirectory),
                    normalizedDirectory,
                    StringComparison.OrdinalIgnoreCase
                );

                if (sameUrl && sameFormat && sameDirectory)
                    return false;
            }

            var download = new DownloadItem
            {
                Url = normalizedUrl,
                Title = title,
                Status = "Queued",
                Progress = 0,
                Size = size,
                Quality = settings.Quality,
                Format = settings.Format,
                OutputDirectory = normalizedDirectory
            };

            Downloads.Add(download);

            return true;
        }


        //checks for any duplicates. they are not allowed!
        public bool IsDuplicate(string url, DownloadSettings settings)
        {
            foreach (var download in Downloads)
            {
                // Failed and cancelled downloads can be added again.
                if (download.Status == "Failed" ||
                    download.Status == "Cancelled")
                {
                    continue;
                }

                bool sameUrl = string.Equals(
                    download.Url.Trim(),
                    url.Trim(),
                    StringComparison.Ordinal
                );

                bool sameFormat = string.Equals(
                    download.Format,
                    settings.Format,
                    StringComparison.OrdinalIgnoreCase
                );

                bool sameDirectory = string.Equals(
                    download.OutputDirectory.Trim(),
                    settings.OutputDirectory.Trim(),
                    StringComparison.OrdinalIgnoreCase
                );

                if (sameUrl && sameFormat && sameDirectory)
                {
                    return true;
                }
            }

            return false;
        }

        // Removes a download from the queue.
        public void RemoveDownload(DownloadItem download)
        {
            if (download == null)
                return;

            Downloads.Remove(download);
        }

        // Removes all completed downloads.
        public void ClearCompleted()
        {
            for (int i = Downloads.Count - 1; i >= 0; i--)
            {
                if (Downloads[i].Status == "Completed")
                {
                    Downloads.RemoveAt(i);
                }
            }
        }

        // Returns the number of downloads in the queue.
        public int GetDownloadCount()
        {
            return Downloads.Count;
        }

        // Returns the number of completed downloads.
        public int GetCompletedCount()
        {
            int count = 0;

            foreach (var download in Downloads)
            {
                if (download.Status == "Completed")
                    count++;
            }

            return count;
        }
    }
}
