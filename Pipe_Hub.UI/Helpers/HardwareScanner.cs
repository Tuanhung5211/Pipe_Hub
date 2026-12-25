using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Pipe_Hub.UI.Helpers;

/// <summary>
/// Quét phần cứng máy bằng API Windows thuần (registry + kernel32),
/// thay cho WebGL/WebGPU trên trình duyệt. Không cần thêm NuGet.
/// </summary>
public static class HardwareScanner
{
    public sealed record ScanResult(
        string CpuName,
        int Cores,
        decimal RamGb,
        IReadOnlyList<string> Gpus,
        string? BestGpu,
        bool HasDiscreteGpu,
        bool OnlyIntegratedDetected);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private class MemoryStatusEx
    {
        public uint dwLength = (uint)Marshal.SizeOf(typeof(MemoryStatusEx));
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatusEx lpBuffer);

    public static ScanResult Scan()
    {
        var cpuName = ReadCpuName();
        var cores = Environment.ProcessorCount;
        var ramGb = ReadRamGb();
        var gpus = ReadGpuNames();

        var best = gpus.FirstOrDefault(IsDiscreteGpu) ?? gpus.FirstOrDefault();
        var hasDiscrete = gpus.Any(IsDiscreteGpu);

        return new ScanResult(
            CpuName: cpuName,
            Cores: cores,
            RamGb: ramGb,
            Gpus: gpus,
            BestGpu: best,
            HasDiscreteGpu: hasDiscrete,
            OnlyIntegratedDetected: gpus.Count > 0 && !hasDiscrete);
    }

    public static bool IsDiscreteGpu(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        var v = name.ToLowerInvariant();
        return v.Contains("nvidia") || v.Contains("geforce")
            || System.Text.RegularExpressions.Regex.IsMatch(v, @"\brtx\b|\bgtx\b|\brx\s*\d{4}")
            || System.Text.RegularExpressions.Regex.IsMatch(v, @"arc\s*[ab]\d{3}");
    }

    public static bool LooksIntegrated(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        if (IsDiscreteGpu(name)) return false;
        var v = name.ToLowerInvariant();
        return v.Contains("intel") || v.Contains("uhd") || v.Contains("iris")
            || v.Contains("hd graphics") || v.Contains("arc graphics")
            || (v.Contains("radeon") && v.Contains("graphics"));
    }

    private static string ReadCpuName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(
                @"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            return key?.GetValue("ProcessorNameString") as string ?? "CPU không xác định";
        }
        catch
        {
            return "CPU không xác định";
        }
    }

    private static decimal ReadRamGb()
    {
        try
        {
            var status = new MemoryStatusEx();
            if (GlobalMemoryStatusEx(status) && status.ullTotalPhys > 0)
                return Math.Round(status.ullTotalPhys / 1073741824m, 0);
        }
        catch
        {
            // bỏ qua — trả 0
        }
        return 0m;
    }

    private static List<string> ReadGpuNames()
    {
        var names = new List<string>();
        try
        {
            const string classKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
            using var root = Registry.LocalMachine.OpenSubKey(classKey);
            if (root is null) return names;

            foreach (var subName in root.GetSubKeyNames().OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                using var sub = root.OpenSubKey(subName);
                var desc = sub?.GetValue("DriverDesc") as string;
                if (string.IsNullOrWhiteSpace(desc)) continue;
                desc = desc.Trim();
                if (!names.Contains(desc, StringComparer.OrdinalIgnoreCase))
                    names.Add(desc);
            }
        }
        catch
        {
            // registry có thể bị chặn — trả danh sách rỗng
        }
        return names;
    }
}
