// MebeliX Boot sinovi: KDT ning xotiradagi assembly yuklanishini simulyatsiya qiladi.
// 1. PanelSaw.Base ni byte[] orqali yuklaydi (KDT protection stub kabi)
// 2. MebelixBoot.Handler() ni chaqiradi (AssemblyResolve ro'yxatdan o'tkazish)
// 3. Plugin DLL ni Assembly.LoadFrom() bilan yuklaydi
// 4. GetTypes() va IProcessCallback.IsAssignableFrom() tekshiradi
using System;
using System.IO;
using System.Reflection;

class BootSinov
{
    static void Main(string[] args)
    {
        string baza = AppDomain.CurrentDomain.BaseDirectory;
        string psBase = Path.Combine(baza, "PanelSaw.Base.dll");
        string pluginDll = args.Length > 0 ? args[0] : Path.Combine(baza, "plugin_mebelix", "Mebelix.KdtQoshimcha.dll");
        string bootDll = Path.Combine(baza, "MebelixBoot.dll");

        Console.WriteLine("=== MebeliX Boot sinov ===");
        Console.WriteLine("PanelSaw.Base: " + psBase);
        Console.WriteLine("Plugin: " + pluginDll);
        Console.WriteLine("Boot: " + bootDll);
        Console.WriteLine();

        // 1-qadam: PanelSaw.Base ni byte[] orqali yuklash (KDT kabi — xotiradan)
        Console.Write("1. PanelSaw.Base byte[] yuklash... ");
        byte[] baytlar = File.ReadAllBytes(psBase);
        Assembly xotiradagi = Assembly.Load(baytlar);
        Console.WriteLine("OK — " + xotiradagi.FullName + " (Location='" + xotiradagi.Location + "')");

        // 2-qadam: Pluginsiz sinash — xato bo'lishini tekshirish
        Console.Write("2. Pluginni HANDLERSIZ yuklash (xato kutiladi)... ");
        try
        {
            Assembly asm = Assembly.LoadFrom(pluginDll);
            Type[] tiplar = asm.GetTypes();
            Console.WriteLine("KUTILMAGAN: " + tiplar.Length + " tip topildi");
        }
        catch (ReflectionTypeLoadException rtl)
        {
            Console.WriteLine("OK — kutilgan xato: " + rtl.LoaderExceptions[0].GetType().Name);
        }
        catch (Exception x)
        {
            Console.WriteLine("OK — xato: " + x.GetType().Name + ": " + x.Message);
        }

        // 3-qadam: MebelixBoot handler ni qo'yish
        Console.Write("3. MebelixBoot.Handler() chaqirish... ");
        Assembly boot = Assembly.LoadFrom(bootDll);
        Type bootTip = boot.GetType("Mebelix.BootManager");
        bootTip.GetMethod("Handler", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).Invoke(null, null);
        Console.WriteLine("OK — AssemblyResolve handler qo'yildi");

        // 4-qadam: Pluginni HANDLER BILAN yuklash
        Console.Write("4. Pluginni HANDLER BILAN yuklash... ");
        // Yangi AppDomain yoki yangi LoadFrom kerak emas — oldingi LoadFrom natijasi keshlanadi
        // Shuning uchun boshqa nomli DLL ni yuklashimiz kerak yoki Assembly.Load(byte[]) ishlatamiz
        byte[] pluginBayt = File.ReadAllBytes(pluginDll);
        Assembly pluginAsm = Assembly.Load(pluginBayt);
        try
        {
            Type[] tiplar = pluginAsm.GetTypes();
            Console.WriteLine("OK — " + tiplar.Length + " tip topildi");

            // IProcessCallback ni xotiradagi assembly dan olish
            Type ipc = xotiradagi.GetType("PanelSaw.Base.IProcessCallback");
            Console.Write("5. IProcessCallback.IsAssignableFrom tekshirish... ");
            bool topildi = false;
            foreach (Type t in tiplar)
            {
                if (ipc.IsAssignableFrom(t) && !t.IsAbstract && t.IsClass)
                {
                    Console.WriteLine("OK — " + t.FullName);
                    topildi = true;

                    Console.Write("6. Activator.CreateInstance... ");
                    try
                    {
                        object obj = Activator.CreateInstance(t);
                        Console.WriteLine("OK — " + obj.GetType().FullName);
                    }
                    catch (Exception x)
                    {
                        string msg = x.InnerException != null ? x.InnerException.Message : x.Message;
                        Console.WriteLine("XATO: " + msg);
                    }
                    break;
                }
            }
            if (!topildi) Console.WriteLine("XATO — IProcessCallback topilmadi");
        }
        catch (ReflectionTypeLoadException rtl)
        {
            Console.WriteLine("XATO — " + rtl.LoaderExceptions[0].Message);
        }
        Console.WriteLine("\n=== Sinov yakunlandi ===");
    }
}
