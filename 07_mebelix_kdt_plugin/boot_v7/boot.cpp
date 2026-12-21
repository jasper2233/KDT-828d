// 0_MebelixBoot.dll (V7) — MebeliX qo'shimchasini KDT jarayonida ishga tushiruvchi (MebeliX mulki).
// C++/CLI mixed-mode, x86. Build: cl /clr /LD /EHa /W3 boot.cpp /Fe0_MebelixBoot.dll
//
// KDT o'zi plugin\*.dll ni Assembly.LoadFrom qiladi -> mixed-mode DLL uchun CLR LoadLibrary chaqiradi -> DllMain.
// DllMain (loader lock ichida) hech qanday managed kod ishlatmaydi: faqat fon ishini navbatga qo'yadi.
// Fon ishi: jarayon KDT (MachineryClientElectronicSaw.exe) ekanini tekshiradi — boshqa dasturda (masalan DLL ni
// ko'zdan kechirayotgan vositada) hech narsa qilmaydi; so'ng shu DLL yonidagi MebeliX\Mebelix.Yuklovchi.dll ni
// yuklab, Mebelix.Yuklovchi.Kirish.Boshla() ni chaqiradi. Barcha mantiq C# yuklovchida (u stendda sinalgan).
// KDT fayllariga tegilmaydi.
#include <windows.h>

void CallManagedBoot();

#pragma managed(push, off)
static bool KdtJarayonimi() {
    wchar_t yol[MAX_PATH * 2];
    DWORD n = GetModuleFileNameW(NULL, yol, MAX_PATH * 2);
    if (n == 0 || n >= MAX_PATH * 2) return false;
    const wchar_t* nom = yol;
    for (const wchar_t* p = yol; *p; ++p) if (*p == L'\\' || *p == L'/') nom = p + 1;
    return lstrcmpiW(nom, L"MachineryClientElectronicSaw.exe") == 0;
}

static DWORD WINAPI WorkerThread(LPVOID) {
    if (!KdtJarayonimi()) return 0;
    Sleep(1000);        // KDT ning LoadPlugins tsikli o'z ishini tugatsin
    __try { CallManagedBoot(); } __except (EXCEPTION_EXECUTE_HANDLER) {}
    return 0;
}

extern "C" BOOL WINAPI DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpvReserved) {
    if (fdwReason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(hinstDLL);
        QueueUserWorkItem(WorkerThread, NULL, WT_EXECUTELONGFUNCTION);
    }
    return TRUE;
}
#pragma managed(pop)

#using <mscorlib.dll>

using namespace System;
using namespace System::IO;
using namespace System::Reflection;

ref class Boot {
    static void Yoz(String^ s) {
        try {
            String^ papka = Path::Combine(AppDomain::CurrentDomain->BaseDirectory, "Log\\MebeliX");
            Directory::CreateDirectory(papka);
            File::AppendAllText(Path::Combine(papka, "yuklovchi_" + DateTime::Now.ToString("yyyy-MM-dd") + ".log"),
                DateTime::Now.ToString("HH:mm:ss.fff") + "  " + s + "\r\n");
        }
        catch (Exception^) {}
    }

public:
    static void Run() {
        try {
            String^ men = Assembly::GetExecutingAssembly()->Location;
            String^ papka = String::IsNullOrEmpty(men)
                ? Path::Combine(AppDomain::CurrentDomain->BaseDirectory, "plugin")
                : Path::GetDirectoryName(men);
            String^ yol = Path::Combine(papka, "MebeliX\\Mebelix.Yuklovchi.dll");
            Yoz("Boot V7 (KDT jarayoni). Yuklovchi: " + yol);
            if (!File::Exists(yol)) { Yoz("Boot XATO: yuklovchi topilmadi"); return; }
            Assembly^ a = Assembly::LoadFrom(yol);
            Type^ t = a->GetType("Mebelix.Yuklovchi.Kirish", true);
            t->GetMethod("Boshla", Type::EmptyTypes)->Invoke(nullptr, nullptr);
        }
        catch (Exception^ x) { Yoz("Boot XATO: " + x->ToString()); }
    }
};

void CallManagedBoot() { Boot::Run(); }
