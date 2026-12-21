// MebeliX Boot sinov v2 — alohida AppDomain da PanelSaw.Base faqat xotiradan.
// KDT mashinasidagi haqiqiy vaziyatni simulyatsiya qiladi:
// - PanelSaw.Base faqat byte[] orqali yuklangan (diskda topilmaydi)
// - Plugin LoadFrom bilan yuklanadi
// - AssemblyResolve handler bor/yo'qligi test qilinadi
using System;
using System.IO;
using System.Reflection;

class BootSinov2 : MarshalByRefObject
{
    public string IshgaTush(string psBasePath, string pluginPath, string bootPath, bool handlerBilan)
    {
        try
        {
            // 1. PanelSaw.Base ni byte[] orqali yuklash (KDT kabi)
            byte[] psBytes = File.ReadAllBytes(psBasePath);
            Assembly psAsm = Assembly.Load(psBytes);
            string natija = "PanelSaw.Base yuklandi: " + psAsm.FullName + " (xotiradan, Location='" + psAsm.Location + "')\n";

            // 2. Handler qo'yish (agar kerak)
            if (handlerBilan)
            {
                AppDomain.CurrentDomain.AssemblyResolve += delegate(object s, ResolveEventArgs e)
                {
                    string nom = new AssemblyName(e.Name).Name;
                    foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (string.Equals(a.GetName().Name, nom, StringComparison.OrdinalIgnoreCase))
                            return a;
                    }
                    return null;
                };
                natija += "AssemblyResolve handler qo'yildi\n";
            }

            // 3. Plugin yuklash
            natija += "Plugin yuklash: " + pluginPath + "\n";
            Assembly pluginAsm;
            try
            {
                pluginAsm = Assembly.LoadFrom(pluginPath);
            }
            catch (Exception x)
            {
                natija += "LoadFrom XATO: " + x.GetType().Name + ": " + x.Message + "\n";
                return natija;
            }

            // 4. GetTypes
            Type[] tiplar;
            try
            {
                tiplar = pluginAsm.GetTypes();
                natija += "GetTypes OK: " + tiplar.Length + " tip\n";
            }
            catch (ReflectionTypeLoadException rtl)
            {
                natija += "GetTypes XATO (ReflectionTypeLoadException):\n";
                foreach (Exception le in rtl.LoaderExceptions)
                {
                    if (le != null) natija += "  - " + le.Message + "\n";
                }
                return natija;
            }

            // 5. IProcessCallback qidirish
            Type ipc = psAsm.GetType("PanelSaw.Base.IProcessCallback");
            if (ipc == null) { natija += "XATO: IProcessCallback psAsm da topilmadi\n"; return natija; }

            foreach (Type t in tiplar)
            {
                if (!t.IsAbstract && t.IsClass && ipc.IsAssignableFrom(t))
                {
                    natija += "IProcessCallback topildi: " + t.FullName + "\n";

                    // 6. Instantiate
                    try
                    {
                        object obj = Activator.CreateInstance(t);
                        natija += "CreateInstance OK: " + obj.GetType().FullName + "\n";
                    }
                    catch (Exception x)
                    {
                        string msg = x.InnerException != null ? x.InnerException.Message : x.Message;
                        natija += "CreateInstance XATO: " + msg + "\n";
                    }
                    return natija;
                }
            }
            natija += "IProcessCallback topilmadi (hech bir tip mos emas)\n";

            // Debug: tekshirish - plugin IProcessCallback qaysi assembly dan?
            foreach (Type t in tiplar)
            {
                foreach (Type iface in t.GetInterfaces())
                {
                    if (iface.Name == "IProcessCallback")
                    {
                        natija += "DEBUG: " + t.FullName + " IProcessCallback -> " + iface.Assembly.FullName + " (Location='" + iface.Assembly.Location + "')\n";
                        natija += "DEBUG: psAsm IProcessCallback -> " + ipc.Assembly.FullName + " (Location='" + ipc.Assembly.Location + "')\n";
                        natija += "DEBUG: same assembly? " + (iface.Assembly == ipc.Assembly) + "\n";
                    }
                }
            }
            return natija;
        }
        catch (Exception x)
        {
            return "UMUMIY XATO: " + x + "\n";
        }
    }
}

class Program
{
    static void Main(string[] args)
    {
        string baza = AppDomain.CurrentDomain.BaseDirectory;
        string psBase = Path.Combine(baza, "PanelSaw.Base.dll");
        string pluginDll = Path.Combine(baza, "plugin_mebelix", "Mebelix.KdtQoshimcha.dll");
        string bootDll = Path.Combine(baza, "MebelixBoot.dll");

        Console.WriteLine("=== MebeliX Boot sinov v2 ===\n");

        // Sinov 1: HANDLERSIZ (alohida AppDomain)
        Console.WriteLine("--- SINOV 1: HANDLERSIZ ---");
        string natija1 = SinovQil(baza, psBase, pluginDll, bootDll, false);
        Console.WriteLine(natija1);

        // Sinov 2: HANDLER BILAN (alohida AppDomain)
        Console.WriteLine("--- SINOV 2: HANDLER BILAN ---");
        string natija2 = SinovQil(baza, psBase, pluginDll, bootDll, true);
        Console.WriteLine(natija2);

        Console.WriteLine("=== Yakunlandi ===");
    }

    static string SinovQil(string baza, string psBase, string pluginDll, string bootDll, bool handler)
    {
        // Alohida AppDomain yaratish — PanelSaw.Base diskdan TOPILMASLIGI uchun
        // ApplicationBase ni boshqa papkaga o'rnatamiz
        string vaqtincha = Path.Combine(Path.GetTempPath(), "mebelix_boot_sinov_" + (handler ? "2" : "1"));
        if (Directory.Exists(vaqtincha)) Directory.Delete(vaqtincha, true);
        Directory.CreateDirectory(vaqtincha);

        // Faqat test harness DLL ni nusxalash (PanelSaw.Base EMAS!)
        File.Copy(Assembly.GetExecutingAssembly().Location, Path.Combine(vaqtincha, "BootSinov2.exe"), true);

        AppDomainSetup setup = new AppDomainSetup();
        setup.ApplicationBase = vaqtincha; // PanelSaw.Base bu yerda YO'Q — probing topilmaydi
        setup.PrivateBinPath = "";

        AppDomain dom = AppDomain.CreateDomain("sinov_" + (handler ? "2" : "1"), null, setup);
        try
        {
            BootSinov2 sinov = (BootSinov2)dom.CreateInstanceFromAndUnwrap(
                Assembly.GetExecutingAssembly().Location,
                typeof(BootSinov2).FullName);
            return sinov.IshgaTush(psBase, pluginDll, bootDll, handler);
        }
        catch (Exception x)
        {
            return "AppDomain XATO: " + x.Message + "\n";
        }
        finally
        {
            AppDomain.Unload(dom);
            try { Directory.Delete(vaqtincha, true); } catch { }
        }
    }
}
