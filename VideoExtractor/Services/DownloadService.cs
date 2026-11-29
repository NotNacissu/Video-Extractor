
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using VideoExtractor.Models;
using System.Text;

namespace VideoExtractor.Services
{
    public sealed class DownloadService
    {
        private readonly string _baseDirectory;

        private readonly string _ytDlpPath;
        private readonly string _ffmpegPath;
        private readonly string _ffprobePath;

        public DownloadService()
        {
            _baseDirectory = AppContext.BaseDirectory;

            _ytDlpPath = Path.Combine(
                _baseDirectory,
                "Dependencies",
                "yt-dlp",
                "yt-dlp.exe"
            );

            _ffmpegPath = Path.Combine(
                _baseDirectory,
                "Dependencies",
                "FFmpeg",
                "ffmpeg.exe"
            );

            _ffprobePath = Path.Combine(
                _baseDirectory,
                "Dependencies",
                "FFmpeg",
                "ffprobe.exe"
            );
        }

        // Checks whether all required executables exist.
        public List<string> GetMissingDependencies()
        {
            var missing = new List<string>();

            if (!File.Exists(_ytDlpPath))
                missing.Add("yt-dlp.exe");

            if (!File.Exists(_ffmpegPath))
                missing.Add("ffmpeg.exe");

            if (!File.Exists(_ffprobePath))
                missing.Add("ffprobe.exe");

            return missing;
        }

        // Retrieves the installed yt-dlp version.
        public async Task<string> GetVersionAsync(
            CancellationToken cancellationToken = default)
        {
            EnsureYtDlpExists();

            var result = await RunYtDlpAsync(
                new[] { "--version" },
                cancellationToken
            );

            if (result.ExitCode != 0)
                throw new InvalidOperationException(result.Error);

            return result.Output.Trim();
        }

        // Retrieves information about a video without downloading it.
        public async Task<VideoInfo> InspectVideoAsync(
            string url,
            CancellationToken cancellationToken = default)
        {
            EnsureYtDlpExists();

            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ||
                (uri.Scheme != Uri.UriSchemeHttp &&
                 uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException(
                    "Please enter a valid HTTP or HTTPS URL."
                );
            }

            var arguments = new List<string>
            {
                "--ignore-config",
                "--dump-single-json",
                "--skip-download",
                "--no-playlist",
                "--no-progress",
                "--ffmpeg-location",
                Path.GetDirectoryName(_ffmpegPath)!,
                url
            };

            var result = await RunYtDlpAsync(
                arguments,
                cancellationToken
            );

            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(result.Error)
                        ? "Unable to inspect this video."
                        : result.Error.Trim()
                );
            }

