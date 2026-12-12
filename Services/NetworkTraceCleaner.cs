using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading.Tasks;

namespace SteamCleaner.Services
{
    public class NetworkTraceCleaner
    {
        private readonly Logger _logger;

        public NetworkTraceCleaner(Logger logger)
        {
            _logger = logger;
        }

        public async Task<NetworkCleanResult> CleanAllAsync()
        {
            var result = new NetworkCleanResult();

            result.DnsCacheCleared = await ClearDnsCacheAsync();
            result.ArpCacheCleared = await ClearArpCacheAsync();
            result.NetshLogsCleared = await ClearNetshLogsAsync();
            result.TcpConnectionsReset = await ResetTcpConnectionsAsync();
            result.WinsockReset = await ResetWinsockAsync();
            result.IpConfigReleased = await ReleaseRenewIpConfigAsync();

            return result;
        }

        public async Task<bool> ClearDnsCacheAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.LogInfo("Clearing DNS cache...");

                    var result = RunCommand("ipconfig.exe", "/flushdns");

                    if (result)
                    {
                        _logger.LogDeleted("DNS cache cleared via ipconfig");
                        return true;
                    }

                    var psResult = RunPowerShellCommand("Clear-DnsClientCache");
                    if (psResult)
                    {
                        _logger.LogDeleted("DNS cache cleared via PowerShell");
                        return true;
                    }

