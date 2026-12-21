# MebeliX qo'shimcha — o'rnatish ko'rsatmasi

## Paket tarkibi

```
10_stanok_paket/
├── MebelixBoot.dll                          ← asosiy papkaga
├── MachineryClientElectronicSaw.exe.config  ← asosiy papkaga (aslini zaxiralash!)
└── plugin/
    ├── Mebelix.KdtQoshimcha.dll             ← plugin\ papkaga
    └── mebelix_kdt.ini                      ← plugin\ papkaga
```

## O'rnatish qadamlari

### Tayyorgarlik
- KDT ni **yoping** (ish vaqti bo'lmasin yoki tushlik/tanaffus paytida)
- `D:\MachineryClientElectronicSaw` papkasini oching

### 1. Zaxira (asl fayllarni saqlash)

```cmd
mkdir D:\MachineryClientElectronicSaw\zaxira_mebelix
copy D:\MachineryClientElectronicSaw\MachineryClientElectronicSaw.exe.config D:\MachineryClientElectronicSaw\zaxira_mebelix\
```

### 2. Fayllarni joylashtirish

```cmd
rem MebelixBoot.dll — asosiy papkaga
copy MebelixBoot.dll D:\MachineryClientElectronicSaw\

rem exe.config — yangilangan versiya (faqat 2 qator qo'shilgan)
copy MachineryClientElectronicSaw.exe.config D:\MachineryClientElectronicSaw\

rem Plugin
copy plugin\Mebelix.KdtQoshimcha.dll D:\MachineryClientElectronicSaw\plugin\
copy plugin\mebelix_kdt.ini D:\MachineryClientElectronicSaw\plugin\
```

### 3. Eski sinov fayllarini tozalash

```cmd
rem Agar oldingi sinov DLL'lari qolgan bo'lsa:
if exist D:\MachineryClientElectronicSaw\plugin\Mebelix.KdtPlugin.Test.dll (
  move D:\MachineryClientElectronicSaw\plugin\Mebelix.KdtPlugin.Test.dll D:\MachineryClientElectronicSaw\zaxira_mebelix\
)
if exist D:\MachineryClientElectronicSaw\plugin\Mebelix.KdtQoshimcha.uz.dll (
  move D:\MachineryClientElectronicSaw\plugin\Mebelix.KdtQoshimcha.uz.dll D:\MachineryClientElectronicSaw\zaxira_mebelix\
)
```

### 4. KDT ni ishga tushirish

KDT ni oddiy tarzda oching. Tekshiring:
- `D:\MachineryClientElectronicSaw\Log\MebeliX\` papkasida bugungi log fayli paydo bo'ldi
- Logda `MebeliX qo'shimcha 0.1.0 yuklandi` qatori bor
- KDT asboblar panelida "MebeliX" tugmasi paydo bo'ldi
- "● Давление" menyusi paydo bo'ldi

## Orqaga qaytarish (agar muammo bo'lsa)

```cmd
rem exe.config ni asl holiga qaytarish
copy D:\MachineryClientElectronicSaw\zaxira_mebelix\MachineryClientElectronicSaw.exe.config D:\MachineryClientElectronicSaw\

rem MebelixBoot.dll ni o'chirish
del D:\MachineryClientElectronicSaw\MebelixBoot.dll

rem Plugin ni o'chirish
del D:\MachineryClientElectronicSaw\plugin\Mebelix.KdtQoshimcha.dll
del D:\MachineryClientElectronicSaw\plugin\mebelix_kdt.ini
```

## Nima o'zgartirildi

**exe.config** — faqat 2 qator qo'shildi (`<runtime>` ichiga):
```xml
<appDomainManagerType value="Mebelix.BootManager, MebelixBoot" />
<appDomainManagerAssembly value="MebelixBoot, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null" />
```

Bu .NET standart mexanizmi — `AppDomainManager`. KDT boshlanishida
`MebelixBoot.dll` dagi `Mebelix.BootManager` ishga tushadi va `AssemblyResolve`
handler qo'shadi. Shu handler tufayli KDT ning xotiradagi `PanelSaw.Base` bilan
bizning plagin bir-birini topa oladi.

**KDT fayllariga tegish yo'q.** Asl `exe.config` zaxirada. `MebelixBoot.dll` yangi fayl.
Plugin papkasiga yangi fayllar qo'shildi. KDT exe, DLL, Config, MySQL — O'ZGARTIRILMAGAN.
