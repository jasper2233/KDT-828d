# Yuklovchi 0.3 — stanokdagi Claude uchun (2026-12-17, ofis «Papka mazmuni»)

## Nima bo'ldi va nima tuzatildi
- Sening topilmang to'g'ri: haqiqiy KDT 3.0.2.2 jarayonida `PanelSaw.Base` nomli assembly yo'q.
- Ofisda tasdiqlandi: zaxiradagi KDT ning `全局异常捕获.txt` faylidagi xato izlarida `PanelSaw.Base.XMLHelper.UpdateNode`,
  `PanelSaw.PanelCut.OpBoardInfoSelectBase.set_CompleteBoardId` bor. Ichki metod nomlari chalkashtirilgan
  (`WClVkSnL3GJHqxpcbpK8`), ochiq nomlar saqlangan.
- Demak PanelSaw.* turlari qadoqlangan asosiy assembly (`MachineryClientElectronicSaw 3.0.2.2`) ichida, nomlari o'z joyida.
- **Yuklovchi 0.3** turlarni assembly NOMI bo'yicha emas, TUR nomi bo'yicha qidiradi:
  - `PanelSaw.Base.ProcessCallbackManager` + `IProcessCallback` istalgan yuklangan assemblyda qidiriladi.
    KDT papkasidagi diskdagi `PanelSaw.Base.dll` hisobga olinmaydi.
  - `_callback` maydoni nomi chalkashtirilgan bo'lsa, maydon turi bo'yicha topiladi.
  - Plagin ishlatadigan 8 ta tur ochiq yoki internalligi jurnalga yoziladi.
  - Turlar topilmasa (2 daqiqadan keyin), jurnalga to'liq diagnostika yoziladi:
    - har KDT assemblysi va undagi turlar soni;
    - `PanelSaw.*` nomlar fazolari;
    - `*Callback*` turlari va `OnFinishedProductCut` metodi bor turlar.
- Stendda haqiqiy KDT holati takrorlandi: turlar boshqa nomli assemblyda, imzolangan, `_callback` nomi chalkashtirilgan:
  - `v7_birlashgan`: ULANDI ✓, KDT hodisasi plaginga keldi, KDT obyekti saqlandi;
  - `v7_boot_birlashgan`: haqiqiy `0_MebelixBoot.dll` orqali ULANDI ✓;
  - imzolangan, boshqa nomli assembly: .NET Framework `AssemblyResolve` uni qabul qildi, 6 metod bog'landi ✓;
  - `v7_birlashgan_ichki` (`IProcessCallback` internal): plagin ulanmaydi, jurnalda aniq sabab, KDT ishlashda davom etadi;
  - eski rejimlar `v7`, `v7_kdtplagin`, `v7_boot` ulandi. `v7_eski` kutilganidek aniq xato berdi, regressiya yo'q.

## Faqat BITTA fayl almashadi
| Fayl | Hajm | MD5 |
|---|---|---|
| `plugin\MebeliX\Mebelix.Yuklovchi.dll` (0.3.0) | 25088 | A0E564E9CE3D2785C63AB4346C270B4D |

`0_MebelixBoot.dll`, `Mebelix.KdtQoshimcha.dll` va `mebelix_kdt.ini` O'ZGARMAYDI. MD5 lari avvalgidek, `URNATISH.md` ga qara.

## Qadamlar (qoidalar o'sha: KDT ga tegilmaydi, harakat tugmalari bosilmaydi)
1. MD5 ni tekshir: `(Get-FileHash "<fleshka>\V7_UZGARISH\plugin\MebeliX\Mebelix.Yuklovchi.dll" -Algorithm MD5).Hash`.
   U `A0E564E9CE3D2785C63AB4346C270B4D` bo'lishi kerak.
2. Stanok bo'shligini tekshir va egasidan KDT ni yopishga RUXSAT so'ra. Fayl KDT jarayonida band, shuning uchun KDT ochiq turganda
   almashtirib bo'lmaydi.
