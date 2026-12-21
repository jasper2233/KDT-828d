# MebeliX qo'shimcha V7 — stanokda o'rnatish va sinash (stanokdagi Claude uchun)

Foydalanuvchi o'zbekcha (lotin) yozadi, javob ham o'zbekcha bo'lsin. U korxona egasi: KDT avtomatik arra
(KS828D, KDT_PreSize 3.0.2.2) va MebeliX MES egasi.

## HOZIRGI HOLAT (21.12) — AVVAL SHUNI O'QI

- V7 stanokda **17.12 da o'rnatilgan va ishlayapti** (Yuklovchi 0.3). Plagin: 18.12 da 0.2.7, 20.12 kechqurun stanokda
  0.2.8 («sariq» — chek detal sariq bo'lganda; `PLAGIN_0.2.8.md`).
- Quyidagi 0–3-qadamlar **BAJARILGAN** — ularni qayta bajarma. 0-qadamdagi «kutilgan holat» endi boshqacha — bu normal, to'xtama.
- **Hozirgi vazifa:** faqat `plugin\MebeliX\Mebelix.KdtQoshimcha.dll` ni **0.2.9** ga almashtirish va sinash.
  - Avval `PLAGIN_0.2.9.md` (DLL va MD5 shu yerda; 0.2.8 ning ikki xatosi tuzatilgan), keyin `PLAGIN_0.2.8.md` (sariq).
  - So'ng `PLAGIN_0.2.7.md` (omborga astatka cheki), `PLAGIN_0.2.6.md`, `PLAGIN_0.2.5.md`, tavsif va tekshiruvlar uchun
    `PLAGIN_0.2.4.md` (ENG MUHIM TEKSHIRUV) va `PLAGIN_0.2.3.md`.
  - 0.2.2–0.2.8 o'rnatilmaydi, ularning hammasi 0.2.9 da.
- Ofisning sening 17.12 savollaringga javoblari: `OFISDAN_JAVOBLAR.md`.
  Cross-session xabarlar senga yetib bormagan bo'lishi mumkin — sessiya offline edi.
- Umumiy tartib va qolgan qadamlar (chek, Godex, MES): `VAZIFA_STANOK.md`, 0-bo'lim.
- Qoidalar o'zgarmagan:
  - KDT ni yopish/ochish — faqat egasi ruxsati bilan va stanok bo'sh bo'lganda;
  - harakat tugmalari bosilmaydi;
  - COM2 ochilmaydi;
  - «Открыть» ni operator bosadi.

## Egasining talabi (asosiy)

1. **KDT ning hech narsasi o'zgartirilmaydi**: exe, dll, `exe.config`, `Config\`, `Temp\`, MySQL — mazmuni ham,
   **nomi ham** (V5 dagi kabi nom o'zgartirish ham YO'Q). HASP / litsenziya / `锁机` ga tegilmaydi.
2. MebeliX qo'shimchalari KDT oynasi ichida ishlaydi (tugma, ranglar, ko'rsatkich, bosim relesi/klapan, arra hisobi, ish jurnali,
   chek, keyin MES).
