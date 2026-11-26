
using System;
using System.IO.Ports;
using System.Linq;

namespace PilotReflexChallenge.Services;

public sealed class SerialService : IDisposable
{
    private readonly object _sync = new();

    private SerialPort? _port;
    private string _receiveBuffer = "";

    private long _connectionId;

    public event Action<long, string>? MessageReceived;

    public long ConnectionId
    {
        get
        {
            lock (_sync)
                return _connectionId;
        }
    }

    public bool IsConnected
    {
        get
        {
            lock (_sync)
                return _port?.IsOpen == true;
        }
    }

    public string[] GetPorts()
    {
        return SerialPort.GetPortNames()
            .Where(port =>
                port.StartsWith("/dev/cu.usbserial") ||
                port.StartsWith("/dev/cu.usbmodem") ||
                port.StartsWith("COM",
                    StringComparison.OrdinalIgnoreCase))
            .OrderBy(port => port)
            .ToArray();
    }

    public void Connect(string portName)
    {
        Disconnect();

        var port = new SerialPort(portName, 115200)
        {
            NewLine = "\n",
            ReadTimeout = 1000,
            WriteTimeout = 1000,
            DtrEnable = false,
            RtsEnable = false
        };

        lock (_sync)
        {
            _port = port;
            _receiveBuffer = "";
        }

        port.DataReceived += OnDataReceived;

        try
        {
            port.Open();
        }
        catch
        {
            Disconnect();
            throw;
        }
    }

    public void Send(string command)
    {
        SerialPort port;

        lock (_sync)
        {
            if (_port?.IsOpen != true)
                throw new InvalidOperationException(
                    "ESP32 bağlantısı bulunamadı.");

            port = _port;
        }

        port.WriteLine(command);
    }

    private void OnDataReceived(
        object sender,
        SerialDataReceivedEventArgs e)
    {
        if (sender is not SerialPort port)
            return;

        lock (_sync)
        {
            if (!ReferenceEquals(port, _port))
                return;

            long connectionId = _connectionId;

            try
            {
                _receiveBuffer += port.ReadExisting();

                int endIndex;

                while ((endIndex =
                    _receiveBuffer.IndexOf('\n')) >= 0)
                {
                    string message = _receiveBuffer
                        .Substring(0, endIndex).Trim();

                    _receiveBuffer = _receiveBuffer
                        .Substring(endIndex + 1);

                    if (message.Length > 0)
                    {
                        MessageReceived?.Invoke(
                            connectionId, message);
                    }
                }

                // Bozuk veya sonlanmayan veri kontrolu.
                if (_receiveBuffer.Length > 4096)
                {
                    _receiveBuffer = "";

                    MessageReceived?.Invoke(
                        connectionId,
                        "SERIAL ERROR: Buffer overflow");
                }
            }
            catch (Exception ex)
            {
                MessageReceived?.Invoke(
                    connectionId,
                    $"SERIAL ERROR: {ex.Message}");
            }
        }
    }

    public void Disconnect()
    {
        SerialPort? port;

        lock (_sync)
        {
            port = _port;

            _port = null;
            _receiveBuffer = "";

            _connectionId++;
        }

        if (port == null)
            return;

        port.DataReceived -= OnDataReceived;
        port.Dispose();
    }

    public void Dispose()
    {
        Disconnect();
    }
}
