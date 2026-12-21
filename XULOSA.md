# KDT MebeliX Qo'shimcha — Loyiha Xulosasi

Sana: 2026-12-17
Holat: V7 tayyorlandi va stendda sinaldi (pastda). V6 stanokka QO'YILMAYDI — stendda ishlamasligi tasdiqlandi.
V7 ning `0_MebelixBoot.dll` i GitHub Actions'da yig'ildi (2026-12-17, `build/boot-dll` e32978f) va stendda KDT `LoadPlugins` orqali ishladi.
Paket to'liq. Keyingi qadam — stanokda o'rnatish (`STANOKKA_OTISH_REJASI.md`, `11_stanok_paket_v7\CLAUDE.md`).

### Egasining talabi (2026-12-17)
1. KDT ning hech narsasi o'zgartirilmaydi — mazmuni ham, **nomi ham** (V5/V6 dagi nom o'zgartirish ham yo'q).
2. MebeliX qo'shimchalari KDT oynasi ichida ishlaydi; hammasi MebeliX mulki.
3. KDT va MebeliX **teng**: KDT ning barcha funksiyalari avvalgidek ishlaydi, bizniki ularni almashtirmaydi va to'smaydi.

---

## Maqsad

KDT KS828D avtomatik panel arrasi (KDT_PreSize 3.0.2.2, WinForms, 32-bit .NET 4.7.2) ichiga
MebeliX qo'shimchalarini qo'shish. KDT dasturi buzilmaydi — faqat plugin mexanizmi orqali
o'z interfeyslarimiz qo'shiladi.

KDT dasturi: `D:\MachineryClientElectronicSaw` (stanok kompyuterida)

## Rejadagi funksiyalar

