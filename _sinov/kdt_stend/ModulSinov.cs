// Modul initializer GetTypes() paytida ishga tushadimi?
// 1. Oddiy DLL yaratamiz (PanelSaw.Base ga havola YO'Q)
// 2. Cecil orqali module initializer qo'shamiz
// 3. Assembly.LoadFrom() + GetTypes() qilamiz
// 4. Handler qo'yilganmi tekshiramiz
using System;
using System.IO;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

class ModulSinov
{
    static string baza;

    static void Main()
    {
        baza = AppDomain.CurrentDomain.BaseDirectory;
        Console.WriteLine("=== Modul initializer sinovi ===\n");

        // 1-qadam: Oddiy DLL yaratish
        Console.Write("1. Boot DLL yaratish... ");
        string bootCs = Path.Combine(baza, "_boot_sinov.cs");
        string bootDll = Path.Combine(baza, "_boot_sinov.dll");
        File.WriteAllText(bootCs, @"
using System;
using System.Reflection;
public static class BootBayroq {
    public static bool Qoyildi = false;
    public static void Yoq() {
        Qoyildi = true;
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object s, ResolveEventArgs e) {
            string nom = new AssemblyName(e.Name).Name;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                if (string.Equals(a.GetName().Name, nom, StringComparison.OrdinalIgnoreCase))
                    return a;
            return null;
        };
    }
}");
        string csc = Path.Combine(Environment.GetEnvironmentVariable("WINDIR"),
            @"Microsoft.NET\Framework\v4.0.30319\csc.exe");
        var pi = new System.Diagnostics.ProcessStartInfo(csc,
            "/nologo /target:library /platform:x86 /out:\"" + bootDll + "\" \"" + bootCs + "\"");
        pi.UseShellExecute = false; pi.RedirectStandardOutput = true; pi.RedirectStandardError = true;
        var p = System.Diagnostics.Process.Start(pi);
        p.WaitForExit();
        if (p.ExitCode != 0) { Console.WriteLine("XATO: " + p.StandardError.ReadToEnd()); return; }
        Console.WriteLine("OK");

        // 2-qadam: Cecil bilan module initializer qo'shish
        Console.Write("2. Cecil: module initializer qo'shish... ");
        string bootDll2 = Path.Combine(baza, "_boot_sinov_mi.dll");
        using (var asm = AssemblyDefinition.ReadAssembly(bootDll))
        {
            var module = asm.MainModule;
            var modType = module.GetType("<Module>");

            // BootBayroq.Yoq() metodini topish
            TypeDefinition bootTip = null;
            MethodDefinition yoqMetod = null;
            foreach (var t in module.Types)
            {
                if (t.Name == "BootBayroq")
                {
                    bootTip = t;
                    foreach (var m in t.Methods) if (m.Name == "Yoq") yoqMetod = m;
                }
            }
            if (yoqMetod == null) { Console.WriteLine("XATO: Yoq() topilmadi"); return; }

            // <Module>.cctor yaratish
            var cctor = new MethodDefinition(".cctor",
                Mono.Cecil.MethodAttributes.Static |
                Mono.Cecil.MethodAttributes.SpecialName |
                Mono.Cecil.MethodAttributes.RTSpecialName |
                Mono.Cecil.MethodAttributes.Private |
                Mono.Cecil.MethodAttributes.HideBySig,
                module.TypeSystem.Void);
            var il = cctor.Body.GetILProcessor();
            il.Append(il.Create(OpCodes.Call, yoqMetod));
            il.Append(il.Create(OpCodes.Ret));
            modType.Methods.Add(cctor);
            asm.Write(bootDll2);
        }
        Console.WriteLine("OK — " + bootDll2);

        // 3-qadam: Alohida AppDomain da sinash
        Console.Write("3. Alohida AppDomain da GetTypes() sinovi... ");
        string vaqtPapka = Path.Combine(Path.GetTempPath(), "modul_sinov_" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(vaqtPapka);
        File.Copy(bootDll2, Path.Combine(vaqtPapka, "_boot_sinov_mi.dll"), true);
        File.Copy(Assembly.GetExecutingAssembly().Location, Path.Combine(vaqtPapka, "ModulSinov.exe"), true);
        // Mono.Cecil kerak emas yangi AppDomain da

        var setup = new AppDomainSetup();
        setup.ApplicationBase = vaqtPapka;
        var dom = AppDomain.CreateDomain("modul_sinov", null, setup);
        try
        {
            var sinov = (ModulSinovIchi)dom.CreateInstanceFromAndUnwrap(
                Path.Combine(vaqtPapka, "ModulSinov.exe"),
                typeof(ModulSinovIchi).FullName);
            string natija = sinov.Tekshir(Path.Combine(vaqtPapka, "_boot_sinov_mi.dll"));
            Console.WriteLine("\n" + natija);
        }
        finally
        {
            AppDomain.Unload(dom);
            try { Directory.Delete(vaqtPapka, true); } catch { }
        }

        // Tozalash
        try { File.Delete(bootCs); File.Delete(bootDll); File.Delete(bootDll2); } catch { }
        Console.WriteLine("\n=== Yakunlandi ===");
    }
}

class ModulSinovIchi : MarshalByRefObject
{
    public string Tekshir(string dllYol)
    {
        string s = "";
        // LoadFrom bilan yuklash
        Assembly asm = Assembly.LoadFrom(dllYol);
        s += "LoadFrom OK: " + asm.FullName + "\n";

        // GetTypes() chaqirish
        Type[] tiplar = asm.GetTypes();
        s += "GetTypes OK: " + tiplar.Length + " tip\n";

        // BootBayroq.Qoyildi tekshirish
        Type bt = asm.GetType("BootBayroq");
        if (bt == null) { s += "XATO: BootBayroq tipi topilmadi\n"; return s; }
        FieldInfo fi = bt.GetField("Qoyildi", BindingFlags.Public | BindingFlags.Static);
        bool qoyildi = (bool)fi.GetValue(null);
        s += "BootBayroq.Qoyildi = " + qoyildi + "\n";

        if (qoyildi)
            s += "MUVAFFAQIYAT: Module initializer GetTypes() paytida ishladi!\n";
        else
            s += "MUVAFFAQIYATSIZ: Module initializer GetTypes() paytida ISHLAMADI.\n";
        return s;
    }
}