            try
            {
                using JsonDocument document =
                    JsonDocument.Parse(result.Output);

                JsonElement root = document.RootElement;

                string title = GetString(root, "title")
                    ?? "Untitled video";

                string videoUrl = GetString(root, "webpage_url")
                    ?? url;

                string? thumbnail = GetString(root, "thumbnail");

                string extractor = GetString(root, "extractor")
                    ?? "Unknown";

                double? duration = null;

                if (root.TryGetProperty(
                    "duration", out JsonElement durationElement) &&
                    durationElement.ValueKind == JsonValueKind.Number)
                {
                    if (durationElement.TryGetDouble(out double seconds))
                        duration = seconds;
                }

                long? fileSizeBytes = null;
                bool isApproximateSize = false;

                if (root.TryGetProperty("filesize", out var fileSizeElement) &&
                    fileSizeElement.TryGetInt64(out long exactSize))
                {
                    fileSizeBytes = exactSize;
                }
                else if (root.TryGetProperty("filesize_approx", out var approximateElement) &&
                         approximateElement.TryGetInt64(out long approximateSize))
                {
                    fileSizeBytes = approximateSize;
                    isApproximateSize = true;
                }

                return new VideoInfo(
                    title,
                    videoUrl,
                    duration,
                    thumbnail,
                    extractor,
                    fileSizeBytes,
                    isApproximateSize
                );
            }
            catch (JsonException)
            {
                throw new InvalidOperationException(
                    "yt-dlp returned an invalid video information response."
                );
            }
        }

        // Runs yt-dlp and captures its output.


        private async Task<ProcessResult> RunYtDlpAsync(
            IEnumerable<string> arguments,
            CancellationToken cancellationToken,
            Action<string>? outputLineReceived = null)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = _ytDlpPath,
                WorkingDirectory = _baseDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            foreach (string argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = new Process
            {
                StartInfo = startInfo
            };

            if (!process.Start())
            {
                throw new InvalidOperationException(
                    "Could not start yt-dlp."
                );
            }

            var outputBuilder = new System.Text.StringBuilder();
            var errorBuilder = new System.Text.StringBuilder();

            Task outputTask = ReadProcessOutputAsync(
                process.StandardOutput,
                outputBuilder,
                outputLineReceived
            );

            Task errorTask = ReadProcessOutputAsync(
                process.StandardError,
                errorBuilder,
                outputLineReceived
            );

            try
            {
                await process.WaitForExitAsync(cancellationToken);
            }
            catch
            {
                if (!process.HasExited)
                    process.Kill(true);

                await process.WaitForExitAsync();
                await Task.WhenAll(outputTask, errorTask);

                throw;
            }

            await Task.WhenAll(outputTask, errorTask);

            return new ProcessResult(
                process.ExitCode,
                outputBuilder.ToString(),
                errorBuilder.ToString()
            );
        }

        private static async Task ReadProcessOutputAsync(
            StreamReader reader,
            System.Text.StringBuilder builder,
            Action<string>? outputLineReceived)
        {
            while (true)
            {
                string? line = await reader.ReadLineAsync();

                if (line == null)
                    break;

                builder.AppendLine(line);
                outputLineReceived?.Invoke(line);
            }
        }



        // Retrieves an optional string from JSON.
        private static string? GetString(
            JsonElement element,
            string propertyName)
        {
            if (element.TryGetProperty(
                propertyName, out JsonElement property) &&
                property.ValueKind == JsonValueKind.String)
            {
                return property.GetString();
            }

            return null;
        }

        private void EnsureYtDlpExists()
        {
            if (!File.Exists(_ytDlpPath))
            {
                throw new FileNotFoundException(
                    "yt-dlp.exe could not be found.",
                    _ytDlpPath
                );
            }
        }

        private sealed record ProcessResult(
            int ExitCode,
            string Output,
            string Error
        );

        //downloading file logic
        public async Task DownloadVideoAsync(
        DownloadItem download,
        Action<string>? outputLineReceived = null,
        CancellationToken cancellationToken = default)
        {
            EnsureYtDlpExists();

            if (string.IsNullOrWhiteSpace(download.Url))
                throw new ArgumentException("Download URL cannot be empty.");

            if (string.IsNullOrWhiteSpace(download.OutputDirectory))
                throw new ArgumentException("Output directory cannot be empty.");

            Directory.CreateDirectory(download.OutputDirectory);

            var arguments = new List<string>
    {
        "--ignore-config",
        "--no-playlist",
        "--newline",
        "--progress",
        "--progress-template",
        "download:PROGRESS:%(progress._percent_str)s|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress._speed_str)s",
        "--ffmpeg-location",
        Path.GetDirectoryName(_ffmpegPath)!,
        "-o",
        Path.Combine(
            download.OutputDirectory,
            "%(title)s.%(ext)s"
        )
    };

            string formatArguments = download.Format switch
            {
                "MP4" => "bv*+ba/b",
                "MKV" => "bv*+ba/b",
                "MP3 (audio)" => "ba/b",
                _ => "bv*+ba/b"
            };

            arguments.Add("-f");
            arguments.Add(formatArguments);

            if (download.Format == "MP4")
            {
                arguments.Add("--merge-output-format");
                arguments.Add("mp4");
            }
            else if (download.Format == "MKV")
            {
                arguments.Add("--merge-output-format");
                arguments.Add("mkv");
            }
            else if (download.Format == "MP3 (audio)")
            {
                arguments.Add("-x");
                arguments.Add("--audio-format");
                arguments.Add("mp3");
            }

            if (download.Quality != "Best available" &&
                download.Format != "MP3 (audio)")
            {
                string height = download.Quality.Replace("p", "");

                arguments.Add("-S");
                arguments.Add($"res:{height}");
            }

            arguments.Add(download.Url);

            var result = await RunYtDlpAsync(
            arguments,
            cancellationToken,
            outputLineReceived
             );

            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(result.Error)
                        ? "The download failed."
                        : result.Error.Trim()
                );
            }
        }
    }

    // Information returned when inspecting a video.
            public sealed record VideoInfo(
            string Title,
            string Url,
            double? DurationSeconds,
            string? Thumbnail,
            string Extractor,
            long? FileSizeBytes = null,
            bool IsApproximateSize = false
        );
}
