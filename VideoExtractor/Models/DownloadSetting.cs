using System;
using System.Collections.Generic;
using System.Text;
using System.IO;


namespace VideoExtractor.Models
{
    public class DownloadSettings
    {
        public string Quality { get; set; } = "Best available";

        public string Format { get; set; } = "MP4";

        public string OutputDirectory { get; set; } =
            Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.UserProfile
                ),
                "Downloads"
            );
    }
}