3. **KDT va MebeliX teng**: KDT ning barcha funksiyalari avvalgidek ishlaydi. Bizniki KDT nikini almashtirmaydi va to'smaydi.
   (Texnik: KDT `_callback` idagi o'z obyekti saqlanadi, har hodisa avval unga, keyin MebeliX ga beriladi.)

Qo'shimcha qoidalar: stanokda harakat tugmalarini bosma (Пуск, В ноль, Ручной). KDT ni yopish/ochishdan oldin
foydalanuvchidan ruxsat so'ra va stanok bo'shligini tekshir. Har qadamni `natija\HISOBOT_V7.md` ga yoz.

## Nima o'rnatiladi (faqat YANGI fayllar, hammasi `plugin\` ichida)

```
D:\MachineryClientElectronicSaw\plugin\
├── 0_MebelixBoot.dll              ← V7 (C++/CLI, 31744 B, MD5 536BB0456586E46D4F5382ACB6216B0C). KDT o'zi yuklaydi va u MebeliX\ dagi yuklovchini ishga tushiradi
└── MebeliX\                       ← KDT bu ichki papkani skanerlamaydi
    ├── Mebelix.Yuklovchi.dll      ← KDT xotirasidagi PanelSaw.Base va ProcessCallbackManager ni topadi, plaginni ulaydi
    ├── Mebelix.KdtQoshimcha.dll   ← plagin (PanelSaw.Base havolasi Culture=uz — faqat O'ZIMIZNING DLL da)
    └── mebelix_kdt.ini            ← sozlama (birinchi sinov: BosimRejim=ochiq, MesYoqilgan=0)
```
Jurnal: `D:\MachineryClientElectronicSaw\Log\MebeliX\yuklovchi_<sana>.log` (yuklash) va `<sana>.log` (plagin).

## 0-qadam: holatni aniqlash (faqat o'qish)

```powershell
$kdt = "D:\MachineryClientElectronicSaw"
Get-Process MachineryClientElectronicSaw -ErrorAction SilentlyContinue | Select-Object Id, StartTime
Get-ChildItem "$kdt\plugin" -Recurse | Select-Object FullName, Length, LastWriteTime
Test-Path "$kdt\PanelSaw.Base.dll"; Test-Path "$kdt\PanelSaw.Base.dll.mebelix"; Test-Path "$kdt\MebelixBoot.dll"
Select-String -Path "$kdt\MachineryClientElectronicSaw.exe.config" -Pattern "appDomainManager"
Get-ChildItem "$kdt\zaxira_mebelix" -ErrorAction SilentlyContinue
```
Kutilgan (16.12 18:09 holati): `plugin\` da KDT ning `MysqlInterface.dll`, `SqliteInterface.dll`, `SqlServerInterface.dll`
va BIZNING eski `0_MebelixBoot.dll` (V4, 4096 B), `Mebelix.KdtQoshimcha.dll` (109568 B), `mebelix_kdt.ini` (535 B);
`PanelSaw.Base.dll` joyida, `.mebelix` yo'q, exe.config da `appDomainManager` yo'q.
Boshqacha bo'lsa — HISOBOT ga yoz va ofisga xabar ber, davom etma.

## 1-qadam: eski MebeliX fayllarini olib qo'yish (KDT yopiq bo'lganda, ruxsat bilan)

Faqat O'ZIMIZNING fayllar ko'chiriladi. KDT ning 3 ta `*Interface.dll` iga TEGILMAYDI.
Eski `Mebelix.KdtQoshimcha.dll` plugin\ da qolsa, KDT uni birinchi yuklaydi va V7 plagin yuklanmaydi (stendda tasdiqlangan).
```powershell
$kdt = "D:\MachineryClientElectronicSaw"; $z = "D:\MebeliX_KDT\zaxira\v4_v6_eski"
New-Item -ItemType Directory -Force $z | Out-Null
foreach ($f in "0_MebelixBoot.dll","Mebelix.KdtQoshimcha.dll","Mebelix.KdtQoshimcha.uz.dll","Mebelix.KdtPlugin.Test.dll","mebelix_kdt.ini","mebelix_arra.txt") {
  if (Test-Path "$kdt\plugin\$f") { Move-Item "$kdt\plugin\$f" "$z\$f" -Force; "ko'chirildi: $f" } }
```
Agar 0-qadamda `PanelSaw.Base.dll.mebelix` bo'lsa (V5 qoldig'i) — bu KDT ning ASL nomini QAYTARISH: `Rename-Item "$kdt\PanelSaw.Base.dll.mebelix" "PanelSaw.Base.dll"` (faqat `PanelSaw.Base.dll` yo'q bo'lsa).

## 2-qadam: V7 ni nusxalash

```powershell
$kdt = "D:\MachineryClientElectronicSaw"; $manba = "<shu paket papkasi>"
Copy-Item "$manba\plugin\0_MebelixBoot.dll" "$kdt\plugin\" -Force
New-Item -ItemType Directory -Force "$kdt\plugin\MebeliX" | Out-Null
Copy-Item "$manba\plugin\MebeliX\*" "$kdt\plugin\MebeliX\" -Force
Get-ChildItem "$kdt\plugin" -Recurse | ForEach-Object { "{0} {1} {2}" -f $_.FullName, $_.Length, $(if (!$_.PSIsContainer) { (Get-FileHash $_.FullName -Algorithm MD5).Hash }) }
```
MD5 lar `URNATISH.md` dagi jadval bilan mos bo'lsin.

## 3-qadam: KDT ni ochish (foydalanuvchi ruxsati bilan) va tekshirish

KDT oddiy ochiladi. 15 soniya kut, keyin:
```powershell
$kdt = "D:\MachineryClientElectronicSaw"; $b = Get-Date -Format "yyyy-MM-dd"
Get-Process MachineryClientElectronicSaw | Select-Object Id, StartTime, Responding
Get-Content "$kdt\Log\MebeliX\yuklovchi_$b.log" -Tail 40
Get-Content "$kdt\Log\MebeliX\$b.log" -Tail 40
Get-Content "$kdt\Log\$b\加工数据回调.txt" -Tail 10
```

| Holat | Jurnalda | Nima qilinadi |
|---|---|---|
| A — tayyor | `MUVAFFAQIYAT: KDT hodisalari MebeliX plaginiga ulandi` va oldidan `KDT ning _callback idagi obyekt saqlandi … ProcessCallbackManager+<nom>` (KDT 3.0.2.2 da nom chalkashtirilgan bo'lishi mumkin) | 4-qadam |
| B — hodisalarsiz | `PCM 60 s ichida topilmadi — plagin KDT hodisalarisiz ishga tushadi` | KDT va MebeliX tugmasi ishlaydi, lekin KDT hodisalari kelmaydi. `yuklovchi_*.log` ni TO'LIQ ofisga yubor (unda diagnostika bor) |
| C — boot ishlamadi | `yuklovchi_*.log` yo'q | `加工数据回调.txt` dagi `插件加载异常` qatorini ofisga yubor |
| D — eski fayl | `XATO: jarayonda eski Mebelix.KdtQoshimcha … allaqachon yuklangan` | 1-qadam to'liq bajarilmagan — KDT ni yopib 1-qadamni takrorla |
| F — internal | `plagin turlari: IProcessCallback=INTERNAL`, `yuklash xatosi` | Plagin ulanmaydi, KDT normal. Jurnalni ofisga yubor |
| G — turlar yo'q | `XATO: KDT xotirasida PanelSaw.Base.ProcessCallbackManager … topilmadi` + `DIAGNOSTIKA` | Jurnalni TO'LIQ ofisga yubor |
| E — KDT g'ayritabiiy | KDT yopiladi, qotadi, xato oynasi | DARHOL «Qaytarish» |

KDT ning `找不到可用插件` yozuvi bu yerda NORMAL (KDT o'z skanerida plagin topmaydi — bizniki yuklovchi orqali ulanadi).

## 4-qadam: KDT panelidagi HAMMA MebeliX qo'shimchasini sinash (operator kesadi, sen kuzatasan)

KDT ning hamma funksiyasi avvalgidek ishlashini ham tekshir. Har bandni ✓ / ✗ bilan, skrinshot bilan HISOBOT_V7.md ga yoz.

| № | Nima | Qanday tekshiriladi | Kutilgan natija |
|---|---|---|---|
| 1 | KDT o'zi | Tugmalar, menyular, import, kesish, KDT loglari (`加工数据回调.txt` da `大板开始加工`) | O'zgarishsiz |
| 2 | «MebeliX» tugmasi | KDT asboblar panelida | Menyu: Chekni qayta chiqarish (MES), Stanokdagi cheklar, Arralar holati, Sozlamalar (parol) |
| 3 | Ranglar | Ish fayli import → avto kesish | Kesilayotgan detal sariq, kesilgan yashil (MebeliX ranglari) |
| 4 | Ko'rsatkich | Kesish paytida | Qizil uchburchak yonida miltillovchi o'q; jurnalda `Polosa: …`, `Keyingi polosa …` |
| 5 | **Klapan (bosim)** — menyu | Panelda «● Bosim: o'chiq» → bosing | Avto (sozlamalar bo'yicha) / Qo'lda: Давление 1 — rele O'CHIQ / Qo'lda: Давление 2 — rele YONIQ / Bosim funksiyasini o'chirish |
| 6 | Klapan — avto | Bitta listda «Avto» | Jurnalda `Bosim -> …`; klapan eshitiladi; belgi «● Давление N (авто)». Muammo bo'lsa → «Bosim funksiyasini o'chirish» |
| 7 | **Klapan — sozlamalar** | «MebeliX» → «Sozlamalar (parol)» → 70580124 | «Prijim bosimi (rele -> klapan -> 2 regulyator)» bo'limi: rejim, qoidalar (HDF/fanera, yupqa, tor detal), rele porti, «Rele YONIQ = Давление 2», «Releni qayta ulash» tugmasi, rele holati |
| 8 | Arra hisobi | «MebeliX» → «Arralar holati» | Asosiy va podrezka arra metrlari, limitlar |
| 9 | Sozlamalar oynasi | Yuqoridagi oyna | Hamma bo'lim ochiladi, «Saqlash» ishlaydi (ini o'zgarishini ko'rsat), «Yopish» |
| 10 | Ish jurnali | `plugin\MebeliX\malumot\jurnal\ish_<sana>.jsonl` | Har list/detal yozuvi (MES o'chiq bo'lsa ham), `h` xesh zanjiri |
| 11 | Chek — fayl sinovi | 5-qadam | — |

MES qismi (kirish, smena, ishlar navbati, MES cheki) 1-bosqichda O'CHIQ (`MesYoqilgan=0`) — server tayyor bo'lgach yoqiladi.

## 5-qadam: chek sinovi (KDT ning o'z cheki «Динамич.печать» da qoladi — unga TEGILMAYDI)

Chek MES cheki maketida chiqadi (logo, N, ID, loyiha, o'lcham, nom, material, sana, QR, eskiz). Avval qog'ozsiz:
1. KDT ni yopmasdan: «MebeliX» → «Sozlamalar (parol)» → «MebeliX MES» bo'limi:
   - «Har kesilgan detalga stanokda MES cheki …» belgisini qo'y;
   - «Chek printeri» = `png:D:\MebeliX_KDT\chek_sinov`; «Stanok nomi» = `KDT-1` (yoki egasi aytgan nom);
   - «Saqlash» (darhol kuchga kiradi, KDT qayta ochilmaydi). Bitta list kesilsin.
2. `D:\MebeliX_KDT\chek_sinov\chek_*.png` paydo bo'ladi — har kesilgan detalga bittadan. PNG larni ko'r (Read), QR matni `.txt` da.
   Jurnalda `Chek № N (maket) -> …`. Detal yozuvida `"chek":"MXKDT:…"`.
3. «MebeliX» → «Stanokdagi cheklar» — ro'yxatda shu cheklar; bittasini tanlab «Qayta chiqarish» → yana PNG.
4. Printer: «Chek printeri» ni BO'SH qil (Godex avtomatik) → «Saqlash» → «Sinov cheki» → Godex dan BITTA sinov cheki chiqadi.
   Uni operator rasmga olsin (egasiga yuboriladi). Qog'oz o'lchami 80×60 mm — sig'ishini tekshir.
5. Sinovdan keyin «Har kesilgan detalga … chek» belgisini OL → «Saqlash» (KDT ning o'z cheki bilan ikki chek chiqmasin). KDT chop etishini «Не печатать» ga
   o'tkazish — FAQAT egasi aytganda va operator o'zi qiladi (Параметры настройки → Этикетка → Печать).

## Qaytarish (to'liq asl holat)

KDT yopiladi (ruxsat bilan), so'ng:
```powershell
$kdt = "D:\MachineryClientElectronicSaw"; $z = "D:\MebeliX_KDT\zaxira\v7_olingan"
New-Item -ItemType Directory -Force $z | Out-Null
if (Test-Path "$kdt\plugin\0_MebelixBoot.dll") { Move-Item "$kdt\plugin\0_MebelixBoot.dll" "$z\" -Force }
if (Test-Path "$kdt\plugin\MebeliX") { Move-Item "$kdt\plugin\MebeliX" "$z\MebeliX" -Force }
Get-ChildItem "$kdt\plugin"     # faqat KDT ning 3 ta *Interface.dll i qolishi kerak
```
KDT ochiladi — `找不到可用插件` (avvalgi normal holat). Yoki tezroq: `plugin\MebeliX\mebelix_kdt.ini` da `Yoqilgan=0`
(plagin hech narsa qilmaydi, lekin yuklanadi).

## Remote Control
Ofis sessiyasi (`Papka mazmuni`) senga vazifa yuborishi mumkin — shu qoidalar doirasida bajar.
