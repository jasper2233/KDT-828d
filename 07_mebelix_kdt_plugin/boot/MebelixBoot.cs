// MebeliX Boot — module initializer orqali AssemblyResolve handler.
// Bu DLL PanelSaw.Base ga havola QILMAYDI. Faqat System.* kutubxonalariga bog'liq.
// KDT ProcessCallbackManager Assembly.LoadFrom() + GetTypes() qilganda
// module initializer ishga tushadi va handler qo'yadi.
// Keyin asosiy plagin (Mebelix.KdtQoshimcha.dll) yuklanganda handler
// PanelSaw.Base ni xotiradagi (packer yuklagan) nusxadan qaytaradi.
using System;
using System.Reflection;

[assembly: AssemblyTitle("MebeliX Boot")]
[assembly: AssemblyCompany("MebeliX")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]

namespace Mebelix
{
    public static class Boot
    {
        static int qoyildi;

        public static void Yoq()
        {
            if (System.Threading.Interlocked.Exchange(ref qoyildi, 1) != 0) return;
            AppDomain.CurrentDomain.AssemblyResolve += Hal;
        }

        static Assembly Hal(object yuboruvchi, ResolveEventArgs args)
        {
            string nom = new AssemblyName(args.Name).Name;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (string.Equals(a.GetName().Name, nom, StringComparison.OrdinalIgnoreCase))
                    return a;
            }
            return null;
        }
    }
}
