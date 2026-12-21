// V4 to'liq sinov: boot DLL ning module initializer ga ishonib.
// Farqi: sinov kodi handler qo'ymaydi — faqat boot DLL ga ishonadi.
using System;
using System.IO;
using System.Reflection;

class V4FullIchi : MarshalByRefObject
{
    public string IshgaTush(string psBasePath, string pluginPapka, string bootDllYol)
    {
        string s = "";
        try
        {
            // 1. PanelSaw.Base byte[] yuklash
            byte[] psBytes = File.ReadAllBytes(psBasePath);
            Assembly psAsm = Assembly.Load(psBytes);
            s += "1. PanelSaw.Base yuklandi (xotira)\n";

            // Debug handler — faqat monitoring uchun (resolve qilmaydi, faqat log)
            AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs e) {
                // Bu handler hech narsa qaytarmaydi — faqat kuzatish
                return null;
            };

            // 2. ProcessCallbackManager mantigi
            string[] fayllar = Directory.GetFiles(pluginPapka, "*.dll");
            Array.Sort(fayllar);
            s += "2. Fayllar: " + string.Join(", ", Array.ConvertAll(fayllar, Path.GetFileName)) + "\n";

            Type ipc = psAsm.GetType("PanelSaw.Base.IProcessCallback");
            object topilgan = null;

            foreach (string dll in fayllar)
            {
                string nom = Path.GetFileName(dll);
                s += "\n--- " + nom + " ---\n";
                try
                {
                    Assembly asm = Assembly.LoadFrom(dll);
                    s += "LoadFrom OK\n";

                    // Boot DLL dan Mebelix.Boot.Yoq() mavjudmi tekshirish
                    Type bootTip = asm.GetType("Mebelix.Boot");
                    if (bootTip != null)
                    {
                        FieldInfo qf = bootTip.GetField("qoyildi", BindingFlags.Static | BindingFlags.NonPublic);
                        if (qf != null) s += "Boot.qoyildi = " + qf.GetValue(null) + "\n";
                    }

                    Type[] tiplar;
                    try
                    {
                        tiplar = asm.GetTypes();
                        s += "GetTypes OK: " + tiplar.Length + " tip\n";
                    }
                    catch (ReflectionTypeLoadException rtl)
                    {
                        s += "GetTypes XATO:\n";
                        foreach (var le in rtl.LoaderExceptions)
                            if (le != null) s += "  " + le.Message + "\n";

                        // Boot bayroq tekshirish
                        if (bootTip != null)
                        {
                            FieldInfo qf2 = bootTip.GetField("qoyildi", BindingFlags.Static | BindingFlags.NonPublic);
                            if (qf2 != null) s += "Boot.qoyildi (xatodan keyin) = " + qf2.GetValue(null) + "\n";
                        }
                        continue;
                    }

                    // IProcessCallback qidirish
                    foreach (Type t in tiplar)
                    {
                        if (!t.IsAbstract && t.IsClass)
                        {
                            bool mos = false;
                            try { mos = ipc.IsAssignableFrom(t); } catch { }
                            if (mos)
                            {
                                s += "IProcessCallback: " + t.FullName + "\n";
                                try
                                {
                                    topilgan = Activator.CreateInstance(t);
                                    s += "CreateInstance OK\n";
                                }
                                catch (Exception cx)
                                {
                                    string msg = cx.InnerException != null ? cx.InnerException.Message : cx.Message;
                                    s += "CreateInstance: " + msg + "\n";
                                }
                                break;
                            }
                        }
                    }
                    if (topilgan != null) break;
                }
                catch (Exception x) { s += "XATO: " + x.Message + "\n"; }
            }

            s += "\nNATIJA: " + (topilgan != null
                ? "MUVAFFAQIYAT — " + topilgan.GetType().FullName
                : "MUVAFFAQIYATSIZ") + "\n";
        }
        catch (Exception x) { s += "UMUMIY: " + x + "\n"; }
        return s;
    }
}

class V4Full
{
    static void Main()
    {
        Console.WriteLine("=== V4 to'liq sinov (boot module initializer) ===\n");
        string baza = AppDomain.CurrentDomain.BaseDirectory;

        string vaqt = Path.Combine(Path.GetTempPath(), "v4full_" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(vaqt);
        string pluginDir = Path.Combine(vaqt, "plugin");
        Directory.CreateDirectory(pluginDir);

        File.Copy(Assembly.GetExecutingAssembly().Location, Path.Combine(vaqt, "V4Full.exe"), true);
        File.Copy(Path.Combine(baza, "0_MebelixBoot.dll"), Path.Combine(pluginDir, "0_MebelixBoot.dll"), true);
        File.Copy(Path.Combine(baza, "plugin_mebelix", "Mebelix.KdtQoshimcha.dll"), Path.Combine(pluginDir, "Mebelix.KdtQoshimcha.dll"), true);

        var setup = new AppDomainSetup();
        setup.ApplicationBase = vaqt;
        var dom = AppDomain.CreateDomain("v4full", null, setup);
        try
        {
            var sinov = (V4FullIchi)dom.CreateInstanceFromAndUnwrap(
                Path.Combine(vaqt, "V4Full.exe"),
                typeof(V4FullIchi).FullName);
            Console.WriteLine(sinov.IshgaTush(
                Path.Combine(baza, "PanelSaw.Base.dll"),
                pluginDir,
                Path.Combine(baza, "0_MebelixBoot.dll")));
        }
        finally
        {
            AppDomain.Unload(dom);
            try { Directory.Delete(vaqt, true); } catch { }
        }
    }
}