1. **Xarita ranglari** — kesish xaritasida va berilish panelida:
   - Plita = ko'k (KDT niki), teksturali bo'lsa tekstura ko'rsatiladi
   - Qisman kesilgan = sariq; tugallangan = yashil; nostandart = binafsha (#a78bfa)
   - Ombordan olingan qoldiq plita = jigarrang
   - Omborga ketadigan qismlar = teal zebra "OMBOR"; mijozga = ko'k zebra "MIJOZGA"
   - Qizil ishlatilmaydi (KDT ning qizil uchburchagi bilan chalkashmasligi uchun)
   - Berilish tomonida miltillovchi ko'rsatkich

2. **Tekstura** — KDT simulyatsiyasida va chekda ko'rsatiladi

3. **Chek bosish** — MES chek, KDT/MX kroy emas. KDT "Не печатать" rejimida

4. **Bosim relesi** — USB-TTL CH340 rele (COM18), 2 ta qo'l regulyator o'rtasida klapan almashtiradi:
   - Rele ON = past bosim
   - Avto qoidalar: material nomi, qalinlik, beam kengligi bo'yicha
   - Rejimlar: avto / manual 1 / manual 2 / off
   - Beam tushishidan OLDIN almashadi

5. **MES integratsiya** — har bir kesilgan detal → MES scan + MES chek

6. **Ishchilar** — arrachi badge/login bilan kiradi, 1- va 2-yordamchi tanlaydi.
   Yordamchilar parolsiz. Scan arrachi nomiga yoziladi.

7. **Ikki arra** — asosiy va podrezka. Kesish metrlarini doim hisoblash. Limit oshsa ogohlantirish.

8. **Qayta chek bosish** — ma'lum detal uchun. Miscut = brak.

9. **Smena topshirish** — admin yopishi kutilayotgan smena, ish haqi ushlanishi, logout to'sig'i.

## Texnik muammo

KDT exe native packer bilan qadoqlangan. PanelSaw.Base xotiraga (embedded) yuklanadi.

**TUZATISH (2026-12-17, stanok ETW + KDT xato izlari):**
- Haqiqiy KDT 3.0.2.2 jarayonida `PanelSaw.Base` nomli assembly YO'Q. Faqat `MachineryClientElectronicSaw 3.0.2.2`
  (PublicKeyToken=461d39c4a423da0b) va `_` bor. PanelSaw.* turlari shu qadoqlangan asosiy assembly ichida.
- `全局异常捕获.txt` dagi xato izlarida `PanelSaw.Base.XMLHelper.UpdateNode` bor: ochiq nomlar saqlangan,
  ichki metodlar chalkashtirilgan. Diskdagi `PanelSaw.Base.dll` esa chalkashtirilmagan — boshqa nusxa.
- V7 yuklovchi 0.2 assembly nomi bo'yicha qidirgani uchun stanokda «topilmadi» dedi. **0.3** turlarni tur nomi bo'yicha
  qidiradi, `_callback` maydonini maydon turi bo'yicha topadi.
- Stend `v7_birlashgan` / `v7_boot_birlashgan` da ULANDI. Imzolangan, boshqa nomli assemblyni AssemblyResolve qabul qiladi.
  `IProcessCallback` internal bo'lsa ulanmaydi (aniq xabar) — u holda boshqa usul kerak.
Plugin `Assembly.LoadFrom` bilan yuklanganda, .NET probing PanelSaw.Base.dll ni diskdan
ham yuklaydi → jarayonda IKKI PanelSaw.Base → `IProcessCallback` tip nomuvofiqligi →
`IsAssignableFrom=false` → plagin yuklanmaydi.

### ProcessCallbackManager (PanelSaw.Base ichida, IL dan)

```
if (!IsNullOrEmpty(_pluginDir) && Directory.Exists(_pluginDir))
  foreach (f in Directory.GetFiles(_pluginDir, "*.dll"))
    try {
      foreach (t in Assembly.LoadFrom(f).GetTypes())
        if (typeof(IProcessCallback).IsAssignableFrom(t) && !t.IsInterface)
        { _callback = (IProcessCallback)Activator.CreateInstance(t); return; }
    } catch (ex) { LogHelper.WriteLog("插件加载异常: " + ex.Message); }
  LogHelper.WriteLog("找不到可用插件");
```

### Packer xulq-atvori

- PanelSaw.Base, PanelSaw.PanelCut, PanelSaw.BoardCut, PanelSaw.Import,
  PanelSaw.SingleOp, MachineryClient.Common — HECH BIRI diskdan yuklanmaydi.
  Hammasini packer xotiraga (byte[]) yuklaydi "Neither" kontekstda.
- Packer da AssemblyResolve handler **YO'Q** (V5 bilan tasdiqlangan).
- Packer exe.config dagi appDomainManager ni **qabul qilmaydi** (V3 bilan tasdiqlangan).

## Sinab ko'rilgan yondashuvlar (V1-V6)

### V1 — To'g'ridan-to'g'ri IProcessCallback plugin
**Natija:** 找不到可用插件 (IsAssignableFrom=false)
**Sabab:** Ikki PanelSaw.Base (xotiradagi va diskdagi) → tip nomuvofiq

### V2 — Culture=uz (Cecil bilan qayta yozish)
**Natija:** 插件加载异常 ReflectionTypeLoadException
**Sabab:** PanelSaw.Base.resources Culture=uz bilan topilmadi, handler yo'q

### V3 — AppDomainManager (exe.config orqali)
**Natija:** KDT 3 soniyada yopildi (ExitCode=0)
**Sabab:** Packer exe.config dagi appDomainManagerType ni CLR ga o'tkazmaydi

### V4 — Module initializer (.cctor on <Module>)
**Natija:** 找不到可用插件 (modul initsializatori ishlamadi)
**Sabab:** .NET Framework da GetTypes() — sof metadata refleksiya, JIT/kod bajarilmaydi.
Stend sinovi yanglish natija berdi (test kodi Boot.qoyildi maydoniga murojaat qilib
modul initsializatsiyasini tetikladi, ProcessCallbackManager buni qilmaydi).

### V5 — PanelSaw.Base.dll nomini o'zgartirish
**Natija:** 插件加载异常 ReflectionTypeLoadException
**Sabab:** Packer da AssemblyResolve handler **YO'Q**. Probing muvaffaqiyatsiz bo'lganda
hech kim assemblni hal qilmaydi → istisno.

### V6 — C++/CLI mixed-mode DLL ✅ BUILD TAYYOR
**Tamoyil:** `Assembly.LoadFrom("0_MebelixBoot.dll")` → `LoadLibrary` → native **DllMain** →
background thread → 3 soniyadan keyin:
1. AssemblyResolve handler ro'yxatdan o'tkazadi
2. Mebelix.KdtQoshimcha.dll ni byte[] dan yuklaydi
3. Handler PanelSaw.Base probing uchun xotiradagi nusxani qaytaradi
4. ProcessCallbackManager instance topib, _callback maydoniga plagin o'rnatadi

**Build:** GitHub Actions (windows-2022 + MSVC x86 + /clr), jasper2233/MebeliX_Kroy
repoda build/boot-dll branch da. DLL hajmi: 35840 bayt.

**Holat:** ISHLAMAYDI (stend `_sinov\v7_sinov`, 2026-12-17, KDT ning haqiqiy `LoadPlugins` kodi bilan):
- nom o'zgartirilmasa: KDT `LoadPlugins` plugin\ dagi plaginni yuklab diskdagi PanelSaw.Base ni ham yuklaydi →
  `Assembly.Load(byte[])` qilingan plagin ham o'shanga bog'lanadi → `Plagin turi topilmadi`;
- nom o'zgartirilsa: logda `MUVAFFAQIYAT`, lekin plagin o'lik — byte[] dan yuklanganda `Location` = "" va
  `Path.GetDirectoryName("")` .NET Framework da istisno → `Soz` = null, hech narsa ishlamaydi va jurnalga ham yozilmaydi.
- `FindPcmInstance` barcha static maydonlarni o'qib, KDT klasslarining static konstruktorlarini ishga tushirishi mumkin edi.

### V7 — KDT fayllariga tegmasdan ✅ STENDDA ISHLADI
```
plugin\0_MebelixBoot.dll            C++/CLI: DllMain → fon oqimi → faqat KDT jarayonida → MebeliX\Mebelix.Yuklovchi.dll
plugin\MebeliX\Mebelix.Yuklovchi.dll    C#: xotiradagi PanelSaw.Base (Location bo'sh) + AssemblyResolve (faqat Culture=uz so'roviga)
                                        + PCM qidiruvi (static konstruktorlarni ishga tushirmaydi) + ulash + kuzatuv
plugin\MebeliX\Mebelix.KdtQoshimcha.dll plagin; PanelSaw.Base havolasi O'ZIMIZNING DLL da Culture=uz (build.cmd, HavolaQayta)
```
- KDT plugin\MebeliX\ ichki papkasini skanerlamaydi → diskdagi PanelSaw.Base hech qachon yuklanmaydi.
- KDT `_callback` da o'zining `ProcessCallbackManager+EmptyCallback` obyektini saqlaydi (null emas). V7 uni (yoki boshqa
  plaginni) `Plagin.Oldingi` ga oladi: har hodisa avval KDT obyektiga, keyin MebeliX ga. KDT obyektining xatosi KDT ga qaytadi.
