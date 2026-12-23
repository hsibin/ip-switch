using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;

namespace IPSwitcher
{
    public class AdapterInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Ip { get; set; }
        public string Mask { get; set; }
        public string Gateway { get; set; }
        public string Dns1 { get; set; }
        public string Dns2 { get; set; }
        public bool Dhcp { get; set; }
        public string Status { get; set; }

        public override string ToString()
        {
            return this.Name + "  [" + (this.Ip ?? "无 IPv4") + "]  (" + (this.Status ?? "未知") + ")";
        }
    }

    public static class NetworkManager
    {
        public static List<AdapterInfo> GetAdapters()
        {
            List<AdapterInfo> result = new List<AdapterInfo>();
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                IPInterfaceProperties props = nic.GetIPProperties();
                if (props == null) continue;

                AdapterInfo info = new AdapterInfo();
                info.Id = nic.Id;
                info.Name = nic.Name;
                info.Status = nic.OperationalStatus == OperationalStatus.Up ? "已连接"
                            : (nic.OperationalStatus == OperationalStatus.Down ? "已断开"
                            : nic.OperationalStatus.ToString());

                foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                    if (IsApipa(ua.Address)) continue;
                    info.Ip = ua.Address.ToString();
                    if (ua.IPv4Mask != null) info.Mask = ua.IPv4Mask.ToString();
                    break;
                }

                foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
                {
                    if (gw.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    {
                        info.Gateway = gw.Address.ToString();
                        break;
                    }
                }

                List<string> dns = new List<string>();
                foreach (IPAddress addr in props.DnsAddresses)
                {
                    if (addr.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                        dns.Add(addr.ToString());
                }
                if (dns.Count > 0) info.Dns1 = dns[0];
                if (dns.Count > 1) info.Dns2 = dns[1];

                try
                {
                    IPv4InterfaceProperties ipv4 = props.GetIPv4Properties();
                    info.Dhcp = ipv4 != null && ipv4.IsDhcpEnabled;
                }
                catch
                {
                    info.Dhcp = false;
                }

                result.Add(info);
            }
            return result;
        }

        public static string Validate(Profile p)
        {
            if (p == null) return "方案为空。";
            if (string.IsNullOrEmpty(p.Name)) return "请填写方案名称。";
            if (string.IsNullOrEmpty(p.AdapterId)) return "请选择目标网卡。";
            if (p.Dhcp) return null;

            if (!IsIPv4(p.IpAddress)) return "IPv4 地址不合法。";
            if (!IsIPv4(p.SubnetMask) || !IsContiguousMask(p.SubnetMask)) return "子网掩码不合法（需为连续掩码，如 255.255.255.0）。";
            if (!string.IsNullOrEmpty(p.Gateway) && !IsIPv4(p.Gateway)) return "默认网关不合法。";
            if (!string.IsNullOrEmpty(p.Dns1) && !IsIPv4(p.Dns1)) return "首选 DNS 不合法。";
            if (!string.IsNullOrEmpty(p.Dns2) && !IsIPv4(p.Dns2)) return "备用 DNS 不合法。";
            if (string.IsNullOrEmpty(p.Dns1) && !string.IsNullOrEmpty(p.Dns2))
                return "填写备用 DNS 前请先填写首选 DNS。";
            return null;
        }

        public static string Apply(Profile p)
        {
            string error = Validate(p);
            if (error != null) return error;

            List<AdapterInfo> adapters = GetAdapters();
            string adapterName = null;
            foreach (AdapterInfo a in adapters)
            {
                if (string.Equals(a.Id, p.AdapterId, StringComparison.OrdinalIgnoreCase))
                {
                    adapterName = a.Name;
                    break;
                }
            }
            if (adapterName == null)
                return "目标网卡未找到或已断开，请重新选择网卡。";

            string name = "\"" + adapterName.Replace("\"", "") + "\"";
            List<string> commands = new List<string>();

            if (p.Dhcp)
            {
                commands.Add("interface ipv4 set address name=" + name + " dhcp");
                commands.Add("interface ipv4 set dnsservers name=" + name + " dhcp");
            }
            else
            {
                string gw = string.IsNullOrEmpty(p.Gateway) ? "none" : p.Gateway.Trim();
                commands.Add("interface ipv4 set address name=" + name + " static " +
                             p.IpAddress.Trim() + " " + p.SubnetMask.Trim() + " " + gw);
                if (string.IsNullOrEmpty(p.Dns1))
                {
                    commands.Add("interface ipv4 set dnsservers name=" + name + " static none");
                }
                else
                {
                    commands.Add("interface ipv4 set dnsservers name=" + name + " static " +
                                 p.Dns1.Trim() + " primary");
                    if (!string.IsNullOrEmpty(p.Dns2))
                        commands.Add("interface ipv4 add dnsservers name=" + name + " static " +
                                     p.Dns2.Trim() + " index=2");
                }
            }

            foreach (string cmd in commands)
            {
                error = RunNetsh(cmd);
                if (error != null) return error;
            }
            return null;
        }

        public static string FindAdapterName(string adapterId)
        {
            foreach (AdapterInfo a in GetAdapters())
            {
                if (string.Equals(a.Id, adapterId, StringComparison.OrdinalIgnoreCase))
                    return a.Name;
            }
            return null;
        }

        public static string SetAdapterAdminState(string adapterId, bool enable)
        {
            string adapterName = FindAdapterName(adapterId);
            if (adapterName == null) return "目标网卡未找到。";
            string escaped = adapterName.Replace("'", "''");
            string script = (enable ? "Enable-NetAdapter" : "Disable-NetAdapter") +
                            " -Name '" + escaped + "' -Confirm:$false -ErrorAction Stop";
            string output;
            return RunCommand("powershell",
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" + script + "\"",
                out output);
        }

        public static bool? GetAdminState(string adapterId)
        {
            string adapterName = FindAdapterName(adapterId);
            if (adapterName == null) return null;
            string escaped = adapterName.Replace("'", "''");
            string script = "(Get-NetAdapter -Name '" + escaped + "' -ErrorAction Stop).AdminStatus";
            string output;
            string error = RunCommand("powershell",
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" + script + "\"",
                out output);
            if (error != null || output == null) return null;
            if (output.Contains("Disabled")) return false;
            if (output.Contains("Enabled")) return true;
            return null;
        }

        private static string RunNetsh(string args)
        {
            string output;
            return RunCommand("netsh", args, out output);
        }

        private static string RunCommand(string file, string args, out string output)
        {
            output = null;
            ProcessStartInfo psi = new ProcessStartInfo(file, args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            try
            {
                Encoding enc = file == "netsh" ? Encoding.GetEncoding(936) : Encoding.Default;
                psi.StandardOutputEncoding = enc;
                psi.StandardErrorEncoding = enc;
            }
            catch
            {
                psi.StandardOutputEncoding = Encoding.Default;
                psi.StandardErrorEncoding = Encoding.Default;
            }

            try
            {
                using (Process proc = Process.Start(psi))
                {
                    if (proc == null) return "无法启动 " + file + "，请确认以管理员身份运行。";
                    output = proc.StandardOutput.ReadToEnd();
                    string errOut = proc.StandardError.ReadToEnd();
                    if (!proc.WaitForExit(20000))
                    {
                        proc.Kill();
                        return file + " 执行超时。";
                    }
                    if (proc.ExitCode != 0)
                    {
                        string detail = string.IsNullOrEmpty(errOut) ? output : errOut;
                        if (string.IsNullOrEmpty(detail)) detail = "退出码 " + proc.ExitCode;
                        return "命令失败：" + detail.Trim();
                    }
                }
            }
            catch (Exception ex)
            {
                return "执行 " + file + " 异常：" + ex.Message;
            }
            return null;
        }

        private static bool IsApipa(IPAddress addr)
        {
            byte[] b = addr.GetAddressBytes();
            return b[0] == 169 && b[1] == 254;
        }

        public static bool IsIPv4(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            text = text.Trim();
            IPAddress addr;
            if (!IPAddress.TryParse(text, out addr)) return false;
            if (addr.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
            return addr.ToString() == text;
        }

        public static bool IsContiguousMask(string text)
        {
            IPAddress addr;
            if (!IPAddress.TryParse(text, out addr)) return false;
            byte[] b = addr.GetAddressBytes();
            uint mask = ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
            uint inv = ~mask;
            return (inv & (inv + 1)) == 0;
        }
    }
}
