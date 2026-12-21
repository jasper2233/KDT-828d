// V4 debug — handler ishlayotganini tekshirish
using System;
using System.IO;
using System.Reflection;

class V4DebugIchi : MarshalByRefObject
{
    static string jurnal = "";
    static void J(string s) { jurnal += s + "\n"; }

    public string IshgaTush(string psBasePath, string pluginPapka)
    {
        jurnal = "";
        try
        {
            // 1. PanelSaw.Base byte[] yuklash
            byte[] psBytes = File.ReadAllBytes(psBasePath);
            Assembly psAsm = Assembly.Load(psBytes);
            J("1. PanelSaw.Base yuklandi: " + psAsm.FullName);
            J("   Location: '" + psAsm.Location + "'");
            J("   Yuklanganlar: " + AppDomain.CurrentDomain.GetAssemblies().Length);

            // O'z handler ni qo'yish (boot DLL ga ishonmasdan)
            AppDomain.CurrentDomain.AssemblyResolve += delegate(object s, ResolveEventArgs e) {
                string nom = new AssemblyName(e.Name).Name;
                J("   HANDLER: '" + nom + "' so'raldi (RequestingAssembly: " +
                  (e.RequestingAssembly != null ? e.RequestingAssembly.GetName().Name : "null") + ")");
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (string.Equals(a.GetName().Name, nom, StringComparison.OrdinalIgnoreCase))
                    {
                        J("   HANDLER: qaytaryapman -> " + a.FullName);
                        return a;
                    }
                }
                J("   HANDLER: topilmadi, null qaytaraman");
                return null;
            };
            J("2. Handler qo'yildi");

            // 2. Plugin fayllarni yuklash
            string[] fayllar = Directory.GetFiles(pluginPapka, "*.dll");
            Array.Sort(fayllar);
            J("3. Fayllar: " + string.Join(", ", Array.ConvertAll(fayllar, Path.GetFileName)));

            object topilgan = null;
            Type ipc = psAsm.GetType("PanelSaw.Base.IProcessCallback");

            foreach (string dll in fayllar)
            {
                string nom = Path.GetFileName(dll);
                J("\n--- " + nom + " ---");
                try
                {
                    Assembly asm = Assembly.LoadFrom(dll);
                    J("LoadFrom OK");
                    Type[] tiplar;
                    try
                    {
                        tiplar = asm.GetTypes();
                        J("GetTypes OK: " + tiplar.Length + " tip");
                    }
                    catch (ReflectionTypeLoadException rtl)
                    {
                        J("GetTypes XATO:");
                        foreach (var le in rtl.LoaderExceptions)
                            if (le != null) J("  " + le.GetType().Name + ": " + le.Message);
                        continue;
                    }

                    foreach (Type t in tiplar)
                    {
                        if (!t.IsAbstract && t.IsClass)
                        {
                            bool mos = false;
                            try { mos = ipc.IsAssignableFrom(t); } catch { }
                            if (mos)
                            {
                                J("IProcessCallback: " + t.FullName);
                                topilgan = Activator.CreateInstance(t);
                                J("CreateInstance OK");
                                break;
                            }
                        }
                    }
                    if (topilgan != null) break;
                }
                catch (Exception x) { J("XATO: " + x.Message); }
            }

            J("\nNATIJA: " + (topilgan != null ? "MUVAFFAQIYAT — " + topilgan.GetType().FullName : "MUVAFFAQIYATSIZ"));
        }
        catch (Exception x) { J("UMUMIY: " + x); }
        return jurnal;
    }
}

class V4Debug
{
    static void Main()
    {
        Console.WriteLine("=== V4 debug ===\n");
        string baza = AppDomain.CurrentDomain.BaseDirectory;

        string vaqt = Path.Combine(Path.GetTempPath(), "v4dbg_" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(vaqt);
        string pluginDir = Path.Combine(vaqt, "plugin");
        Directory.CreateDirectory(pluginDir);

        File.Copy(Assembly.GetExecutingAssembly().Location, Path.Combine(vaqt, "V4Debug.exe"), true);
        File.Copy(Path.Combine(baza, "0_MebelixBoot.dll"), Path.Combine(pluginDir, "0_MebelixBoot.dll"), true);
        File.Copy(Path.Combine(baza, "plugin_mebelix", "Mebelix.KdtQoshimcha.dll"), Path.Combine(pluginDir, "Mebelix.KdtQoshimcha.dll"), true);

        var setup = new AppDomainSetup();
        setup.ApplicationBase = vaqt;
        var dom = AppDomain.CreateDomain("v4dbg", null, setup);
        try
        {
            var sinov = (V4DebugIchi)dom.CreateInstanceFromAndUnwrap(
                Path.Combine(vaqt, "V4Debug.exe"),
                typeof(V4DebugIchi).FullName);
            Console.WriteLine(sinov.IshgaTush(
                Path.Combine(baza, "PanelSaw.Base.dll"),
                pluginDir));
        }
        finally
        {
            AppDomain.Unload(dom);
            try { Directory.Delete(vaqt, true); } catch { }
        }
    }
}
