using System.Collections.Specialized;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using VideoExtractor.Models;
using VideoExtractor.Services;
using Microsoft.WindowsAPICodePack.Dialogs;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;


namespace VideoExtractor
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {

        private readonly DownloadManager _downloadManager = new DownloadManager();
        private readonly DownloadSettings _downloadSettings = new DownloadSettings();
        private VideoInfo? _inspectedVideo;

        private CancellationTokenSource? _downloadCancellation;
        private bool _isDownloading;


        private CancellationTokenSource? _selectedDownloadCancellation;
        private DownloadItem? _selectedActiveDownload;


        public MainWindow()
        {

            InitializeComponent();
            LoadSaveLocation();

            SaveLocationTextBox.Text = _downloadSettings.OutputDirectory;
            DataContext = _downloadManager;

            _downloadManager.Downloads.CollectionChanged += Downloads_CollectionChanged;

            UpdateQueueDisplay();

            Closed += (sender, e) => SaveSaveLocation();

        }



        // Inspect Button function. Pressing this button fills in inspection menu
        private async void InspectButton_Click(object sender, RoutedEventArgs e)
        {
            string url = UrlTextBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(url) ||
                url == "Paste video URL here...")
            {
                MessageBox.Show(
                    "Please enter a video URL.",
                    "VideoExtractor",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );

                return;
            }

            try
            {
                InspectButton.IsEnabled = false;
                InspectButton.Content = "Inspecting...";

                VideoTitle.Text = "Inspecting video...";
                VideoDuration.Text = "--:--";
                VideoExtractor.Text = "--";
                VideoThumbnail.Source = null;

                var service = new VideoExtractor.Services.DownloadService();

                var video = await service.InspectVideoAsync(url);
                _inspectedVideo = video;

                VideoTitle.Text = video.Title;
                VideoExtractor.Text = video.Extractor;

                LoadThumbnail(video.Thumbnail);

                if (video.DurationSeconds.HasValue)
                {
                    TimeSpan duration = TimeSpan.FromSeconds(
                        video.DurationSeconds.Value
                    );

                    VideoDuration.Text = duration.TotalHours >= 1
                        ? duration.ToString(@"h\:mm\:ss")
                        : duration.ToString(@"m\:ss");
                }
                else
                {
                    VideoDuration.Text = "Unknown";
                }

                MessageBox.Show(
                    "Video information retrieved successfully!",
                    "VideoExtractor",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );
            }
            catch (Exception ex)
            {
                VideoTitle.Text = "Inspection failed";

                MessageBox.Show(
                    ex.Message,
                    "Inspection Failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
            finally
            {
                InspectButton.IsEnabled = true;
                InspectButton.Content = "Inspect";
            }
        }


        // Code to load thumbnail
        private void LoadThumbnail(string? thumbnailUrl)
        {
            if (string.IsNullOrWhiteSpace(thumbnailUrl))
            {
                VideoThumbnail.Source = null;
                return;
            }

            try
            {
                var bitmap = new BitmapImage();

                bitmap.BeginInit();
                bitmap.UriSource = new Uri(thumbnailUrl);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();

                VideoThumbnail.Source = bitmap;
            }
            catch
            {
                VideoThumbnail.Source = null;
            }
        }


        //Method for the add to queue button

        private void AddToQueueButton_Click(object sender, RoutedEventArgs e)
        {
            if (_inspectedVideo == null)
            {
                MessageBox.Show(
                    "Please inspect a video before adding it to the queue.",
                    "VideoExtractor",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );

                return;
            }

            UpdateDownloadSettings();

            string size = _inspectedVideo.FileSizeBytes.HasValue
            ? $"{(_inspectedVideo.IsApproximateSize ? "~" : "")}{FormatBytes(_inspectedVideo.FileSizeBytes.Value)}"
            : "Unknown";

            bool added = _downloadManager.TryAddDownload(
                _inspectedVideo.Url,
                _inspectedVideo.Title,
                _downloadSettings,
                size
            );
        }




        //updates download collection
        private void Downloads_CollectionChanged(
        object? sender,
        NotifyCollectionChangedEventArgs e)
        {
            UpdateQueueDisplay();
        }



        //updates the visuals
        private void UpdateQueueDisplay()
        {
            int count = _downloadManager.GetDownloadCount();

            DownloadCountText.Text = count == 1
                ? "1 download"
                : $"{count} downloads";

            EmptyQueueText.Visibility = count == 0
                ? Visibility.Visible
                : Visibility.Collapsed;
        }


        //removes the selected download 
        private void RemoveSelectedButton_Click(
        object sender,
        RoutedEventArgs e)
            {
                if (DownloadQueueListView.SelectedItem is not DownloadItem selectedDownload)
                {
                    MessageBox.Show(
                        "Please select a download to remove.",
                        "VideoExtractor",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );

                    return;
                }

                _downloadManager.RemoveDownload(selectedDownload);
        }


        //clears all the completed downloads

        private void ClearCompletedButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            int completedCount = _downloadManager.GetCompletedCount();

            if (completedCount == 0)
            {
                MessageBox.Show(
                    "There are no completed downloads to clear.",
                    "VideoExtractor",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );

                return;
            }

            _downloadManager.ClearCompleted();
        }

        //changing the settings
        private void UpdateDownloadSettings()
        {
            _downloadSettings.Quality =
                (QualityComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString()
                ?? "Best available";

            _downloadSettings.Format =
                (FormatComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString()
                ?? "MP4";

            _downloadSettings.OutputDirectory =
                SaveLocationTextBox.Text;
        }


        // button for browsing where you want the file to be installed
        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            using var dialog = new CommonOpenFileDialog
            {
                IsFolderPicker = true,
                Title = "Select download location"
            };

            if (dialog.ShowDialog() == CommonFileDialogResult.Ok)
            {
                _downloadSettings.OutputDirectory = dialog.FileName;

                SaveLocationTextBox.Text = dialog.FileName;
            }
        }



        //shows progress on your download



        private void UpdateDownloadProgress(
            DownloadItem download,
            string line)
        {
            if (!line.StartsWith(
                "PROGRESS:",
                StringComparison.Ordinal))
            {
                return;
            }

            string[] parts = line.Substring("PROGRESS:".Length)
                .Split('|');

            if (parts.Length < 5)
                return;

            // Percentage
            string percentageText = parts[0].Trim().TrimEnd('%');

            if (double.TryParse(
                percentageText,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double percentage))
            {
                download.Progress = Math.Clamp(percentage, 0, 100);
            }

            // Downloaded bytes
            bool hasDownloadedBytes = long.TryParse(
                parts[1].Trim(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out long downloadedBytes
            );

            // Exact total bytes
            bool hasExactTotal = long.TryParse(
                parts[2].Trim(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out long totalBytes
            );

            // Estimated total bytes
            bool hasEstimatedTotal = long.TryParse(
                parts[3].Trim(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out long estimatedBytes
            );

            if (hasDownloadedBytes)
            {
                if (hasExactTotal && totalBytes > 0)
                {
                    download.Size =
                        $"{FormatBytes(downloadedBytes)} / {FormatBytes(totalBytes)}";
                }
                else if (hasEstimatedTotal && estimatedBytes > 0)
                {
                    download.Size =
                        $"{FormatBytes(downloadedBytes)} / ~{FormatBytes(estimatedBytes)}";
                }
                else
                {
                    download.Size =
                        $"{FormatBytes(downloadedBytes)} downloaded";
                }
            }

            // Download speed
            download.Speed = string.IsNullOrWhiteSpace(parts[4])
                ? "Unknown"
                : parts[4].Trim();

            download.Status = "Downloading";
        }

        //formats the file size into correct data
        private static string FormatBytes(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };

            double size = bytes;
            int unitIndex = 0;

            while (size >= 1024 && unitIndex < units.Length - 1)
            {
                size /= 1024;
                unitIndex++;
            }

            return $"{size:0.##} {units[unitIndex]}";
        }




        // starts download
        private async void StartDownloadsButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_isDownloading)
                return;

            var queuedDownloads = _downloadManager.Downloads
                .Where(download => download.Status == "Queued")
                .ToList();

            if (queuedDownloads.Count == 0)
            {
                MessageBox.Show(
                    "There are no queued downloads to start.",
                    "VideoExtractor",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );

                return;
            }

            _isDownloading = true;
            _downloadCancellation = new CancellationTokenSource();

            var service = new DownloadService();

            try
            {
                foreach (var download in queuedDownloads)
                {
                    if (_downloadCancellation.Token.IsCancellationRequested)
                        break;

                    try
                    {
                        download.Status = "Starting...";

                        await service.DownloadVideoAsync(
                            download,
                            line =>
                            {
                                Dispatcher.Invoke(() =>
                                {
                                    UpdateDownloadProgress(download, line);
                                });
                            },
                            _downloadCancellation.Token
                        );

                        download.Progress = 100;
                        download.Status = "Completed";
                        download.Speed = "Completed";
                    }
                    catch (OperationCanceledException)
                    {
                        download.Status = "Cancelled";
                        break;
                    }
                    catch (Exception ex)
                    {
                        download.Status = "Failed";

                        // Keep the original error for troubleshooting.
                        download.TechnicalError = ex.Message;

                        // Show a friendlier message to the user.
                        download.ErrorMessage = GetFriendlyErrorMessage(ex.Message);
                    }
                }
            }
            finally
            {
                _isDownloading = false;

                _downloadCancellation?.Dispose();
                _downloadCancellation = null;
            }
        }


        // stop button
        private void StopDownloadsButton_Click(
        object sender,
        RoutedEventArgs e)
        {
            _downloadCancellation?.Cancel();
        }

        // displays error

        // Displays the selected download's status and details
        private void DownloadQueueListView_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (DownloadQueueListView.SelectedItem is DownloadItem download)
            {
                DownloadDetailsTitle.Text = download.Title;

                DownloadErrorText.Text = download.Status switch
                {
                    "Queued" =>
                        "Waiting to be downloaded.",

                    "Starting" =>
                        "Preparing your download...",

                    "Downloading" =>
                        "Your video is currently downloading.",

                    "Completed" =>
                        "Download completed successfully!",

                    "Cancelled" =>
                        "Download cancelled. Press Start to try again!",

                    "Failed" =>
                        download.ErrorMessage ?? "The download couldn't be completed.",

                    _ =>
                        $"Status: {download.Status}"
                };
            }
            else
            {
                DownloadDetailsTitle.Text = "No Download Selected";

                DownloadErrorText.Text =
                    "Select a download to view its status and details!";
            }
        }


        private string GetFriendlyErrorMessage(string error)
        {
            string lowerError = error.ToLowerInvariant();

            if (lowerError.Contains("timed out") ||
                lowerError.Contains("timeout"))
            {
                return "The connection timed out. Please check your internet connection and try again.";
            }

            if (lowerError.Contains("unsupported url"))
            {
                return "This website or video URL is not supported.";
            }

            if (lowerError.Contains("http error 403") ||
                lowerError.Contains("403 forbidden"))
            {
                return "The website denied access to this video.";
            }

            if (lowerError.Contains("http error 404") ||
                lowerError.Contains("404 not found"))
            {
                return "This video could not be found. It may have been removed.";
            }

            if (lowerError.Contains("video unavailable") ||
                lowerError.Contains("this video is unavailable"))
            {
                return "This video is currently unavailable.";
            }

            if (lowerError.Contains("no space left on device") ||
                lowerError.Contains("not enough space"))
            {
                return "There is not enough storage space to save this video.";
            }

            if (lowerError.Contains("permission denied") ||
                lowerError.Contains("access is denied"))
            {
                return "VideoExtractor does not have permission to save files in this folder.";
            }

            return "The download couldn't be completed. Please check the video URL and try again.";
        }



        //Exit application

        private void ExitMenuItem_Click(
        object sender,
        RoutedEventArgs e)
        {
            Close();
        }



        //Clicking about tab to open about window


        private void AboutMenuItem_Click(object sender, RoutedEventArgs e)
        {
            AboutWindow aboutWindow = new AboutWindow
            {
                Owner = this
            };

            aboutWindow.ShowDialog();
        }



        // code to make url text greyed out

        private void UrlTextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            if (UrlTextBox.Text == "Paste video URL here...")
            {
                UrlTextBox.Text = "";
                UrlTextBox.Foreground = Brushes.Black;
            }
        }

        private void UrlTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(UrlTextBox.Text))
            {
                UrlTextBox.Text = "Paste video URL here...";
                UrlTextBox.Foreground = Brushes.Gray;
            }
        }



        //starts only the selected download

        private async void StartSelectedButton_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (DownloadQueueListView.SelectedItem is not DownloadItem download)
            {
                MessageBox.Show(
                    "Please select a download to start.",
                    "VideoExtractor",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );

                return;
            }

            if (_isDownloading || _selectedActiveDownload != null)
            {
                MessageBox.Show(
                    "Another download is already in progress.",
                    "VideoExtractor",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );

                return;
            }

            if (download.Status == "Completed")
                return;

            _selectedActiveDownload = download;
            _selectedDownloadCancellation = new CancellationTokenSource();

            try
            {
                var service = new DownloadService();

                download.Status = "Starting...";

                await service.DownloadVideoAsync(
                    download,
                    line =>
                    {
                        Dispatcher.Invoke(() =>
                        {
                            UpdateDownloadProgress(download, line);
                        });
                    },
                    _selectedDownloadCancellation.Token
                );

                download.Progress = 100;
                download.Status = "Completed";
                download.Speed = "Completed";
            }
            catch (OperationCanceledException)
            {
                download.Status = "Cancelled";
                download.Speed = "Unknown";
            }
            catch (Exception ex)
            {
                download.Status = "Failed";
                download.TechnicalError = ex.Message;
                download.ErrorMessage = GetFriendlyErrorMessage(ex.Message);
            }
            finally
            {
                _selectedDownloadCancellation?.Dispose();
                _selectedDownloadCancellation = null;
                _selectedActiveDownload = null;
            }
        }


        //stops only the selected download
        private void StopSelectedButton_Click(
        object sender,
        RoutedEventArgs e)
        {
            if (DownloadQueueListView.SelectedItem is not DownloadItem download)
                return;

            if (_selectedActiveDownload == download)
            {
                _selectedDownloadCancellation?.Cancel();
            }
        }

        // save location for where it should be saved
        private readonly string _saveLocationFile = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "VideoExtractor",
        "save-location.txt"
);

        private void LoadSaveLocation()
        {
            if (File.Exists(_saveLocationFile))
            {
                string savedLocation = File.ReadAllText(_saveLocationFile);

                if (Directory.Exists(savedLocation))
                {
                    _downloadSettings.OutputDirectory = savedLocation;
                }
            }
        }

        //save location
        private void SaveSaveLocation()
        {
            _downloadSettings.OutputDirectory = SaveLocationTextBox.Text;

            Directory.CreateDirectory(
                System.IO.Path.GetDirectoryName(_saveLocationFile)!
            );

            File.WriteAllText(
                _saveLocationFile,
                _downloadSettings.OutputDirectory
            );
        }
    }
}