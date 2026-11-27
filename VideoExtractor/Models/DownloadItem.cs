
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace VideoExtractor.Models
{
    public class DownloadItem : INotifyPropertyChanged
    {

        private string _speed = "Unknown";
        private string _title = "Untitled download";
        private string _url = string.Empty;
        private string _status = "Queued";
        private double _progress;
        private string _size = "Unknown";
        private string? _outputPath;
        private string? _errorMessage;

        public string Title
        {
            get => _title;
            set => SetField(ref _title, value);
        }

        public string Speed
        {
            get => _speed;
            set => SetField(ref _speed, value);
        }

        public string Url
        {
            get => _url;
            set => SetField(ref _url, value);
        }

        public string Quality { get; set; } = "Best available";

        public string Format { get; set; } = "MP4";

        public string OutputDirectory { get; set; } = string.Empty;
        public string Status
        {
            get => _status;
            set => SetField(ref _status, value);
        }

        public double Progress
        {
            get => _progress;
            set => SetField(ref _progress, value);
        }

        public string Size
        {
            get => _size;
            set => SetField(ref _size, value);
        }

        public string? OutputPath
        {
            get => _outputPath;
            set => SetField(ref _outputPath, value);
        }

        public string? ErrorMessage
        {
            get => _errorMessage;
            set => SetField(ref _errorMessage, value);
        }

        private string? _technicalError;

        public string? TechnicalError
        {
            get => _technicalError;
            set => SetField(ref _technicalError, value);
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged(
            [CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetField<T>(
            ref T field,
            T value,
            [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return false;

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }
    }
}
