namespace Communication.Core.Device
    {
        public class DeviceConfig
        {
            public string DeviceName { get; set; } = string.Empty;
            public string IP { get; set; } = "127.0.0.1";
            public int Port { get; set; }
            public string PointFilePath { get; set; } = string.Empty;
            public bool IsEnabled { get; set; }
            public string Protocol { get; set; } = "Binary";
        }
    }
