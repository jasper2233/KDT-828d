# MES server uchun: KDT plagini — MES siz ish, ish jurnali va smena (2026-12-17)

Egasining qoidasi (2026-12-17, so'zma-so'z mazmuni):
- Arrachi MES ni o'zi yoqadi (plaginda kiradi). Shundan keyin MES ga bog'liq hamma narsa ishlaydi va **KDT yopilguncha** ishlab turadi.
- Stanokni MES siz ham ishlatish mumkin (KDT va MebeliX teng — KDT hech qachon to'silmaydi).
- Arra kesish masofasi stanokda (KDT ichida, plagin papkasida) saqlanadi va MES yoqilishi bilan o'zi MES ga ketadi.
- MES ga kirmasa bizning tizimdan stanokka ish yuklay olmaydi; boshqa yo'l bilan (fleshka, Telegram) olingan faylni kesa oladi,
  lekin bu ish uchun **haq to'lanmaydi**.
- MES siz qilingan hamma ish MES yoqilgandan keyin MES ga boradi va **o'sha paytda kirgan arrachining hisobidan** mablag'
  ushlab qolinadi (korxona xabarisiz qilingan ish uchun kirgan operator javobgar).
- Qolgan qoidalar (tig' tasdig'i, smena topshirish, admin yopishi va h.k.) joyida qoladi.

Egasining ikkinchi javoblari (2026-12-17):
- KDT «Открыть» ni **operator bosadi** — plagin faylni faqat tanlaydi.
- MES buyurtmasining detali MES siz kesilsa — **ushlanmaydi**; stavka qoladi, qayta-qayta buzganga hodimga alohida stavka (chora).
- **Har kesilgan detalga chek** (MES ishi ham, tizimsiz ham), har chekning ID si tizimda — qayta chiqarib mijozga yopishtirish uchun.
- Ushlanma schyotini **buxgalter tasdiqlaydi**; ungacha summa xatoni qilgan hodimning jadvalida (qarz) turadi.
- «Bugungi ishlar» = shu arraning hamma ochiq ishi. Ushlanma tartibi (qoralama vedomost, kechirish, ikki kalit) — maqul.

## Plagin nima qiladi (tayyor, stendda sinalgan — `_sinov\v7_sinov`, rejimlar `v7_mes`, `v7_ui`)

| Holat | Plagin |
|---|---|
| KDT ochildi | MES **o'chiq** (`Mes.Faol=false`) — serverda ochiq smena bo'lsa ham. Kirish oynasi bir marta taklif qilinadi (modal emas). |
| Arrachi kirmagan | MES ga HECH NARSA yuborilmaydi. Har list/detal ish jurnaliga `mes=false` bilan yoziladi. Skan (ish haqi) yo'q. Arra statistikasi (`stat`, har daqiqa) va holat (`holat`, OYY) ham shu jurnalga yoziladi. |
| Kirish oynasi | MES siz ish bo'lsa, kirishdan OLDIN ko'rsatiladi: «N list, M detal (sana) — kirsangiz sizning nomingizdan yuboriladi, haq to'lanmaydi va hisobingizdan ushlab qolinadi». |
| Arrachi kirdi (`POST /session` 200) | `Faol=true` (KDT yopilguncha). Jurnalga `mes_kirish` yoziladi; navbatdagi hamma narsa ketadi: ish jurnali (list, detal, stat, holat), saw-reset, skanlar. Ishlar navbati va fayllari yuklanadi. |
| Arrachi «Smenani yopish» | `Faol=false`, jurnalga `mes_chiqish`. Keyingi ish — MES siz. |
| Skan `422 E005` (smena yo'q) | Skan **tashlanmaydi** (pullik ish) — navbatda turadi, panelda «MES smenani yopgan — qayta kiring». |
| KDT qayta ochildi | MES yana o'chiq — arrachi qayta kiradi (`POST /session` shu arrachi uchun idempotent — o'zgarish yo'q). |
| Detal kesildi, MES yoqiq + MES detali | `POST /scan` + `print_label` — MES cheki (avvalgidek). Stanokda MES o'chiq paytda ishlatilgan nusxa QR'i chetlab o'tiladi. |
| Detal kesildi, boshqa holat (`ChekLokal=1`, MES o'chiq bo'lsa ham) | Chekni plagin chiqaradi, **MES cheki maketida** (`Chek.cs`, 80×60 mm). MES detali bo'lsa — MES ning o'zi chizgan cheki (oldindan `kdt-cheklar-oldindan` dan, sanasiz; sanani plagin qo'shadi), QR — o'sha nusxa; yuklanmagan bo'lsa — maket + nusxa QR'i (keshdan). Aks holda maket + `MXKDT:<yozuv id>`. QR jurnalning `detal.chek` maydonida. |

Barcha MES so'rovlari fon oqimida; plagin oynalari modal emas (stendda: MES 3 s javob bermaganda KDT UI oqimi 0 ms da javob berdi).

## Server qismi — yozildi: MES repo, PR #41 (2026-12-17)

Server kodi yozildi va sinaldi, lekin MES ga hali **qo'shilmagan**. U `dshukriddinov/MebeliX-Mes-System` dagi
`feat/kdt-pilniy-sentr-mes` branchida, `KDT PILNIY SENTR UCHUN MES ga/` papkasida turibdi:
- `README.md` — to'liq shartnoma;
- `ozgarishlar.patch`;
- yangi fayllar.

Dasturchilar ko'rib chiqib qo'shadi. Tekshiruvlar:
- `ruff` va `mypy` xatosiz;
- `alembic check` farq topmadi;
- oracle 67/67 o'tdi; uning kirish ma'lumoti shu plaginning stend jurnali, C# va Python xeshlari mos.

| Plagin | Server |
|---|---|
| `Hisob.Yubor` → `POST /bridge-agents/kdt-ish` (200 tadan) | Zanjir tekshiriladi, javob doim 200: `{qabul, takror, buzuq, zanjir, uzilishlar, oxirgi_seq, belgilandi, xatolar}` |
| `stat` (har daqiqa) | `arra_tig.kdt_stat` — tig' hisobi, `/kdt-stats` bilan bir xil |
| `holat` (andon state) | `andon_event` (OYY) + jonli holat |
| `mes=false` list/detal | `messiz_ish` «kirmasdan» → keyingi `mes_kirish` dagi arrachiga |
| `mes=true`, begona fayl | `messiz_ish` «begona» (stanok × arrachi × kun) |
| MES siz kesilgan MES detali (`label>0`) | Haqsiz skan («kesildi»), ish haqiga kirmaydi. `chek` MES nusxasi QR'i bo'lsa — aynan o'sha nusxa, `label_printed_at` qo'yiladi |
| `IshNavbati` → `GET /bridge-agents/kdt-cheklar-oldindan?file=&order=` | Chek chiqmagan nusxalarning MES cheklari (PNG, sanasiz) + `sana` joyi; plagin `malumot\nusxa\png\` ga saqlaydi |
| `detal.chek` (stanok cheki QR'i) | `kdt_ish_yozuv.chek`; `GET /kdt-cheklar` (QR / № / buyurtma / fayl) va `POST /kdt-cheklar/{id}/chiqar` — o'sha stanok printeriga qayta chiqarish |
| `IshNavbati` → `GET /bridge-agents/kdt-ishlar` | Prioritet tartibi, mijoz nomi, KDT fayllari (`guruh=saw` + kengaytma) |
| Fayl yuklash → `GET /bridge-agents/kdt-ishlar/{order}/fayl/{file}` | Faqat shu arra navbatidagi buyurtma; `ETag`=sha256 |
| Haqiqiy kesim yozuvi | Brigadaning harakatsizlik soati yangilanadi: smena 90 daqiqada yopilib qolmaydi |

Moliyaning ishi — `/messiz-ish`:
- stavkalar `turi × birlik` bo'yicha; `mes_*` yozilmagan bo'lsa 0 (ushlanmaydi); hodimga alohida stavka (chora);
- `GET /messiz-ish/hodimlar` — hodim bo'yicha qarz jadvali, necha marta MES ga kirmay ishlagani;
- kassaga to'lov, kechirish (direktor), egasiz ishga egasini belgilash;
- buxgalter «messiz» schyotini tasdiqlamaguncha ushlanma ham, kassaga to'lov ham yo'q (summa hodim qarzi);
  tasdiqlagach vedomostda ushlanma (ikki kalitli tasdiq), buxgalteriyada D 6710 — K «messiz».

Plagin bu shartnomaga moslab yozilgan. Server javobiga maydon **qo'shish** xavfsiz, **o'chirish yoki nomini
o'zgartirish** emas.

Hozirgi holat: plaginning MES qismi PR #35–#41 ga tayanadi, ular hali **merge qilinmagan**. Stanokda
MES ni yoqishdan (`MesYoqilgan=1`) oldin ular merge va deploy qilinishi kerak.