3. KDT yopilgach:
```powershell
$kdt = "D:\MachineryClientElectronicSaw"; $p = "<fleshka>\V7_UZGARISH"; $z = "D:\MebeliX_KDT\zaxira\yuklovchi_0.2"
New-Item -ItemType Directory -Force $z | Out-Null
Move-Item "$kdt\plugin\MebeliX\Mebelix.Yuklovchi.dll" "$z\" -Force
Copy-Item "$p\plugin\MebeliX\Mebelix.Yuklovchi.dll" "$kdt\plugin\MebeliX\" -Force
Get-ChildItem "$kdt\plugin" -Recurse -File | ForEach-Object { "{0} {1} {2}" -f $_.FullName, $_.Length, (Get-FileHash $_.FullName -Algorithm MD5).Hash }
```
4. Egasi ruxsati bilan KDT ni och. 15–20 soniya kut va `yuklovchi_<sana>.log` ni o'qi (`CLAUDE.md` 3-qadam).

## Kutilgan jurnal (A — tayyor)
```
Yuklovchi 0.3.0 boshlandi …
PanelSaw.Base.ProcessCallbackManager turi bor assemblylar:
  MachineryClientElectronicSaw, Version=3.0.2.2, … Location='…'
KDT turlari: MachineryClientElectronicSaw, … 
  plagin turlari: IProcessCallback ProcessCallbackManager BoardInfo …      ← "=INTERNAL" / "=YO'Q" bo'lmasligi kerak
_callback maydoni tur bo'yicha topildi: …            (nom chalkashtirilgan bo'lsa)
AssemblyResolve qo'yildi (… -> MachineryClientElectronicSaw)
PCM topildi: …
Plagin: Mebelix.KdtQoshimcha …; havola: PanelSaw.Base, … Culture=uz …
AssemblyResolve: «PanelSaw.Base, … Culture=uz …» -> KDT xotirasidagi MachineryClientElectronicSaw …
Plagin yaratildi: Mebelix.KdtQoshimcha.Plagin
KDT ning _callback idagi obyekt saqlandi … : PanelSaw.Base.ProcessCallbackManager+<nom>
MUVAFFAQIYAT: KDT hodisalari MebeliX plaginiga ulandi (_pluginDir = …)
```
MUVAFFAQIYAT yozilsa, `CLAUDE.md` 4-qadam (11 band, ayniqsa klapan) va 5-qadam (chek) bilan davom et.

## Boshqa holatlar (CLAUDE.md jadvaliga qo'shimcha)
| Holat | Jurnalda | Nima qilinadi |
|---|---|---|
| B — hodisalarsiz | `PCM 60 s ichida topilmadi` | MebeliX tugmasi va oynalar ishlaydi, KDT hodisalari kelmaydi. Jurnalni TO'LIQ ofisga yubor (formalar va static maydonlar ro'yxati bor) |
| F — internal | `plagin turlari: IProcessCallback=INTERNAL` va `yuklash xatosi: … недоступный интерфейс` | Plagin ulanmaydi, KDT normal ishlaydi. Jurnalni ofisga yubor: boshqa ulanish usuli kerak bo'ladi. Fayllar shu holicha qolishi mumkin (KDT ga ta'sir yo'q) |
| G — turlar yo'q | `XATO: KDT xotirasida PanelSaw.Base.ProcessCallbackManager / IProcessCallback turlari topilmadi` va `DIAGNOSTIKA` | Jurnalni (DIAGNOSTIKA bilan) TO'LIQ ofisga yubor |
| E — KDT g'ayritabiiy | KDT yopiladi, qotadi, xato oynasi | DARHOL «Qaytarish» (`CLAUDE.md`) |

Natijani `natija\HISOBOT_V7.md` ga yoz. Ofisga SendMessage bilan yubor: `yuklovchi_*.log` to'liq (60 qatorgacha) va `<sana>.log` dan 20 qator.