- PCM 60 s da topilmasa plagin baribir ishga tushadi (oyna, ranglar, ekrandagi «Ширина обработки» bo'yicha rele), qidiruv
  fonda davom etadi; jurnalga diagnostika (formalar, static maydonlar) yoziladi.
- Stend natijasi (5 rejim): v6_asl ✗, v6_nom ✗ (o'lik plagin), v7 ✓, v7_kdtplagin ✓ (KDT obyekti ham, MebeliX ham hodisani oldi),
  v7_eski ✗ — plugin\ da eski `Mebelix.KdtQoshimcha.dll` qolsa KDT uni avval yuklaydi; yuklovchi aniq xato yozadi → o'rnatishda olib tashlanadi.
- Tekshirildi: stanokda VC++ 2019 x86 runtime 14.20 bor; boot DLL ning 9 ta VCRUNTIME140 importi 14.00 dan beri mavjud.
- Stanokda bridge-agent yo'q (`%APPDATA%\MebelixAgent\.env` yo'q) → MES yoqilganda `MesToken` ini ga yoziladi.

### MES qoidasi (egasi, 2026-12-17) — plaginda tayyor, stendda sinalgan
- MES ni arrachi o'zi yoqadi (plaginda kiradi) → KDT yopilguncha ishlaydi. KDT ochilganda MES o'chiq.
- Kirmasdan ishlash mumkin: hech narsa MES ga ketmaydi, skan (ish haqi) yo'q, lekin har list/detal ish jurnaliga
  (`plugin\MebeliX\malumot\`, xesh-zanjir) yoziladi. Kirgach jurnal, tig' statistikasi, andon — hammasi o'zi MES ga ketadi;
  MES siz ish kirgan arrachining hisobiga (kirishdan OLDIN unga ko'rsatiladi).
- Oynalar modal emas, MES so'rovlari fon oqimida (stend `v7_ui`: MES 3 s kechikkanda KDT UI 0 ms).
- Ranglar: KDT ning «kesilyapti/kesilgan» ranglari xotirada MebeliX ranglari bilan almashtiriladi (egasi ma'qulladi, ramka emas).
- **Ishlar navbati:** alohida oyna, ishlar prioritet tartibida va mijoz nomi bilan.
  - MES yoqilganda hamma ish fayllari stanokka oldindan yuklanadi (`plugin\MebeliX\ishlar\`), shuning uchun internet uzilsa ham ish davom etadi.
  - «KDT ga yuklash» faylni KDT ning «Открыть» oynasida faqat tanlaydi; «Открыть» ni operator bosadi (egasi: «favqulodda adashish bo'lsa
    tizimda muammolar ko'payadi»). Stend `v7_ui`: plagin bosmadi, operator bosgach KDT faylni oldi.
- **Chek (egasi 2026-12-17):** har kesilgan detalga chek, ID si tizimda (`Chek.cs`, `Qr.cs`, `ChekOyna.cs`; `ChekLokal=1`, sukut 0).
  - Egasi: «bizga o'zimizni chek kerak — MES cheki (MX kroyda qanday chiqsa); MES yoqilmasdan ishlansa ham MES qabul qiladigan chek».
  - MES yoqiq + MES detali — MES cheki (agent); qolganiga (MES siz yoki `MesYoqilgan=0`, begona fayl) chekni plagin chiqaradi.
  - Plagin cheki MES cheki maketida (labels.py render_label_png koordinatalari, MES logosi). MES detaliga — MES ning o'zi chizgan
    cheki (oldindan, sanasiz; sana plagindan), yo'q bo'lsa maket + MES nusxasi QR'i (keshdan), tugasa `MXKDT:<id>`.
  - KDT ning o'z cheki («Динамич.печать») — MES cheki ishlagach operator «Не печатать» qiladi (egasi qarori 16.12; biz tegmaymiz).
  - QR kodlovchi o'zimizniki (tashqi kutubxonasiz): 42/42 holatda Python `qrcode` bilan modulma-modul bir xil, OpenCV hammasini o'qidi.
  - Stend `v7_mes`: 6 chek (1 tasi oldindan olingan MES cheki), QR'lar OpenCV bilan o'qildi; zanjir 15/15
    (`_sinov\v7_sinov\stend_natija_2026-12-17_mes_maket.txt`, solishtirish: `_sinov\v7_sinov\chek_solishtirish.png`).
  - Stend `v7_ui`: panel menyulari (MebeliX, «● Давление» klapan menyusi), sozlamalarda klapan va chek bo'limlari bor.
- **Stanokda saqlash:** jurnal va fayllar 31 kun turadi, eskisi o'chadi, yuborilmagani o'chirilmaydi.
  - Arra statistikasi (`stat`) va holat (`holat`, OYY) ham jurnal orqali yuboriladi.
- **MES server qismi** yozildi: MES repo, PR #41 (egasining 2-javoblari bilan yangilangan: chek, buxgalter tasdig'i, hodim qarzi,
  MES detaliga ushlanma yo'q, hodimga alohida stavka; MES cheklari oldindan; oracle 67/67).
  - Joyi: `feat/kdt-pilniy-sentr-mes` branchi, `KDT PILNIY SENTR UCHUN MES ga/` papkasi (README + patch).
  - Dasturchilar ko'rib chiqib qo'shadi.
  - Plagin tomonidan shartnoma: `07_mebelix_kdt_plugin\MES_SERVER_TALABLARI.md`.
  - PR #35–#41 hali merge qilinmagan.

## Papka tuzilishi

```
D:\KDT KOPIYA\
├── XULOSA.md                           ← shu fayl
├── 07_mebelix_kdt_plugin\              ← plagin manba kodi
│   ├── src\                            ← C# manba fayllar
│   │   ├── Plagin.cs                   ← asosiy IProcessCallback implementation
│   │   ├── Sozlama.cs                  ← sozlamalar
│   │   ├── Rele.cs                     ← relay boshqaruv
│   │   ├── Bosim.cs                    ← bosim qoidalari
│   │   ├── IshXml.cs                   ← KDT XML o'qish
│   │   ├── Qatlam.cs                   ← xarita qatlami
│   │   ├── MesKlient.cs               ← MES API klient
│   │   ├── Smena.cs                    ← smena boshqaruv
│   │   ├── Arra.cs                     ← arra hisobi
│   │   ├── Qayta.cs                    ← qayta chek (MES)
│   │   ├── Chek.cs / Qr.cs / ChekOyna.cs ← stanok cheki: chizish, QR, chop etish, MES nusxalari keshi, qayta chiqarish
│   │   └── Oyna.cs                     ← oyna/UI
│   ├── boot\                           ← V4 boot (modul initsializator, ISHLAMADI)
│   │   ├── MebelixBoot.cs
│   │   ├── ModulQosh.cs               ← Cecil asbob
│   │   └── ...
│   ├── boot_v6\                        ← V6 boot (ISHLAMAYDI — tarix uchun)
│   ├── boot_v7\                        ← V7 boot: boot.cpp + .github\workflows\build.yml (GitHub: build/boot-dll)
│   ├── yuklovchi\Yuklovchi.cs          ← V7 C# yuklovchi
│   ├── bin\MebeliX\                    ← build.cmd natijasi (V7): Yuklovchi + plagin (Culture=uz)
│   ├── bin\                            ← build qilingan pluginlar
│   │   ├── Mebelix.KdtQoshimcha.dll   ← eski V1 plugin (110 KB; V7 niki bin\MebeliX\ da, 175 KB)
│   │   └── Mebelix.KdtQoshimcha.uz.dll← V2 variant (ISHLAMADI)
│   ├── kdt_ref\                        ← KDT referens DLL lari
│   │   ├── PanelSaw.Base.dll
│   │   ├── MachineryClient.Common.dll
│   │   └── PanelSaw.PanelCut.dll
│   ├── asbob\                          ← asboblar
│   │   ├── HavolaQayta.cs / .exe     ← assemblni havola qiluvchi
│   │   └── Mono.Cecil.dll
│   └── build.cmd                       ← build skript
├── 11_stanok_paket_v7\                 ← V7 stanok paketi: CLAUDE.md (stanokdagi Claude uchun), URNATISH.md, plugin\
├── 10_stanok_paket\                    ← ESKIRGAN (V3 — KDT ni yopgan; exe.config ni o'zgartiradi). O'rnatilmaydi!
│   ├── URNATISH.md
│   ├── MebelixBoot.dll
│   ├── MachineryClientElectronicSaw.exe.config
│   └── plugin\
├── _sinov\                             ← sinovlar va stend
│   ├── kdt_stend\                      ← KDT stend muhiti (barcha DLL lar)
│   │   ├── Stend.cs / .exe            ← stend dasturi
│   │   ├── V4Full.cs / .exe           ← V4 sinov
│   │   ├── V4Debug.cs / .exe
│   │   ├── V4Sinov.cs / .exe
│   │   ├── BootSinov.cs / .exe
│   │   ├── BootSinov2.cs / .exe
│   │   ├── ModulSinov.cs / .exe
│   │   ├── YuklashSinov.cs / .exe
│   │   └── ... (KDT DLL nusxalari)
│   ├── kdt_papka\                      ← KDT konfiguratsiya namunasi
│   ├── kozgu\                          ← ekran tasvirlari va test asboblari
│   ├── mes_sinov\                      ← MES API sinov
│   └── ... (sinov fayllar va ekran tasvirlari)
```

## Muhim ma'lumotlar

- **KDT PLC porti:** COM2 — rele bilan HECH QACHON ochilmasligi kerak
- **Rele porti:** COM18 (USB-TTL CH340) — fizik tekshirilgan, ishlaydi
- **Sozlamalar paroli:** 70580124
- **GitHub akkaunt:** jasper2233 (MebeliX_Kroy), dshukriddinov (MebeliX-Mes-System, dev branch)
- **MES PRlar:** #36-#40 owner reviewni kutmoqda (dev branchda)
- **MX kroy:** D:\cloude giblab jasur\MebeliX_Kroy, port 8000

## Qoidalar

- KDT faylining mazmunini ham, **nomini ham** o'zgartirish man (2026-12-17 dan). Faqat plugin\ ga yangi fayl qo'shiladi.
- KDT va MebeliX teng: KDT funksiyasini almashtiruvchi yoki to'suvchi narsa qilinmaydi.
- HASP/litsenziyaga tegish man.
- Stanokda harakat tugmalarini bosish man.
- KDT MySQL bazasini o'zgartirish man.
- Buzish buyrug'iga javob: **YO'Q**.

## 2026-12-17 kech: plagin 0.2.1 (fleshka `V7_UZGARISH`, MD5 F5FF85A05BF16CAB50349BF0B515A186)
- **Xarita (ranglar, o'q, avto bosim oldindan)**: stanokda ulanmagan edi. Sabab: KDT 3.0.2.2 da yopiq maydon nomlari chalkashtirilgan.
  `Qatlam.cs` endi maydonlarni tur bo'yicha topadi. Stendda (5 maydon nomi chalkashtirilgan PanelCut) ulandi.
- **Podrezka**: sukut `doim` (egasi). `btnScoringSaw` holati o'zgarishi jurnalga yoziladi.
- **Sozlamalar**: ro'yxatlar va «Saqlansinmi?».
- **Tekstura (egasi 17.12)**: har detalda o'z teksturasi, ya'ni detal BO'YI bo'ylab (o'lchamda birinchi yoziladi).
  - Bo'y/en KDT faylidagi `<parts>` jadvalidan olinadi.
  - KDT `texture="1"` detallarga o'zi chizadi, plagin qolganiga aynan KDT uslubida (kumush, DashDot, 100 mm).
  - Plagin KDT chizib bo'lgach chizadi, chunki KDT ning polosa qatlami ichkarida chizilganni yopib qo'yar edi.
  - Sozlama: `TeksturaChiziq` = hammasi / teksturali / ochiq.
  - MES keshidagi `texture` ham hisobga olinadi.
  - Yangi MX Kroy fayli 1308 Diyor: 65 detal teksturali (hammasi list bo'ylab), 25 teksturasiz (13 tasi burilgan).
  - Tahlil skripti: `_sinov\v7_sinov\teks_tahlil.py`.
- Stend natijalari: `_sinov\v7_sinov\stend_natija_2026-12-17_plagin021.txt`, `xarita_tekstura_1308_*.png`.
- **TUZATISH (egasi, 17.12 kech):** tekstura detal bo'yi bo'ylab EMAS, listniki. Teksturali listdan kesilgan HAR detalda list
  teksturasi yo'nalishi saqlanadi, burilgan detalda ham.
  - Plagin teksturali listning hamma detaliga list bo'ylab ingichka (1 px), uzluksiz, biroz to'lqinli to'q kulrang chiziq chizadi.
  - Yo'nalish listdagi teksturali detallardan aniqlanadi (bo'yi `<parts>` l), ular bo'lmasa listning uzun tomoni.
  - KDT ning o'z qoidasi MX Kroy burib yozgan listda (panel5: l=1830 w=2750) xato yo'nalish beradi. KDT ning kumush shtrixiga tegilmaydi.
  - Teksturasiz listda chiziq yo'q. Sozlama `TeksturaChiziq=avto|hammasi|ochiq`.
  - Yakuniy DLL: 201728 B, MD5 A73D944ABF89C4ADD414564675B1ACDA.

## Plagin 0.2.2 (2026-12-17 16:05) — KDT detali → XML detal bog'lash
- Stanok topilmasi (0.2.1, 1308 fayl): ekranda panel1, jurnalda `list panel2 … 4:1`; 420×371 nostandart binafsha emas.
  Sabab: KDT xotirasidagi `TargetBoard.id` XML `<part id>` ga teng emas (stanokda import `D:\workstation` orqali), 0.2.1 faqat id bo'yicha bog'lagan.
  Chekdagi `mebelix_label` ham shundan olinardi — chek sinovi 0.2.1 bilan o'tkazilmadi.
- Tuzatish `IshXml.Top(tb, panelIshora, out usul)`:
  - id bo'yicha topilgan detal faqat ProcessInfo kodi (`printCode`=`print_code`, `p_code`=`code`), o'lcham (`cut` × ota polosa `w`) va list paneli mos bo'lsa;
  - aks holda `print_code`/`code` + o'lcham;
  - list paneli = detallar ko'pchilik ovozi (`KopchilikPaneli`); kesishda ovoz detal turgan KDT listining hamma detallaridan;
  - XML da o'lcham yo'q bo'lsa id rad etilmaydi.
  - Qatlam (ranglar, tekstura, ombor listi) va Plagin.OnFinishedProductCut (chek/label) shu orqali.
- Diagnostika: `Bog'lash diagnostikasi: …` (bir marta, fayl × list, har detal qatori), kesishda `Detal …: XML bog'lash — …`.
- Stend: tb.id +60 surilgan 1308 — panel1 16/16, panel5 9/9 kod+o'lcham, tekstura 5:0 / 0:9, binafsha to'g'ri; V7 regressiya ✓.
- DLL 207872 B, MD5 6883D9EACF1F451621A04C82A6919D4A. Zaxira: `_sinov\*.bak_boglash`. Yo'riqnoma: `11_stanok_paket_v7\PLAGIN_0.2.2.md`.

## Plagin 0.2.3 (2026-12-17 16:55) — 0.2.2 o'rnatilmagan, hammasi shu versiyada
- **Asosiy xato (stanok, 1345 Farhod):** ish fayli faqat KDT ishga tushganda (`sawconfig.db` regex — birinchi, ESKIRGAN moslik) va
  OnLargeBoardStarted da yangilanardi → import qilingan yangi ish kesishgacha eski fayl bilan bo'yalgan (nostandart binafsha emas).
  Tuzatish: `Plagin.ListFayli(BoardInfo)` — har KDT listi o'z `CompleteBoard.folderName/fileName` i bilan; `XaritadanFayl` IshFayli ni
  yangilaydi; `sawconfig.db` — faqat zaxira (mavjud va eng yangi); `IshXml.Ol` — fayllar keshi, yo'q fayl uchun BO'SH (oldingisi emas);
  fayl listga mos kelmasa (topilgan < yarmi) — rang/tekstura/chek labeli yo'q, `DIQQAT … MOS EMAS`.
- Keyingi polosa: stanok xaritasi opb = `OpBoardStruct` (o'ram) → ichidagi himoyalangan `OpMidBoardCutEx` (tur bo'yicha) →
  `NextMachiMiddleBoard` (ochiq) → `GetMachiningCompBoard(MachiningMiddleBoard)` (ochiq); `midBoardIdWait` 0 = yo'q (KDT qoidasi).
- O'q: `MulSingleTurnBoardImage` listning SCopy nusxasini chizadi — polosa qiymat bo'yicha (qatlam, o'lcham, x/y, id) solishtiriladi.
- Ish jurnali: `MesYoqilgan || ChekLokal` (egasining A qarori — chek doim MebeliX niki, har chek ID si jurnalda).
- **Bosim kartasi** (egasi: «bosim datchigi holati shu yerda edi» — avvalgi OZ_PANEL `BOSIM_JOY`): `BosimKarta.cs`, KDT tugmalari
  konteyneriga (btnScoringSaw.Parent) xotirada, tugmalar OSTIDAGI bo'sh joyga, `SendToBack`; har soniya joy qayta hisoblanadi;
  joy yo'q bo'lsa — ko'rsatilmaydi, jurnalga konteyner tarkibi. Bosilsa — bosim rejimi menyusi. ini `BosimKarta=1`.
- Stend: ketma-ket 1308 → Farhod (kesishsiz) — 3+3 binafsha; opb `OpBoardStruct` taqlidi + nusxa polosalar — keyingi polosa va o'q ✓;
  1308 id +60 — 16/16, 9/9; V7 regressiya ✓. DLL 221696 B, MD5 89A4C1EFFD83C96F6F00B31CA66E4473. Yo'riqnoma `PLAGIN_0.2.3.md`.

## Plagin 0.2.4 (2026-12-17 17:40) — 0.2.3 o'rnatilmagan, hammasi shu versiyada
- **Qoldiq ranglari (egasi):**
  - yo'l-yo'l / shtrix yo'q;
  - ombordan olingan list — TO'LIQ och jigarrang (`#C89B6E`, alfa 235), detallar orasidagi KDT foni ham. Fon listning BIRINCHI detali hodisasida, KDT polosa ramkalaridan oldin chiziladi (Region.Exclude — detal joylari tegmaydi). List markazida katta qora «OMBORDAN» — har detalga Clip bilan bo'lib chiziladi;
  - omborga qoladigan qoldiq — TO'LIQ firuza, markazida «OMBORGA» va «№N»; list teksturali bo'lsa tekstura chizig'i ham;
  - mijozga ketadigan qoldiq — KDT rangi, MebeliX chizmaydi;
  - jigarrang ramka va «OMBORDAGI QOLDIQ LIST» olib tashlandi.
- **KDT o'lcham raqamlari:**
  - `OpBoardDraw.OneTargetBoard` tartibi: to'ldirish → kesilyapti/kesilgan rangi → ramka → `DrawRectSize` (o'lchamlar) → `GetTargetBoardShowCode` hodisasi → kod va chiqindi belgisi (pastki o'ng burchak);
  - bo'yoqdan keyin ramka va o'lchamlar KDT ning yopiq `DrawRectSize` i bilan (nom, aks holda imzo `float(Graphics, RectangleF, string, string, int, bool, bool)` bo'yicha) qayta yoziladi; topilmasa plagin o'zi yozadi;
  - KDT `_applyOffset` da detalni `currentTrim - otrim` ga suradi; bo'yoq deyarli shaffof emas, shuning uchun eski raqam ko'rinmaydi.
- **KDT sarig'i:** kesilayotgan detallar `OpBoardStruct.GetCurrentCutIdHashtableMultiple(GetCurrentMachiningBoardList dagi indeks)` dan olinadi (ochiq, faqat yangi Hashtable quradi). Ularga va kesilganlarga MebeliX rangi chizilmaydi (binafsha ham).
- **Bosim kartasi:** joy tugmalar panelida, keyin 3 darajagacha ota panellarda qidiriladi (Table/FlowLayoutPanel ga qo'shilmaydi). Joy pastdan birinchi ko'rinadigan KDT boshqaruvigacha; ko'rinadigan KDT boshqaruvi bilan ustma-ust tushmaydi. Jurnalda konteynerlar zanjiri.
- **Stend:**
  - 1343 Sarvar panel1/panel3 (kesishsiz va kesish davomida);
  - 1308 panel7 (mijoz);
  - FlowLayoutPanel + «Положение толкателя» varianti;
  - V7 regressiya ✓.
- DLL 228352 B, MD5 42C0F8EF55A003CB9C0D80305434EB39. Yo'riqnoma `PLAGIN_0.2.4.md`.

## Plagin 0.2.5 (2026-12-18) — 0.2.4 o'rnatilmagan
- Egasi (18.12):
  - ranglar ish KDT ga **yuklanishi bilan**, «Пуск» dan oldin ko'rinsin. 0.2.1 da faqat kesishdan keyin ochilgan — eskirgan ish fayli xatosi, 0.2.3+ da tuzatilgan;
  - stend «hodisasiz» rejimi qo'shildi: KDT kesish hodisasi umuman kelmaydi; Sarvar va Farhod da ranglar darhol chiqdi;
  - kesish jarayonidagi ranglar o'zgarmaydi.
- **Omborga qoladigan qoldiq kesilgandan KEYIN HAM firuza «OMBORGA №…»** (`DetalChizildi`: `tb.machined && !omborga` → chiqish). Sabab: operator adashib mijozga bermasin.
- Stend «hammakesilgan»: «OMBORGA №7» firuza qoldi, qolgan detallar yashil.
- DLL 228352 B, MD5 8597A2D1F6754F1ED72A803CB4EE96D8. Yo'riqnoma `PLAGIN_0.2.5.md` (+ `PLAGIN_0.2.4.md`, `PLAGIN_0.2.3.md`).

## Plagin 0.2.6 (2026-12-18) — 0.2.5 o'rnatilmagan
- **Egasi:**
  - «ombordan» — omborga qo'yilgan qoldiq bo'lak, MX bazasi ro'yxatidan, MX Kroy belgilaydi;
  - butun odatiy list (2750×1830, 2800×2070, 2440×1220 …) va mijozning o'z materiali — KDT rangida;
  - ombordan qoldiq kesishda kesish ranglariga o'tadi.
- **MX Kroy tekshirildi:**
  - `saw_kdt_xml.py` belgini `is_remnant or source_remnant_id` bo'yicha qo'yadi;
  - `is_remnant` faqat reestrdan qo'shilganda (`source_remnant_id` bilan) qo'yiladi; `offer` vaqtinchalik;
  - omborga/mijozga — `warehouse.offcut_fate` (MES bilan bitta qoida).
- **Plagin himoyasi:** `QoldiqListmi` → `ButunList`: KDT `CompleteBoard` o'lchami `StandartListlar` (ini, sozlama oynasi) yoki shu ishdagi belgisiz panel o'lchamiga teng bo'lsa (±1 mm, ikki yo'nalish) — jigarrang yo'q, `DIQQAT`.
- «1343 Sarvar test» dagi `mebelix_qoldiq_list` sinov uchun qo'lda qo'yilgan (asl faylda yo'q).
- Stend: A, B, C holatlari; V7 regressiya ✓. DLL 230912 B, MD5 5C3A88852CE3AE1A280EF3FFBA4D4DD8.

## Plagin 0.2.7 (2026-12-18) — omborga qoladigan astatka: chek va MES ombori
- **Egasi (tasdiqlangan):**
  - MX Kroy «omborga» astatkasi MES omborida kutiladi;
  - list oxirida stanokda «QOLDIQ» cheki chiqadi;
  - **chek chiqishi bilan MES omborida avtomatik «omborda»** (omborchi skanerisiz), arrachi MES ga kirmagan bo'lsa ham.
- **MES da mavjud:** MX kirimi (`ombor_bolak`, `kutish`, `MX-{kirim}-{n}`), ATX yorliqlari (`ombor_bolak_yorliq` ↔ `waste_item`),
  `map.done` (ARRA skanlari), «QOLDIQ» cheki `render_waste_label_png`.
- **Plagin:** `OnLargeBoardFinished` (stanokda 57/57 «数量: 1») → `QoldiqCheklari`:
  - XML `mebelix_qoldiq="ombor"` bo'laklari KDT o'lchami bilan;
  - QR: ATX (keshdan) → MX kodi → `MXKDT:<id>`;
  - `Chek.ChizQoldiq` — MES maketi;
  - jurnal `qoldiq` (`labellar` — shu listdagi detallar);
  - `NusxaKesh.QoldiqYoz/QoldiqTanla` (`<fayl>.qoldiq.txt`);
  - «Stanokdagi cheklar» — qoldiq ham.
- **MES (PR #41, `aae9465a`):**
  - `_qoldiq`: QR → bolak, yoki buyurtma + labellar → `pattern_no` → `cutmap` (`mx_op`, `mx_index`) + o'lcham ±2 mm; bitta dona `kutish`→`ombor`, boshqa kartaga tegmaydi;
  - `oldindan_qoldiqlar` → `kdt-cheklar-oldindan.qoldiqlar`;
  - oracle 73/73 (16-band 6/6; 14-band sanaga bog'liqligi tuzatildi), ruff, format, mypy toza.
- **Stend:**
  - QatlamSinov «listtugadi»: MXKDT va ATX cheklar, QR OpenCV bilan o'qildi;
  - V7 regressiyasi to'liq (boot, UI) ✓.
  - DIQQAT: `v7stend/V7Sinov.cs` eski nusxa edi; yangi manba — `_sinov/v7_sinov/V7Sinov.cs` (endi ikkalasi bir xil).
- DLL 239616 B, MD5 0EE5B99468BE5351069C60D0947A6189.
