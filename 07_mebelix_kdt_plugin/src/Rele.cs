// USB-TTL (CH340) + Low-level rele. TXD BREAK -> 0V -> rele yonadi (USB RELE\YORIQNOMA.md).
// Port yopilsa yoki dastur yopilsa rele o'chadi.
using System;
using System.IO.Ports;
using System.Management;

namespace Mebelix.KdtQoshimcha
{
    public class Rele : IDisposable
    {
        SerialPort sp;
        public string Port { get { return sp != null && sp.IsOpen ? sp.PortName : ""; } }
        public bool Ulangan { get { return sp != null && sp.IsOpen; } }
        public bool Yoniq { get; private set; }
        public string Xato = "";

        public static string Ch340Top()
        {
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_PnPEntity WHERE Name LIKE '%(COM%' AND (Name LIKE '%CH340%' OR Name LIKE '%CH341%' OR PNPDeviceID LIKE '%VID_1A86%')"))
                    foreach (ManagementObject o in s.Get())
                    {
                        string n = (string)o["Name"];
                        int a = n.LastIndexOf("(COM"), b = n.LastIndexOf(')');
                        if (a >= 0 && b > a) return n.Substring(a + 1, b - a - 1);
                    }
            }
            catch { }
            return "";
        }

        /// <param name="taqiqlangan">KDT ning PLC porti (masalan COM2) — unga HECH QACHON ulanilmaydi.</param>
        public bool Ulan(string port, string taqiqlangan)
        {
            Uz();
            if (string.IsNullOrEmpty(port)) port = Ch340Top();
            if (string.IsNullOrEmpty(port)) { Xato = "CH340 topilmadi"; return false; }
            if (!string.IsNullOrEmpty(taqiqlangan) && string.Equals(port.Trim(), taqiqlangan.Trim(), StringComparison.OrdinalIgnoreCase))
            { Xato = port + " — bu KDT ning PLC porti, rele uchun ishlatilmaydi"; return false; }
            try
            {
                sp = new SerialPort(port, 9600);
                sp.DtrEnable = false; sp.RtsEnable = false;
                sp.Open();
                Ochir();
                Xato = "";
                return true;
            }
            catch (Exception e) { Xato = port + ": " + e.Message; sp = null; return false; }
        }

        public void Yoq() { Yoz(true); }
        public void Ochir() { Yoz(false); }

        void Yoz(bool h)
        {
            if (!Ulangan) { Yoniq = false; return; }
            try { sp.BreakState = h; Yoniq = h; }
            catch (Exception e) { Xato = e.Message; Uz(); }
        }

        public void Uz()
        {
            if (sp == null) return;
            try { if (sp.IsOpen) { sp.BreakState = false; sp.Close(); } } catch { }
            sp = null; Yoniq = false;
        }

        public void Dispose() { Uz(); }
    }
}
