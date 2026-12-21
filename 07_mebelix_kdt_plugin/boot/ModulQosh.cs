// Cecil orqali module initializer qo'shish: <Module>.cctor → Mebelix.Boot.Yoq()
using System;
using Mono.Cecil;
using Mono.Cecil.Cil;

class ModulQosh
{
    static void Main(string[] args)
    {
        string kirish = args[0];
        string chiqish = args.Length > 1 ? args[1] : kirish;
        using (var asm = AssemblyDefinition.ReadAssembly(kirish))
        {
            var modul = asm.MainModule;
            var modTip = modul.GetType("<Module>");

            // Mebelix.Boot.Yoq() topish
            MethodDefinition yoqMetod = null;
            foreach (var t in modul.Types)
            {
                if (t.FullName == "Mebelix.Boot")
                {
                    foreach (var m in t.Methods)
                        if (m.Name == "Yoq") yoqMetod = m;
                }
            }
            if (yoqMetod == null) { Console.WriteLine("XATO: Mebelix.Boot.Yoq() topilmadi"); Environment.Exit(1); }

            // Mavjud .cctor bormi?
            foreach (var m in modTip.Methods)
            {
                if (m.Name == ".cctor") { Console.WriteLine("XATO: .cctor allaqachon bor"); Environment.Exit(1); }
            }

            // <Module>.cctor yaratish
            var cctor = new MethodDefinition(".cctor",
                Mono.Cecil.MethodAttributes.Static |
                Mono.Cecil.MethodAttributes.SpecialName |
                Mono.Cecil.MethodAttributes.RTSpecialName |
                Mono.Cecil.MethodAttributes.Private |
                Mono.Cecil.MethodAttributes.HideBySig,
                modul.TypeSystem.Void);
            var il = cctor.Body.GetILProcessor();
            il.Append(il.Create(OpCodes.Call, yoqMetod));
            il.Append(il.Create(OpCodes.Ret));
            modTip.Methods.Add(cctor);
            asm.Write(chiqish);
            Console.WriteLine("OK: " + chiqish);
        }
    }
}
