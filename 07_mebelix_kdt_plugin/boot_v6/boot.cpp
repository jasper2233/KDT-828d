// boot.cpp - C++/CLI mixed-mode DLL for KDT MebeliX plugin
// Build: vcvarsall.bat x86 && cl /clr /LD /EHa boot.cpp /Fe0_MebelixBoot.dll
//
// KDT exe is packed: PanelSaw.Base loaded from embedded data into "Neither" context.
// ProcessCallbackManager.LoadPlugins() scans plugin\*.dll via Assembly.LoadFrom.
// Plugin can't match IProcessCallback because disk PanelSaw.Base is a different copy.
//
// Solution: This mixed-mode DLL has a native DllMain that fires when Assembly.LoadFrom
// calls LoadLibrary. DllMain queues a worker thread that (after KDT initializes):
// 1. Registers AssemblyResolve handler returning already-loaded assemblies
// 2. Loads the plugin from byte[] so references resolve via handler
// 3. Finds ProcessCallbackManager instance and sets _callback via reflection

#include <windows.h>

void CallManagedBoot();

#pragma managed(push, off)

static DWORD WINAPI WorkerThread(LPVOID param) {
    Sleep(3000);
    __try {
        CallManagedBoot();
    } __except (EXCEPTION_EXECUTE_HANDLER) {
    }
    return 0;
}

extern "C" BOOL WINAPI DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpvReserved) {
    if (fdwReason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(hinstDLL);
        QueueUserWorkItem(WorkerThread, NULL, 0);
    }
    return TRUE;
}

#pragma managed(pop)

#using <mscorlib.dll>
#using <System.dll>
#using <System.Windows.Forms.dll>

using namespace System;
using namespace System::Reflection;
using namespace System::Threading;
using namespace System::IO;
using namespace System::Windows::Forms;

