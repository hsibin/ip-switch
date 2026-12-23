using System;

namespace IPSwitcher
{
    public class Profile
    {
        public string Name { get; set; }
        public string AdapterId { get; set; }
        public string AdapterName { get; set; }
        public bool Dhcp { get; set; }
        public string IpAddress { get; set; }
        public string SubnetMask { get; set; }
        public string Gateway { get; set; }
        public string Dns1 { get; set; }
        public string Dns2 { get; set; }

        public Profile Clone()
        {
            return new Profile
            {
                Name = this.Name,
                AdapterId = this.AdapterId,
                AdapterName = this.AdapterName,
                Dhcp = this.Dhcp,
                IpAddress = this.IpAddress,
                SubnetMask = this.SubnetMask,
                Gateway = this.Gateway,
                Dns1 = this.Dns1,
                Dns2 = this.Dns2
            };
        }

        public string Summary
        {
            get
            {
                if (this.Dhcp) return "DHCP 自动获取";
                return string.IsNullOrEmpty(this.IpAddress) ? "未配置" : this.IpAddress;
            }
        }
    }
}
