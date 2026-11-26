using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;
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

    public static List<PortInfo> Describe(
        IEnumerable<string> portNames)
    {
        var details = OperatingSystem.IsWindows()
            ? ReadWindowsDetails()
            : new Dictionary<string, (string, bool)>();

        return portNames
            .Select(name =>
            {
                if (details.TryGetValue(name,
                        out var detail))
                {
                    return new PortInfo(
                        name, detail.Item1, detail.Item2);
                }

                bool usb =
                    name.Contains("usbserial",
                        StringComparison.OrdinalIgnoreCase) ||
                    name.Contains("usbmodem",
                        StringComparison.OrdinalIgnoreCase);

                return new PortInfo(name, null, usb);
            })
            .OrderBy(p => p.Name.StartsWith("COM",
                    StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(p.Name.AsSpan(3), out int n)
                    ? n
                    : int.MaxValue)
            .ThenBy(p => p.Name, StringComparer.Ordinal)
            .ToList();
    }

    // Windows cihaz kayitlarindan COM portlarinin adini okur.
    // Ornek: COM5 -> "USB-SERIAL CH340", USB-seri = evet
    [SupportedOSPlatform("windows")]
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

    [SupportedOSPlatform("windows")]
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

    [SupportedOSPlatform("windows")]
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

    [SupportedOSPlatform("windows")]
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
