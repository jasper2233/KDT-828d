// V4 sinov: 2-DLL yechim — to'liq KDT simulyatsiya.
// Alohida AppDomain da PanelSaw.Base faqat byte[] (xotira), diskda YO'Q.
// ProcessCallbackManager mantigini takrorlaydi: Directory.GetFiles → LoadFrom → GetTypes → IsAssignableFrom.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

class V4SinovIchi : MarshalByRefObject
{
    public string IshgaTush(string psBasePath, string pluginPapka)
    {
        string s = "";
        try
        {
            // 1. PanelSaw.Base ni byte[] orqali yuklash (packer kabi)
            byte[] psBytes = File.ReadAllBytes(psBasePath);
            Assembly psAsm = Assembly.Load(psBytes);
            s += "1. PanelSaw.Base yuklandi (xotira): " + psAsm.FullName + "\n";

            Type ipc = psAsm.GetType("PanelSaw.Base.IProcessCallback");
            s += "   IProcessCallback: " + (ipc != null ? "topildi" : "TOPILMADI") + "\n";

            // 2. ProcessCallbackManager mantigi: plugin\*.dll dan IProcessCallback qidirish
            string[] fayllar = Directory.GetFiles(pluginPapka, "*.dll");
            Array.Sort(fayllar); // alfavit tartibi
            s += "2. Plugin fayllar (" + fayllar.Length + "): " + string.Join(", ", Array.ConvertAll(fayllar, Path.GetFileName)) + "\n";

            object topilganPlagin = null;
            foreach (string dll in fayllar)
            {
                string nom = Path.GetFileName(dll);
                s += "\n   --- " + nom + " ---\n";
                try
                {
                    Assembly asm = Assembly.LoadFrom(dll);
                    s += "   LoadFrom OK\n";

                    Type[] tiplar;
                    try
                    {
                        tiplar = asm.GetTypes();
                        s += "   GetTypes OK: " + tiplar.Length + " tip\n";
                    }
                    catch (ReflectionTypeLoadException rtl)
                    {
                        s += "   GetTypes XATO:\n";
                        foreach (var le in rtl.LoaderExceptions)
                            if (le != null) s += "     " + le.Message + "\n";
                        continue;
                    }

                    // IProcessCallback qidirish
                    foreach (Type t in tiplar)
                    {
                        if (t.IsAbstract || !t.IsClass) continue;
                        bool mos = false;
                        try { mos = ipc.IsAssignableFrom(t); } catch { }
                        if (mos)
                        {
                            s += "   IProcessCallback topildi: " + t.FullName + "\n";
                            try
                            {
                                topilganPlagin = Activator.CreateInstance(t);
                                s += "   CreateInstance OK!\n";
                            }
                            catch (Exception cx)
                            {
                                string msg = cx.InnerException != null ? cx.InnerException.Message : cx.Message;
                                s += "   CreateInstance: " + msg + "\n";
                            }
                            break;
                        }
                    }
                    if (topilganPlagin != null) break;
                }
                catch (Exception x)
                {
                    s += "   XATO: " + x.Message + "\n";
                }
            }

            s += "\n3. NATIJA: " + (topilganPlagin != null
                ? "MUVAFFAQIYAT — " + topilganPlagin.GetType().FullName
                : "MUVAFFAQIYATSIZ — plagin topilmadi") + "\n";
        }
        catch (Exception x) { s += "UMUMIY XATO: " + x + "\n"; }
        return s;
    }
}

class V4Sinov
{
    static void Main()
    {
        Console.WriteLine("=== V4 sinov: 2-DLL yechim ===\n");
        string baza = AppDomain.CurrentDomain.BaseDirectory;
        string psBase = Path.Combine(baza, "PanelSaw.Base.dll");

        // Vaqtincha papka (PanelSaw.Base diskda YO'Q)
        string vaqt = Path.Combine(Path.GetTempPath(), "v4sinov_" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(vaqt);
        string pluginDir = Path.Combine(vaqt, "plugin");
        Directory.CreateDirectory(pluginDir);

        // Fayllarni nusxalash (PanelSaw.Base EMAS!)
        File.Copy(Assembly.GetExecutingAssembly().Location, Path.Combine(vaqt, "V4Sinov.exe"), true);
        // Boot DLL — 0_ prefiksi bilan birinchi bo'ladi
        File.Copy(Path.Combine(baza, "0_MebelixBoot.dll"), Path.Combine(pluginDir, "0_MebelixBoot.dll"), true);
        // Asosiy plagin
        File.Copy(Path.Combine(baza, "plugin_mebelix", "Mebelix.KdtQoshimcha.dll"), Path.Combine(pluginDir, "Mebelix.KdtQoshimcha.dll"), true);

        var setup = new AppDomainSetup();
        setup.ApplicationBase = vaqt; // PanelSaw.Base bu yerda YO'Q
        var dom = AppDomain.CreateDomain("v4sinov", null, setup);
        try
        {
            var sinov = (V4SinovIchi)dom.CreateInstanceFromAndUnwrap(
                Path.Combine(vaqt, "V4Sinov.exe"),
                typeof(V4SinovIchi).FullName);
            string natija = sinov.IshgaTush(psBase, pluginDir);
            Console.WriteLine(natija);
        }
        finally
        {
            AppDomain.Unload(dom);
            try { Directory.Delete(vaqt, true); } catch { }
        }
        Console.WriteLine("=== Yakunlandi ===");
    }
}