ref class Boot {
public:
    static void WriteLog(String^ msg) {
        try {
            String^ logDir = "D:\\MachineryClientElectronicSaw\\Log\\MebeliX";
            Directory::CreateDirectory(logDir);
            String^ logFile = Path::Combine(logDir,
                DateTime::Now.ToString("yyyy-MM-dd") + ".log");
            File::AppendAllText(logFile,
                DateTime::Now.ToString("HH:mm:ss.fff") + " : " + msg + "\r\n");
        }
        catch (...) {}
    }

    static Assembly^ OnResolve(Object^ sender, ResolveEventArgs^ args) {
        String^ name = (gcnew AssemblyName(args->Name))->Name;
        for each (Assembly ^ a in AppDomain::CurrentDomain->GetAssemblies()) {
            if (String::Equals(a->GetName()->Name, name, StringComparison::OrdinalIgnoreCase))
                return a;
        }
        return nullptr;
    }

    static Object^ SearchFields(Object^ obj, Type^ targetType, int depth) {
        if (depth <= 0 || obj == nullptr) return nullptr;
        Type^ objType = obj->GetType();
        for each (FieldInfo ^ fi in objType->GetFields(
            BindingFlags::Instance | BindingFlags::NonPublic | BindingFlags::Public)) {
            try {
                Object^ val = fi->GetValue(obj);
                if (val == nullptr) continue;
                if (targetType->IsInstanceOfType(val)) return val;
                if (depth > 1 && fi->FieldType->IsClass &&
                    !fi->FieldType->IsPrimitive && !fi->FieldType->IsEnum &&
                    fi->FieldType != String::typeid) {
                    Object^ found = SearchFields(val, targetType, depth - 1);
                    if (found != nullptr) return found;
                }
            }
            catch (...) {}
        }
        return nullptr;
    }

    static Object^ FindPcmInstance(Type^ pcmType) {
        for each (Assembly ^ asm_ in AppDomain::CurrentDomain->GetAssemblies()) {
            array<Type^>^ types;
            try { types = asm_->GetTypes(); }
            catch (...) { continue; }
            for each (Type ^ t in types) {
                array<FieldInfo^>^ fields;
                try {
                    fields = t->GetFields(
                        BindingFlags::Static | BindingFlags::NonPublic | BindingFlags::Public);
                }
                catch (...) { continue; }
                for each (FieldInfo ^ fi in fields) {
                    try {
                        Object^ val = fi->GetValue(nullptr);
                        if (val != nullptr && pcmType->IsInstanceOfType(val))
                            return val;
                    }
                    catch (...) {}
                }
            }
        }
        for (int i = 0; i < Application::OpenForms->Count; i++) {
            Object^ found = SearchFields(Application::OpenForms[i], pcmType, 4);
            if (found != nullptr) return found;
        }
        return nullptr;
    }

    static void Run() {
        try {
            WriteLog("Boot V6 boshlandi");

            AppDomain::CurrentDomain->AssemblyResolve +=
                gcnew ResolveEventHandler(&Boot::OnResolve);
            WriteLog("AssemblyResolve handler qo'yildi");

            Assembly^ panelSaw = nullptr;
            for each (Assembly ^ a in AppDomain::CurrentDomain->GetAssemblies()) {
                if (a->GetName()->Name == "PanelSaw.Base") { panelSaw = a; break; }
            }
            if (panelSaw == nullptr) { WriteLog("XATO: PanelSaw.Base topilmadi"); return; }
            WriteLog("PanelSaw.Base: " + panelSaw->FullName);

            Type^ ipcType = panelSaw->GetType("PanelSaw.Base.IProcessCallback");
            if (ipcType == nullptr) { WriteLog("XATO: IProcessCallback yo'q"); return; }

            Type^ pcmType = panelSaw->GetType("PanelSaw.Base.ProcessCallbackManager");
            if (pcmType == nullptr) { WriteLog("XATO: ProcessCallbackManager yo'q"); return; }

            FieldInfo^ callbackField = nullptr;
            for each (FieldInfo ^ fi in pcmType->GetFields(
                BindingFlags::NonPublic | BindingFlags::Instance)) {
                if (ipcType->IsAssignableFrom(fi->FieldType)) {
                    callbackField = fi;
                    break;
                }
            }
            if (callbackField == nullptr) { WriteLog("XATO: callback field topilmadi"); return; }
            WriteLog("Callback field: " + callbackField->Name);

            Object^ pcmInstance = FindPcmInstance(pcmType);
            if (pcmInstance == nullptr) { WriteLog("XATO: PCM instance topilmadi"); return; }
            WriteLog("PCM instance topildi");

            String^ pluginPath = "D:\\MachineryClientElectronicSaw\\plugin\\Mebelix.KdtQoshimcha.dll";
            if (!File::Exists(pluginPath)) { WriteLog("XATO: plugin DLL topilmadi"); return; }

            array<Byte>^ bytes = File::ReadAllBytes(pluginPath);
            Assembly^ pluginAsm = Assembly::Load(bytes);
            WriteLog("Plugin yuklandi: " + pluginAsm->GetTypes()->Length + " tur");

            Type^ plaginType = nullptr;
            for each (Type ^ t in pluginAsm->GetTypes()) {
                if (ipcType->IsAssignableFrom(t) && !t->IsInterface && !t->IsAbstract) {
                    plaginType = t;
                    break;
                }
            }
            if (plaginType == nullptr) { WriteLog("XATO: Plagin turi topilmadi"); return; }
            WriteLog("Plagin turi: " + plaginType->FullName);

            Object^ plagin = Activator::CreateInstance(plaginType);
            WriteLog("Plagin yaratildi");

            callbackField->SetValue(pcmInstance, plagin);
            WriteLog("MUVAFFAQIYAT: _callback o'rnatildi — MebeliX plagin faol!");
        }
        catch (Exception^ ex) {
            WriteLog("XATO: " + ex->ToString());
        }
    }
};

void CallManagedBoot() {
    Boot::Run();
}