                    return false;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Clear DNS cache failed");
                    return false;
                }
            });
        }

        public async Task<bool> ClearArpCacheAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.LogInfo("Clearing ARP cache...");

                    var result = RunCommand("netsh.exe", "interface ip delete arpcache");

                    if (result)
                    {
                        _logger.LogDeleted("ARP cache cleared");
                        return true;
                    }

                    return false;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Clear ARP cache failed");
                    return false;
                }
            });
        }

        public async Task<bool> ClearNetshLogsAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.LogInfo("Clearing netsh diagnostic logs...");

                    RunCommand("netsh.exe", "trace stop");
                    RunCommand("netsh.exe", "trace delete");

                    var commands = new[]
                    {
                        "netsh winsock reset catalog",
                        "netsh int ip reset",
                        "netsh int ipv6 reset",
                        "netsh int portproxy reset",
                        "netsh branchcache flush"
                    };

                    foreach (var cmd in commands)
                    {
                        RunPowerShellCommand(cmd);
                    }

                    _logger.LogDeleted("Netsh logs and configuration reset");
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Clear netsh logs failed");
                    return false;
                }
            });
        }

        public async Task<bool> ResetTcpConnectionsAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.LogInfo("Resetting TCP connections...");

                    var connections = GetActiveTcpConnections();

                    _logger.LogInfo($"Found {connections.Count} active TCP connections");

                    foreach (var conn in connections.Take(10))
                    {
                        _logger.LogInfo($"  {conn.LocalAddress}:{conn.LocalPort} -> {conn.RemoteAddress}:{conn.RemotePort} ({conn.State})");
                    }

                    RunCommand("netsh.exe", "int ip reset");

                    _logger.LogDeleted("TCP/IP stack reset (reboot required for full effect)");
                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Reset TCP connections failed");
                    return false;
                }
            });
        }

        public async Task<bool> ResetWinsockAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.LogInfo("Resetting Winsock catalog...");

                    var result = RunCommand("netsh.exe", "winsock reset catalog");

                    if (result)
                    {
                        _logger.LogDeleted("Winsock catalog reset (reboot required)");
                        return true;
                    }

                    return false;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Reset Winsock failed");
                    return false;
                }
            });
        }

        public async Task<bool> ReleaseRenewIpConfigAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.LogInfo("Releasing and renewing IP configuration...");

                    RunCommand("ipconfig.exe", "/release");

                    var result = RunCommand("ipconfig.exe", "/renew");

                    if (result)
                    {
                        _logger.LogDeleted("IP configuration released and renewed");
                        return true;
                    }

                    return false;
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "IP config release/renew failed");
                    return false;
                }
            });
        }

        public async Task<List<NetworkAdapterInfo>> GetNetworkAdaptersAsync()
        {
            return await Task.Run(() =>
            {
                var adapters = new List<NetworkAdapterInfo>();

                try
                {
                    var nics = NetworkInterface.GetAllNetworkInterfaces()
                        .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                                   n.NetworkInterfaceType != NetworkInterfaceType.Loopback);

                    foreach (var nic in nics)
                    {
                        var props = nic.GetIPProperties();
                        var macAddress = nic.GetPhysicalAddress().ToString();

                        adapters.Add(new NetworkAdapterInfo
                        {
                            Name = nic.Name,
                            Description = nic.Description,
                            MacAddress = FormatMacAddress(macAddress),
                            RawMacAddress = macAddress,
                            Type = nic.NetworkInterfaceType.ToString(),
                            Speed = nic.Speed
                        });
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Get network adapters failed");
                }

                return adapters;
            });
        }

        public async Task<bool> RandomizeMacAddressAsync(string adapterName)
        {
            return await Task.Run(() =>
            {
                try
                {
                    _logger.LogWarning($"Attempting to randomize MAC address for: {adapterName}");

                    var random = new Random();
                    var macBytes = new byte[6];
                    random.NextBytes(macBytes);

                    macBytes[0] = (byte)(macBytes[0] | 0x02);
                    macBytes[0] = (byte)(macBytes[0] & ~0x01);

                    var newMac = BitConverter.ToString(macBytes).Replace("-", ":");

                    var psCommand = $@"
                        $adapter = Get-NetAdapter -Name '{adapterName.Replace("'", "''")}' -ErrorAction SilentlyContinue
                        if ($adapter) {{
                            $mac = '{newMac}'
                            Set-NetAdapter -Name '{adapterName.Replace("'", "''")}' -MacAddress $mac -Confirm:$false
                            Write-Host 'MAC address changed to: ' $mac
                        }}";

                    var result = RunPowerShellCommand(psCommand);

                    if (result)
                    {
                        _logger.LogDeleted($"MAC address randomized for {adapterName}: {newMac}");
                        return true;
                    }
                    else
                    {
                        _logger.LogWarning($"Could not randomize MAC for {adapterName}. Adapter may not support MAC spoofing.");
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogException(ex, "Randomize MAC address failed");
                    return false;
                }
            });
        }

        private List<TcpConnectionInfo> GetActiveTcpConnections()
        {
            var connections = new List<TcpConnectionInfo>();

            try
            {
                var ipProperties = IPGlobalProperties.GetIPGlobalProperties();
                var tcpConnections = ipProperties.GetActiveTcpConnections();

                foreach (var conn in tcpConnections)
                {
                    connections.Add(new TcpConnectionInfo
                    {
                        LocalAddress = conn.LocalEndPoint.Address.ToString(),
                        LocalPort = conn.LocalEndPoint.Port,
                        RemoteAddress = conn.RemoteEndPoint.Address.ToString(),
                        RemotePort = conn.RemoteEndPoint.Port,
                        State = conn.State.ToString()
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogException(ex, "Get TCP connections failed");
            }

            return connections;
        }

        private bool RunCommand(string fileName, string arguments)
        {
            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = fileName,
                        Arguments = arguments,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                process.WaitForExit();

                return process.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        private bool RunPowerShellCommand(string command)
        {
            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "powershell.exe",
                        Arguments = $"-ExecutionPolicy Bypass -Command \"{command}\"",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };

                process.Start();
                process.WaitForExit();

                return process.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }

        private string FormatMacAddress(string rawMac)
        {
            if (rawMac.Length != 12)
                return rawMac;

            return string.Join(":", Enumerable.Range(0, 6)
                .Select(i => rawMac.Substring(i * 2, 2)));
        }
    }

    public class NetworkCleanResult
    {
        public bool DnsCacheCleared { get; set; }
        public bool ArpCacheCleared { get; set; }
        public bool NetshLogsCleared { get; set; }
        public bool TcpConnectionsReset { get; set; }
        public bool WinsockReset { get; set; }
        public bool IpConfigReleased { get; set; }

        public bool AllSuccessful => DnsCacheCleared && ArpCacheCleared && NetshLogsCleared;
    }

    public class NetworkAdapterInfo
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public string MacAddress { get; set; }
        public string RawMacAddress { get; set; }
        public string Type { get; set; }
        public long Speed { get; set; }
    }

    public class TcpConnectionInfo
    {
        public string LocalAddress { get; set; }
        public int LocalPort { get; set; }
        public string RemoteAddress { get; set; }
        public int RemotePort { get; set; }
        public string State { get; set; }
    }
}
