# MebeliX qo'shimcha V7 — o'rnatish (qisqa)

**KDT ning hech bir fayli o'zgartirilmaydi va nomi ham o'zgartirilmaydi.** Faqat `plugin\` ichiga yangi fayllar qo'shiladi.
KDT va MebeliX teng ishlaydi: KDT ning hamma funksiyasi avvalgidek, MebeliX qo'shimchalari uning yonida.
Batafsil qadamlar, tekshiruv va qaytarish: `CLAUDE.md`.

## Tarkib

| Fayl (KDT papkasiga nisbatan) | Hajm | MD5 |
|---|---|---|
| `plugin\0_MebelixBoot.dll` | 31744 | 536BB0456586E46D4F5382ACB6216B0C |
| `plugin\MebeliX\Mebelix.Yuklovchi.dll` (0.3.0) | 25088 | A0E564E9CE3D2785C63AB4346C270B4D |
| `plugin\MebeliX\Mebelix.KdtQoshimcha.dll` (0.2.9) | 241664 | 24DD9DA66F1B1F5AD98962D86D6F9828 |
| `plugin\MebeliX\mebelix_kdt.ini` | 634 | 2F8408FD6EABDB6F2ABD90363EB17524 |

Boot DLL GitHub Actions'da yig'ilgan: `jasper2233/MebeliX_Kroy`, branch `build/boot-dll`, commit `e32978f`, run 49997251447.
Stendda sinalgan: KDT ning `LoadPlugins` kodi uni yukladi → boot yuklovchini 1,2 s da ishga tushirdi → `ULANDI`
(`_sinov\v7_sinov`, rejim `v7_boot`).

## Qadamlar
1. KDT ni yoping (stanok bo'sh paytda).
2. `plugin\` dagi ESKI MebeliX fayllarini (`0_MebelixBoot.dll` V4, `Mebelix.KdtQoshimcha.dll`, `mebelix_kdt.ini`) `D:\MebeliX_KDT\zaxira\` ga ko'chiring.
   KDT ning `MysqlInterface.dll`, `SqliteInterface.dll`, `SqlServerInterface.dll` iga tegmang.
3. Paketdagi `plugin\` ni KDT papkasidagi `plugin\` ga nusxalang.
4. KDT ni oching, 15 s kuting, `Log\MebeliX\yuklovchi_<sana>.log` da `MUVAFFAQIYAT` qatorini tekshiring.

## MES (keyin, egasi ruxsat berganda; birinchi sinovda `MesYoqilgan=0`)
Arrachi MES ga KDT ichidagi «MebeliX» panelidan kiradi; MES KDT yopilguncha ishlaydi. Kirmasdan ham ishlash mumkin, lekin u ish
haqsiz va keyin kirgan arrachining hisobiga yoziladi.

Plagin ma'lumoti stanokda 31 kun saqlanadi, eskisi o'zi o'chadi; yuborilmagani o'chirilmaydi:
- `plugin\MebeliX\malumot\jurnal\ish_<sana>.jsonl` — ish jurnali: list, detal, daqiqalik arra statistikasi, holat (OYY);
- `plugin\MebeliX\ishlar\<buyurtma>\` — MES dan oldindan yuklangan ish fayllari.

«Ishlar navbati» oynasi (panel tugmasi) ishlarni prioritet tartibida, mijoz nomi bilan ko'rsatadi. «KDT ga yuklash» faylni KDT ning
«Открыть» oynasida faqat **tanlaydi** — «Открыть» ni **operatorning o'zi bosadi** (egasi 2026-12-17).

**Chek (`ChekLokal=1`, sukut 0):** har kesilgan detalga **MES cheki** (MES dagi bilan bir xil maket: logo, N, ID, loyiha, o'lcham,
nom, material, sana, QR, eskiz). MES yoqiq + MES detali — chekni MES chiqaradi (agent orqali). Qolgan hamma holatda — MES siz
(arrachi kirmagan yoki `MesYoqilgan=0`) yoki begona fayl — chekni plagin o'zi stanok printeriga chiqaradi:
- MES detali: MES ochiq paytda oldindan yuklangan **MES ning o'zi chizgan cheki** (kromka, eskiz bilan), QR — MES nusxasi;
- yuklanmagan bo'lsa yoki begona fayl: o'sha maketda, QR — MES nusxasi yoki `MXKDT:<id>`.

QR ish jurnaliga yoziladi va MES ga boradi — MES dan qayta chiqarish mumkin. Stanokda: «MebeliX» → «Stanokdagi cheklar».
Printerni tekshirish: sozlamalar → «Sinov cheki». `ChekPrinter=` bo'sh — yorliq printeri avtomatik (godex, xprinter, …);
`ChekPrinter=png:<papka>` — printer o'rniga PNG fayl (sinov).

**KDT ning o'z cheki** (hozir «Динамич.печать») QR'ida KDT ichki kodi — MES uni qabul qilmaydi. `ChekLokal=1` qilingach,
ikki chek chiqmasligi uchun **operator** KDT da: «Параметры настройки» → «Этикетка» → «Печать» → «Не печатать» → «Подтвердить».
Bu KDT ning o'z sozlamasi — uni faqat operator, egasining ruxsati bilan o'zgartiradi (biz tegmaymiz). Qaytarish: «Динамич.печать».

Server qismi: MES repo, PR #41 (`KDT PILNIY SENTR UCHUN MES ga\README.md`). Batafsil: `07_mebelix_kdt_plugin\MES_SERVER_TALABLARI.md`.

## Qaytarish
KDT yopiq holda `plugin\0_MebelixBoot.dll` va `plugin\MebeliX\` ni olib tashlang (zaxiraga ko'chiring) — KDT asl holatida.

## Qanday ishlaydi
KDT o'zi `plugin\*.dll` ni yuklaydi. `0_MebelixBoot.dll` (C++/CLI) yuklanganda fon oqimida `MebeliX\Mebelix.Yuklovchi.dll` ni ishga tushiradi.
Yuklovchi KDT xotirasidagi PanelSaw.Base TURLARINI topadi (0.3: tur nomi bo'yicha — KDT 3.0.2.2 da ular qadoqlangan asosiy assembly ichida, alohida `PanelSaw.Base` assembly yo'q). Plagin unga **o'z** DLL imizdagi `Culture=uz` havolasi va
AssemblyResolve orqali bog'lanadi (diskdagi KDT fayli ishlatilmaydi, o'zgartirilmaydi). So'ng yuklovchi KDT ning
ProcessCallbackManager iga plaginni ulaydi. KDT ning `_callback` idagi o'z obyekti saqlanadi va har hodisani avval u oladi.
Shu kompyuterdagi stend (`_sinov\v7_sinov`) KDT ning haqiqiy `LoadPlugins`/`Notify*` kodi bilan buni tasdiqladi:
KDT obyekti ham, MebeliX ham har hodisani oldi; diskdagi PanelSaw.Base umuman yuklanmadi.
