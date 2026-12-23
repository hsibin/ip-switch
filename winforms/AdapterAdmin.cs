using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace IPSwitcher
{
    internal static class AdapterAdmin
    {
        private static readonly Guid DevClassNet = new Guid("4D36E972-E325-11CE-BFC1-08002BE10318");
        private const uint DIGCF_PRESENT = 0x00000002;
        private const uint DIF_PROPERTYCHANGE = 0x00000012;
        private const uint DICS_ENABLE = 0x00000001;
        private const uint DICS_DISABLE = 0x00000002;
        private const uint DICS_FLAG_GLOBAL = 0x00000001;
        private const int SPDRP_CONFIGFLAGS = 0x0000000A;
        private const int SPDRP_FRIENDLYNAME = 0x0000000C;
        private const uint CONFIGFLAG_DISABLED = 0x00000001;
        private const int ERROR_INSUFFICIENT_BUFFER = 122;

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVINFO_DATA
        {
            public uint cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_CLASSINSTALL_HEADER
        {
            public uint cbSize;
            public uint InstallFunction;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_PROPCHANGE_PARAMS
        {
            public SP_CLASSINSTALL_HEADER ClassInstallHeader;
            public uint StateChange;
            public uint Scope;
            public uint HwProfile;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

        [DllImport("setupapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetupDiEnumDeviceInfo(IntPtr deviceInfoSet, uint memberIndex, ref SP_DEVINFO_DATA deviceInfoData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetupDiGetDeviceInstanceId(IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData,
            IntPtr deviceInstanceId, uint deviceInstanceIdSize, out uint requiredSize);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetupDiGetDeviceRegistryProperty(IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData,
            uint property, out uint propertyRegDataType, IntPtr propertyBuffer, uint propertyBufferSize, out uint requiredSize);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetupDiSetClassInstallParams(IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData,
            ref SP_PROPCHANGE_PARAMS classInstallParams, uint classInstallParamsSize);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetupDiCallClassInstaller(uint installFunction, IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData);

        public static bool? GetAdminState(string adapterId, string adapterName)
        {
            IntPtr set = OpenNetDeviceSet();
            if (set == IntPtr.Zero) return null;
            try
            {
                SP_DEVINFO_DATA data;
                if (!FindDevice(set, adapterId, adapterName, out data)) return null;
                uint flags;
                if (!ReadConfigFlags(set, ref data, out flags)) return null;
                return (flags & CONFIGFLAG_DISABLED) == 0;
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
        }

        public static string SetAdminState(string adapterId, string adapterName, bool enable)
        {
            IntPtr set = OpenNetDeviceSet();
            if (set == IntPtr.Zero) return "无法枚举网络设备（错误码 " + Marshal.GetLastWin32Error() + "）。";
            try
            {
                SP_DEVINFO_DATA data;
                if (!FindDevice(set, adapterId, adapterName, out data))
                    return "未找到目标网卡的设备实例，请刷新后重试。";

                SP_PROPCHANGE_PARAMS p = new SP_PROPCHANGE_PARAMS();
                p.ClassInstallHeader.cbSize = (uint)Marshal.SizeOf(typeof(SP_CLASSINSTALL_HEADER));
                p.ClassInstallHeader.InstallFunction = DIF_PROPERTYCHANGE;
                p.StateChange = enable ? DICS_ENABLE : DICS_DISABLE;
                p.Scope = DICS_FLAG_GLOBAL;
                p.HwProfile = 0;

                if (!SetupDiSetClassInstallParams(set, ref data, ref p,
                        (uint)Marshal.SizeOf(typeof(SP_PROPCHANGE_PARAMS))))
                    return "设置网卡参数失败（错误码 " + Marshal.GetLastWin32Error() + "）。";
                if (!SetupDiCallClassInstaller(DIF_PROPERTYCHANGE, set, ref data))
                    return "切换网卡状态失败（错误码 " + Marshal.GetLastWin32Error() + "，请确认以管理员身份运行）。";
                return null;
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
        }

        private static IntPtr OpenNetDeviceSet()
        {
            Guid cls = DevClassNet;
            IntPtr set = SetupDiGetClassDevs(ref cls, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT);
            return set == new IntPtr(-1) ? IntPtr.Zero : set;
        }

        public static List<AdapterInfo> GetDisabledAdapters()
        {
            List<AdapterInfo> list = new List<AdapterInfo>();
            IntPtr set = OpenNetDeviceSet();
            if (set == IntPtr.Zero) return list;
            try
            {
                string netRoot = @"SYSTEM\CurrentControlSet\Control\Network\{4D36E972-E325-11CE-BFC1-08002BE10318}";
                using (RegistryKey root = Registry.LocalMachine.OpenSubKey(netRoot, false))
                {
                    if (root == null) return list;
                    foreach (string sub in root.GetSubKeyNames())
                    {
                        Guid parsed;
                        if (!Guid.TryParse(sub, out parsed)) continue;
                        string name = null;
                        string pnpId = null;
                        using (RegistryKey conn = root.OpenSubKey(sub + @"\Connection", false))
                        {
                            if (conn == null) continue;
                            name = conn.GetValue("Name") as string;
                            pnpId = conn.GetValue("PnPInstanceID") as string;
                        }
                        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(pnpId)) continue;

                        SP_DEVINFO_DATA data;
                        if (!FindBy(set, true, pnpId, out data)) continue;
                        uint flags;
                        if (!ReadConfigFlags(set, ref data, out flags)) continue;
                        if ((flags & CONFIGFLAG_DISABLED) == 0) continue;

                        list.Add(new AdapterInfo { Id = sub, Name = name, Status = "已禁用" });
                    }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return list;
        }

        private static bool FindDevice(IntPtr set, string adapterId, string adapterName, out SP_DEVINFO_DATA result)
        {
            string pnpId = GetPnpInstanceId(adapterId);
            if (pnpId != null && FindBy(set, true, pnpId, out result)) return true;
            if (!string.IsNullOrEmpty(adapterName) && FindBy(set, false, adapterName, out result)) return true;
            result = new SP_DEVINFO_DATA();
            return false;
        }

        private static bool FindBy(IntPtr set, bool byInstanceId, string value, out SP_DEVINFO_DATA result)
        {
            result = new SP_DEVINFO_DATA();
            for (uint i = 0; ; i++)
            {
                SP_DEVINFO_DATA data = new SP_DEVINFO_DATA();
                data.cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA));
                if (!SetupDiEnumDeviceInfo(set, i, ref data)) break;
                string candidate = ReadStringProperty(set, ref data, byInstanceId);
                if (candidate != null && string.Equals(candidate, value, StringComparison.OrdinalIgnoreCase))
                {
                    result = data;
                    return true;
                }
            }
            return false;
        }

        private static string GetPnpInstanceId(string adapterId)
        {
            if (string.IsNullOrEmpty(adapterId)) return null;
            string guid = adapterId.Trim();
            if (!guid.StartsWith("{")) guid = "{" + guid + "}";
            string path = @"SYSTEM\CurrentControlSet\Control\Network\{4D36E972-E325-11CE-BFC1-08002BE10318}\" +
                          guid + @"\Connection";
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(path, false))
                {
                    return key == null ? null : key.GetValue("PnPInstanceID") as string;
                }
            }
            catch { return null; }
        }

        private static string ReadStringProperty(IntPtr set, ref SP_DEVINFO_DATA data, bool instanceId)
        {
            uint required, regType;
            bool ok = instanceId
                ? SetupDiGetDeviceInstanceId(set, ref data, IntPtr.Zero, 0, out required)
                : SetupDiGetDeviceRegistryProperty(set, ref data, SPDRP_FRIENDLYNAME, out regType, IntPtr.Zero, 0, out required);
            if (!ok && Marshal.GetLastWin32Error() != ERROR_INSUFFICIENT_BUFFER) return null;

            IntPtr buf = Marshal.AllocHGlobal((int)(required * 2));
            try
            {
                uint actual;
                ok = instanceId
                    ? SetupDiGetDeviceInstanceId(set, ref data, buf, required, out actual)
                    : SetupDiGetDeviceRegistryProperty(set, ref data, SPDRP_FRIENDLYNAME, out regType, buf, required, out actual);
                return ok ? Marshal.PtrToStringUni(buf) : null;
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        private static bool ReadConfigFlags(IntPtr set, ref SP_DEVINFO_DATA data, out uint flags)
        {
            flags = 0;
            uint required, regType;
            if (!SetupDiGetDeviceRegistryProperty(set, ref data, SPDRP_CONFIGFLAGS, out regType,
                    IntPtr.Zero, 0, out required) && Marshal.GetLastWin32Error() != ERROR_INSUFFICIENT_BUFFER)
                return false;

            IntPtr buf = Marshal.AllocHGlobal((int)required);
            try
            {
                uint actual;
                if (!SetupDiGetDeviceRegistryProperty(set, ref data, SPDRP_CONFIGFLAGS, out regType,
                        buf, required, out actual)) return false;
                flags = (uint)Marshal.ReadInt32(buf);
                return true;
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
    }
}
