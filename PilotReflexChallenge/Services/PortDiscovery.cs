using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PilotReflexChallenge.Services;

// Seri port listesini kullanici icin aciklamali hale getirir.
// Sadece port adlarini ve cihaz aciklamalarini OKUR; seri
// haberlesmeye (baud, DTR/RTS, komutlar) hicbir sekilde karismaz.
public sealed record PortInfo(
    string Name,
    string? Description,
    bool IsUsbSerial)
{
    public override string ToString() =>
        string.IsNullOrWhiteSpace(Description)
            ? Name
            : $"{Name}  —  {Description}";
}

public static partial class PortDiscovery
{
    // ESP32 kartlarinda kullanilan USB-seri cevirici ureticileri.
    private static readonly HashSet<string> UsbSerialVendors =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "1A86", // WCH (CH340, CH341, CH9102)
            "10C4", // Silicon Labs (CP210x)
            "0403", // FTDI
            "303A"  // Espressif (dahili USB)
        };

    private static readonly string[] WindowsBuses =
    {
        "USB", "FTDIBUS", "BTHENUM", "ACPI"
    };

    // Windows'taki COM portlarinin adlari, numara sirasiyla
    // (COM2, COM10 ...). Yalnizca port ADLARINI okur.
    public static string[] GetPortNames()
    {
        return SerialPort.GetPortNames()
            .Where(name => name.StartsWith("COM",
                StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(PortNumber)
            .ThenBy(name => name, StringComparer.Ordinal)
            .ToArray();
    }

    private static int PortNumber(string name) =>
        int.TryParse(name.AsSpan(3), out int n)
            ? n
            : int.MaxValue;

    public static List<PortInfo> Describe(
        IEnumerable<string> portNames)
    {
        var details = ReadWindowsDetails();

        return portNames
            .Select(name =>
                details.TryGetValue(name, out var detail)
                    ? new PortInfo(
                        name, detail.Item1, detail.Item2)
                    : new PortInfo(name, null, false))
            .OrderBy(p => PortNumber(p.Name))
            .ThenBy(p => p.Name, StringComparer.Ordinal)
            .ToList();
    }

    // Windows cihaz kayitlarindan COM portlarinin adini okur.
    // Ornek: COM5 -> "USB-SERIAL CH340", USB-seri = evet
    private static Dictionary<string, (string, bool)>
        ReadWindowsDetails()
    {
        var result = new Dictionary<string, (string, bool)>(
            StringComparer.OrdinalIgnoreCase);

        var present = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        try
        {
            using var enumKey = Registry.LocalMachine
                .OpenSubKey(@"SYSTEM\CurrentControlSet\Enum");

            if (enumKey == null)
                return result;

            foreach (string bus in WindowsBuses)
            {
                using var busKey = TryOpen(enumKey, bus);

                if (busKey == null)
                    continue;

                foreach (string device in
                    SafeSubKeys(busKey))
                {
                    using var deviceKey =
                        TryOpen(busKey, device);

                    if (deviceKey == null)
                        continue;

                    var vidMatch = VidRegex().Match(device);

                    bool usbSerial = vidMatch.Success &&
                        UsbSerialVendors.Contains(
                            vidMatch.Groups[1].Value);

                    foreach (string instance in
                        SafeSubKeys(deviceKey))
                    {
                        ReadInstance(deviceKey, instance,
                            usbSerial, result, present);
                    }
                }
            }
        }
        catch
        {
            // Kayit okunamazsa sadece port adlari gosterilir.
        }

        return result;
    }

    private static void ReadInstance(
        RegistryKey deviceKey,
        string instance,
        bool usbSerial,
        Dictionary<string, (string, bool)> result,
        HashSet<string> present)
    {
        using var instanceKey = TryOpen(deviceKey, instance);

        if (instanceKey == null)
            return;

        using var parameters =
            TryOpen(instanceKey, "Device Parameters");

        if (parameters?.GetValue("PortName")
            is not string portName)
        {
            return;
        }

        // "Control" alt anahtari yalnizca takili cihazlarda olur.
        // Ayni COM adini kullanmis eski cihazlar geride kalir.
        using var control = TryOpen(instanceKey, "Control");

        bool isPresent = control != null;

        if (result.ContainsKey(portName) &&
            (present.Contains(portName) || !isPresent))
        {
            return;
        }

        string description = CleanName(
            instanceKey.GetValue("FriendlyName") as string ??
            instanceKey.GetValue("DeviceDesc") as string ??
            "",
            portName);

        result[portName] = (description, usbSerial);

        if (isPresent)
            present.Add(portName);
    }

    private static string CleanName(
        string name, string portName)
    {
        // "@oem12.inf,%ch340%;USB-SERIAL CH340" bicimi
        int semicolon = name.LastIndexOf(';');

        if (name.StartsWith('@') && semicolon >= 0)
            name = name[(semicolon + 1)..];

        // "USB-SERIAL CH340 (COM5)" -> "USB-SERIAL CH340"
        return name
            .Replace($"({portName})", "",
                StringComparison.OrdinalIgnoreCase)
            .Trim();
    }

    private static RegistryKey? TryOpen(
        RegistryKey parent, string name)
    {
        try
        {
            return parent.OpenSubKey(name);
        }
        catch
        {
            return null;
        }
    }

    private static string[] SafeSubKeys(RegistryKey key)
    {
        try
        {
            return key.GetSubKeyNames();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    [GeneratedRegex("VID_([0-9A-F]{4})",
        RegexOptions.IgnoreCase)]
    private static partial Regex VidRegex();
}
