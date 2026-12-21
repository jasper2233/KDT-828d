# KDT pilniy sentr uchun MES — server qismi (taklif, 2026-12-17)

Bu papkada KDT KS828D pilniy sentridagi (arra stanogi) **MebeliX plagini** uchun MES server qismi bor.
Kod **tayyor va sinalgan**, lekin MES ning ishchi kodiga hali **qo'shilmagan**. Dasturchilar ko'rib chiqadi,
kerak joyini to'g'irlaydi va o'zlari umumiy MES ga qo'shadi (egasining topshirig'i).

| Fayl | Nima |
|---|---|
| `ozgarishlar.patch` | Hamma o'zgarish bitta patchda: yangi modul, migratsiya, mavjud 8 ta faylga kichik qo'shimchalar, oracle. **Asosiy manba shu.** |
| `yangi_fayllar/` | Yangi fayllarning o'zi (GitHub'da o'qish uchun). Patchdagi bilan bir xil. |
| `README.md` | Shu hujjat. |

Patch **`feat/kdt-shift-handover`** (PR #40, commit `8e709ac0`) ustiga yozilgan, chunki PR #35–#40 dagi
endpointlarga tayanadi (`_arra_machine`, `arra_tig.kdt_stat`, `crew_sessions`, smena topshirish va h.k.).

---

## 1. Egasining qoidalari (2026-12-17)

1. **KDT hech qachon to'silmaydi.** Stanok MES siz ham ishlaydi. KDT va MebeliX qo'shimchalarining ustuvorligi bir xil.
2. **MES arrachi plaginga kirganda yoqiladi** va KDT dasturi yopilguncha ishlab turadi.
3. Arrachi MES ga kirmasa, **bizning tizimdan stanokka ish yuklay olmaydi**. Lekin fleshka yoki Telegram'dan olingan
   faylni kesa oladi. Bu ish uchun **haq to'lanmaydi**.
4. MES siz qilingan hamma ish **MES yoqilgandan keyin MES ga boradi**. U **o'sha paytda kirgan arrachining**
   hisobiga yoziladi: korxona xabarisiz qilingan ish uchun kirgan operator javobgar.
5. Pul masalasini **moliya** va **buxgalteriya** yuritadi:
   - MES siz ish MES da belgilangan **standart (stavka)** bo'yicha hisoblanadi;
   - arrachi bu summani kassaga to'lamasa, **ish haqidan ushlab qolinadi**;
   - KPI va jarimalar ham MES da belgilanadi.
6. MES ga kirib turib **begona fayl** (MES buyurtmasi emas) kesilsa, u ham hisoblanadi va ushlanadi.
7. MES buyurtmasining MES siz kesilgan detallari MES da **«kesildi» deb belgilanadi** («ha, shunday belgilansin»).
8. **Stanokdagi ma'lumot va OYY:**
   - stanok holati va OYY (OEE) MES yoqilgunga qadar KDT kompyuterida saqlanadi;
   - kompyuterda **1 oylik** ma'lumot turadi, eskisi orqadan o'chirilib boradi;
   - qolgani MES da: kunlik, daqiqalik va soniyalik darajada.
9. **Ishlar navbati:**
   - KDT ning asosiy oynasidan alohida panelda turadi;
   - ishlar **prioritet tartibida**, **mijoz nomi** bilan ko'rsatiladi;
   - ish bosilganda uning fayli MES dan yuklanadi va **KDT da tanlanadi**;
   - KDT ning «Открыть» tugmasini **operatorning o'zi bosadi** — plagin bosmaydi («favqulodda adashish bo'lsa,
     tizimda muammolar ko'payib ketadi»).
10. **Internet uzilganda ham ish to'xtamaydi:**
    - MES ochilganda bugungi **hamma** ishlarning fayllari stanokka oldindan yuklab olinadi;
    - internet uzilsa ish davom etadi;
    - internet tiklanganda yig'ilgan hamma narsa serverga yuboriladi.
11. **MES buyurtmasining detali MES siz kesilsa — ushlanmaydi.** Stavka (`mes_*`) joyida qoladi: operator qayta-qayta
    MES ga kirmay tartibni buzsa, chora (jarima) sifatida stavka o'sha hodimga alohida qo'yilishi mumkin.
12. **Har kesilgan detalga chek chiqadi** — MES ishi ham, tizimsiz (fleshka) kesilgani ham. Har chekning ID si tizimga
    yoziladi: muammo bo'lsa detal tizimdan topilib, cheki qayta chiqariladi va mijozga yopishtirib beriladi.
13. **Ushlanma schyotini buxgalter tasdiqlaydi.** Ungacha summa xatoni qilgan hodimning «bo'ynida» turadi —
    aynan o'sha hodimning jadvalida (qarz sifatida), ish haqidan ushlanmaydi va kassaga olinmaydi.
14. «Bugungi ishlar» = shu arraning hamma ochiq ishi (shunday qolsin). Ushlanma qoralama vedomost qatori bo'lib
    tushishi, direktor kechira olishi va ikki kalitli tasdiq — maqul.
15. **Omborga qoladigan qoldiq (2026-12-18).** MX Kroy omborga deb belgilagan qoldiqni MES omborida kutadi.
    - Kerakli detallar kesib bo'lingach, list oxirida stanokda shu qoldiqqa «QOLDIQ» cheki chiqadi (MES maketida).
    - **Chek chiqishi bilan qoldiq MES omborida avtomatik «omborda»** bo'ladi, omborchi skanerini kutmaydi.
    - Arrachi MES ga kirmagan bo'lsa ham shunday: jurnal MES ga keyin yetib boradi.
    - Mijozning o'z materiali va butun list — oddiy (KDT) rangda, ular omborga yozilmaydi.

---

## 2. Umumiy oqim

```
KDT stanogi (plagin, 07_mebelix_kdt_plugin)                         MES server (shu patch)
──────────────────────────────────────────                         ─────────────────────────────────────────────
Har list / detal / daqiqalik statistika / holat
 → malumot\jurnal\ish_YYYY-MM-DD.jsonl  (xesh zanjiri, 31 kun)
Arrachi kirmagan: hech narsa yuborilmaydi
Arrachi kirdi (POST /session 200) ──── mes_kirish yozuvi ────────→  POST /bridge-agents/kdt-ish  (200 tadan partiya)
                                                                      ├─ zanjir tekshiruvi (KdtZanjir)
                                                                      ├─ stat   → arra_tig.kdt_stat (tig' hisobi)
                                                                      ├─ holat  → andon_event (OYY) + jonli holat
                                                                      ├─ mes=false list/detal → messiz_ish «kirmasdan»
                                                                      ├─ mes=true begona fayl → messiz_ish «begona»
                                                                      ├─ mes_kirish → «kirmasdan» shu arrachiga yopiladi
                                                                      └─ MES siz kesilgan MES detallari → haqsiz skan
Ishlar navbati (har 5 daq.) ───────────────────────────────────────→  GET /bridge-agents/kdt-ishlar
Fayllarni oldindan yuklash ────────────────────────────────────────→  GET /bridge-agents/kdt-ishlar/{order}/fayl/{file}
«KDT ga yuklash» → KDT «Открыть» oynasida fayl tanlanadi («Открыть» ni operator bosadi)
Har kesilgan detal → chek (plagin chizadi, stanok printeri) ─ QR ──→  kdt_ish_yozuv.chek  →  /kdt-cheklar (qayta chiqarish)

Moliya / kassa / direktor (MES veb)                                  /api/v1/messiz-ish/...  (+ /hodimlar)
Ish haqi vedomosti                                                   tannarx: «ushlanma» qatorlari
Buxgalteriya                                                         D 6710 — K «messiz» (buxgalter tasdiqlagan schyot)
```

---

## 3. API — plagin (agent tokeni, `Authorization: Bearer <token>`)

Stanok tokendan aniqlanadi (`bridge_agents._arra_machine`, ARRA posti). Hamma endpoint `bridge_agents_router`
dan **oldin** ulanadi (`api/router.py`).

### 3.1. `POST /api/v1/bridge-agents/kdt-ish` — ish jurnali

So'rov:
```json
{"yozuvlar": [{"m": "<yozuv JSON matni>", "h": "<32 hex>"}, ...]}
```
- Bitta so'rovda ko'pi bilan 500 ta yozuv. Plagin 200 tadan yuboradi, bitta chaqiruvda 20 partiyagacha.
- Yozuvlar `seq` tartibida keladi.

Javob (**doim 200**, faqat token xato bo'lsa 401):
```json
{"qabul": 7, "takror": 0, "buzuq": 0, "zanjir": "ok", "uzilishlar": 0, "oxirgi_seq": 7,
 "belgilandi": 2, "xatolar": []}
```
- `takror` — `id` si avval kelgan yozuvlar. Ular jimgina tashlanadi: plagin javob olmasa qayta yuboradi.
- `buzuq` — o'qib bo'lmaydigan qator. Butun partiyani yiqitmaydi, aks holda plagin navbati abadiy to'xtab qolardi.
- Zanjir uzilgan bo'lsa ham javob **200**: yozuv saqlanadi, `zanjir="uzilgan"`, `KdtZanjir.uzilishlar` oshadi
  va moliya buni `/messiz-ish/zanjir` da ko'radi.
- Endpoint yo'q bo'lsa (404), plagin jurnalni stanokda saqlab qoladi va 10 daqiqada qayta urinadi. Hech narsa yo'qolmaydi.

**Zanjir** (plagin `Hisob.cs`; Python'da `service.xesh`):
```
h = sha256_hex(oldingi_h + "|" + m)[:32]
json.loads(m)["oldingi"] == oldingi_h          # birinchi yozuvda ""
seq == oldingi_seq + 1
```
`m` **aynan plagin yozgan matn** bo'yicha tekshiriladi va qayta seriyalanmaydi. C# va Python xeshlari mosligi
haqiqiy plagin jurnalida tekshirilgan (`scripts/oracles/fixtures/kdt_ish/stend_jurnal.jsonl`).

**Yozuv maydonlari.** Hamma yozuvda bor:

| Maydon | Ma'nosi |
|---|---|
| `id` | uuid hex, takrorni aniqlash uchun |
| `seq` | stanokda o'suvchi raqam |
| `vaqt` | ISO, +05:00 |
| `tur` | yozuv turi (pastdagi jadval) |
| `mes` | arrachi MES ga kirganmi |
| `arrachi_id` | kirgan arrachi |
| `oldingi` | oldingi yozuvning xeshi |

| `tur` | Qo'shimcha maydonlar | Serverda |
|---|---|---|
| `list` | `fayl`, `fayl_hash`, `ish_guid`, `list_guid`, `list_no`, `material`, `qalinlik`, `uzunlik`, `eni`, `buyurtma`, `mes_fayl`, `mes_ish_id` | MES siz ish hajmi |
| `list_tugadi` | `list_guid`, `fayl` | faqat saqlanadi |
| `qoldiq` | `fayl`, `buyurtma`, `labellar` (shu listdagi detallar `label_num`), `uzunlik`, `eni`, `material`, `qalinlik`, `remnant_no`, `panel`, `list_no`, `loyiha`, `chek`, `qr_manba` (ATX / MX ombor / MXKDT) | MX bo'lagining bitta donasi `kutish` → `ombor` (`service._qoldiq`); `chek` → `kdt_ish_yozuv.chek` |
| `detal` | `fayl`, `detal_id`, `uzunlik`, `eni` (mm), `tekstura`, `label` (MES print_code, 0 = yo'q), `buyurtma`, `skan`, `material`, `qalinlik`, `chek` | MES siz ish hajmi; MES detali bo'lsa «kesildi»; `chek` → `kdt_ish_yozuv.chek` |
| `stat` | `asosiy_m`, `podrezka_m`, `ish_soniya`, `holat` (processing / alarm / ready), `kdt_hisoblagich` | `arra_tig.kdt_stat` (har daqiqa) |
| `holat` | `andon`: `{type:"state", session, seq, ts, state, prev_state, prev_duration_s}` | `andon_event` (OYY oraliqlari) |
| `mes_kirish` | `ism`, `usul` | ochiq «kirmasdan» ish shu arrachiga yoziladi |
| `mes_chiqish` | `sabab` | faqat saqlanadi |
| `plaginsiz_kesim` | `metr`, `kdt_hisoblagich` | faqat saqlanadi |

**`chek`** — stanokda chiqqan chekdagi QR matni (§4.2):
- MES nusxasining QR'i (`B-7_01_116_1`) — plagin MES ochiq paytda `kdt-parts` dan saqlab qo'ygan nusxalar
  ro'yxatidan oldi (MES o'chiq yoki internet yo'q bo'lsa ham shu QR chiqadi);
- `MXKDT:<yozuv id>` — MES ga tegishli bo'lmagan detal yoki nusxa ma'lum emas.

**`qoldiq`** (egasi, 2026-12-18) — list tugaganda (KDT `OnLargeBoardFinished`, har biri bitta jismoniy list) plagin shu
listdagi har omborga qoladigan qoldiq (`mebelix_qoldiq="ombor"`) uchun «QOLDIQ» chekini chiqaradi va shu yozuvni yuboradi.
- Server bo'lakni MX kirimidan (`ombor_bolak`, `manba='mx'`) topadi:
  - chekdagi QR bo'yicha: `ombor_bolak_yorliq.qr` (ATX) yoki `ombor_bolak.barkod` (MX-…);
  - bo'lmasa buyurtma (`kroy_loyiha`) + `labellar` → `PartInstance.pattern_no` → `order.cutmap` dagi list
    (`mx_op`, `mx_index`) + o'lcham ±2 mm (ikki yo'nalishda).
- Bitta dona `kutish` → `ombor` o'tadi. Shu kartaning donalari tugagan bo'lsa (masalan ARRA skanlaridan `map.done`) —
  «allaqachon omborda»: boshqa kartadagi xuddi shu o'lchamli bo'lakka TEGILMAYDI.
- `natija`: `qoldiq: MX-… omborga (kutishda N)` / `… allaqachon omborda` / `buyurtma topilmadi` / `… topilmadi`.
- `MXKDT:` QR'li chek MES yorlig'iga bog'lanmaydi (`ombor_bolak_yorliq.waste_id` majburiy). U `kdt_ish_yozuv.chek` da saqlanadi
  va `/kdt-cheklar` qidiruvida topiladi; omborchi bo'lakni o'lcham va buyurtma bo'yicha topadi.

**«MES detali»** degani: `label > 0` yoki `buyurtma` bo'sh emas. Bu qiymatlar fayl XML idagi `mebelix_label` va
`mebelix_order` dan olinadi. List uchun `mes_fayl` (fayl MX Kroy yoki MES dan) ishlatiladi.

### 3.2. `GET /api/v1/bridge-agents/kdt-ishlar` — ishlar navbati

- Terminalning «nima keyin» ro'yxati bilan bir xil tartib: `PRODUCTION` buyurtmalar, shu post marshruti (shu stanokka
  yoki biriktirilmagan), `PRIORITY_RANK`, keyin muddat (bo'shi oxirida), keyin `id`.
- Tugagan buyurtmalar tashlanadi. ARRA da «bajarildi» = chek chiqarilgan yoki skanlangan nusxa.
```json
{"stanok": "KDT-1", "bugun": "2026-12-17",
 "ishlar": [{"navbat": 1, "order_id": 70, "raqam": "B-7", "loyiha": "B-7", "mijoz": "Akmal Soqoq",
             "prioritet": "urgent", "muddat": "2026-12-17", "bugun_muddat": true, "bajarildi": 0, "jami": 12,
             "fayllar": [{"id": 5, "nom": "B-7 LDSP Oq.xml", "hajm": 18234, "sha256": "…", "material": "LDSP Oq"}]}]}
```
**KDT fayli** — `OrderFile.kind=STANOK`, `meta.guruh="saw"` va KDT o'qiydigan kengaytma bo'lsa:
`.kdtsaw .xml .txt .saw .ptx .job .mcut`.

### 3.3. `GET /api/v1/bridge-agents/kdt-ishlar/{order_id}/fayl/{file_id}`

- Faylning o'zi `FileResponse` bilan qaytadi; `ETag` = sha256.
- Fayl faqat shu arraning **navbatidagi** buyurtmadan bo'lsa beriladi, aks holda 404.
- Yo'l `upload_root()` dan tashqariga chiqmasligi tekshiriladi.
- Plagin sha256 ni tekshiradi va faylni `plugin\MebeliX\ishlar\<raqam>\` ga saqlaydi.

### 3.4. `GET /api/v1/bridge-agents/kdt-cheklar-oldindan?file=&order=` — MES cheklari oldindan (sanasiz)

Egasi: «MES yoqilmasdan ishlansa ham stanokdan MES tizimimiz qabul qiladigan chek chiqishi kerak — MES cheki, MX kroyda
qanday chiqsa». Shuning uchun plagin MES ochiq paytda navbatdagi har fayl uchun shu endpointdan MES ning **o'zi chizgan**
cheklarini oladi va saqlaydi (`plugin\MebeliX\malumot\nusxa\png\`). Arrachi MES ga kirmasdan MES detalini kessa —
aynan o'sha chek chiqadi: QR — o'sha nusxa, kromka / eskiz / teshik — MES dagidek. Keyingi postlar uni odatdagidek skanlaydi.

- Fayl / buyurtma tanlash — `kdt-parts` bilan bir xil (u chaqiriladi, token ham o'sha yerda tekshiriladi).
- Faqat chek chiqmagan nusxalar (`label_printed_at IS NULL`), `label_num` tartibida, bir so'rovda ko'pi bilan 300 ta.
- Har chek: `render_label_png(load_label_data(...))`, `printed_at=None` — **sanasiz**. Render `run_in_threadpool` da.
- `sana` = `labels.SANA_JOYI` (x, y mm, o'ng-yuqori langar; shrift mm): plagin kesilgan vaqtni aynan shu joyga yozadi.
- `label_printed_at` bu yerda **belgilanmaydi** — jurnal kelganda (`_belgila_bitta`, stanokdagi chek QR'i bo'yicha).

- `qoldiqlar` (2026-12-18) — shu buyurtmaning omborga kutilayotgan MX bo'laklari (`qty_pending > 0`), `service.oldindan_qoldiqlar`:
  - har chek chiqmagan ATX yorlig'i (`ombor_bolak_yorliq` + `waste_item.label_printed_at IS NULL`) — alohida qator (`qr`);
  - yorlig'i yetmagan dona — `qr` bo'sh, plagin MX shtrix-kodini (`barkod`) yozadi;
  - `labellar` — shu bo'lak kartasidagi detallar `label_num` i (plagin listni shu bilan taniydi), `list_no` — `waste_item.sheet_no`.

```json
{"order_number": "B-2", "sana": {"x": 52.0, "y": 53.2, "mm": 2.5},
 "cheklar": [{"qr": "B-2_01_114_1", "png": "<base64 PNG, 640×480, 1-bit>"}],
 "qoldiqlar": [{"barkod": "MX-IN-2026-0001-1", "qr": "ATX-B-2-1", "uzunlik": 1830.0, "eni": 1084.0,
                "material": "LDSP Oq", "loyiha": "Shkaf", "list_no": 1, "labellar": [114, 115, 116]}]}
```
Plagin «QOLDIQ» chekini MES `render_waste_label_png` maketida o'zi chizadi (logo, «QOLDIQ», QR matni, O'lcham, Material,
buyurtma · loyiha · list, sana, 28 mm QR). QR tartibi: ATX yorlig'i → MX shtrix-kodi → `MXKDT:<yozuv id>`.
Plagin bu so'rovni faqat cheklar yetishmasa yoki 12 soatdan eski bo'lsa yuboradi (har fayl 30 daqiqada ko'pi bilan bir marta).

---

## 4. API — moliya (`/api/v1/messiz-ish`, modul `moliya`)

| Endpoint | Kim | Nima |
|---|---|---|
| `GET /messiz-ish?dan=&gacha=&employee_id=` | direktor, moliyachi, kassir | MES siz ishlar ro'yxati. Ko'rsatadi: hajm, summa, to'langan, qoldiq, holat. |
| `GET /messiz-ish/hodimlar?employee_id=` | direktor, moliyachi, kassir | **Hodim bo'yicha jadval**: necha marta MES ga kirmay ishlagan (`kirmasdan`), begona fayl kunlari, MES detallari, summa, to'langan, ushlangan, kechirilgan, **qoldiq** (hodimning bo'ynida). `schyot` — buxgalter tasdiqlagan schyot yoki `null`. |
| `GET /messiz-ish/stavkalar` | direktor, moliyachi | Stavkalar tarixi (`employee_id`, `hodim` bilan). |
| `POST /messiz-ish/stavkalar` `{turi, birlik, narx, amal_boshi, employee_id?}` | direktor, moliyachi | Stavka shu sanadan amal qiladi. `employee_id` berilsa — **faqat shu hodimga** (chora). Hali qotmagan ishlar qayta baholanadi (hodimniki bo'lsa — faqat uning ishlari). |
| `POST /messiz-ish/{id}/kechir` `{izoh}` | direktor | Ish kechiriladi va ushlanmaydi. Vedomostga kirgan bo'lsa ruxsat yo'q. |
| `POST /messiz-ish/{id}/egasi` `{employee_id}` | direktor | Egasiz ishga (KDT kirilmasdan yopilgan) egasini belgilaydi. |
| `POST /messiz-ish/{id}/tolov` `{hisob: naqd/karta/bank, summa, izoh}` | direktor, moliyachi, kassir | Arrachi kassaga to'laydi. Kassa kirim orderi `maqsad="messiz"` bilan yoziladi. Buxgalter schyotni tasdiqlamagan bo'lsa **422**. |
| `GET /messiz-ish/zanjir` | direktor, moliyachi | Har stanok jurnalining holati: uzilishlar, oxirgi qabul, `jim` (2 soatdan beri kelmayapti). |

Holatlar (`holat`):

| Holat | Ma'nosi |
|---|---|
| `egasiz` | egasi yo'q |
| `ochiq` | egasi bor, hali vedomostga kirmagan |
| `vedomostda` | qoralama vedomostga kirgan |
| `ushlandi` | vedomost tasdiqlangan |
| `tolangan` | kassaga to'liq to'langan |
| `ushlanmaydi` | summa 0 — faqat MES buyurtmasi detallari (stavka yozilmagan) |
| `kechirildi` | direktor kechirgan |

### 4.1. Buxgalter tasdig'i (schyot)

Buxgalter **Buxgalteriya → Qoidalar** da `messiz` kalitiga schyot qo'yadi (`PUT /buxgalteriya/qoidalar`, mavjud
endpoint, DIRECTOR/MOLIYACHI). Masalan `messiz → 9390`.

| | Qoida yo'q | Qoida bor |
|---|---|---|
| Vedomostda ushlanma | **yo'q** — summa hodim qarzi (`/hodimlar` → `qoldiq`) | qoldiq ushlanadi |
| Kassaga to'lov | **422** | D kassa — K `messiz` |
| Buxgalteriya ushlanmasi | yo'q | D 6710 — K `messiz` |

### 4.2. Cheklar (`/api/v1/kdt-cheklar`, admin / direktor / menejer / texnolog / moliyachi)

| Endpoint | Nima |
|---|---|
| `GET /kdt-cheklar?q=&machine_id=&dan=&gacha=` | KDT da kesilgan detallar (200 tagacha, yangisi birinchi). `q` — chekdagi QR (skaner bilan), `№` raqami (`seq`), buyurtma raqami yoki fayl nomining bir qismi. `chek_turi`: `mes` / `kdt` / `yoq`. |
| `POST /kdt-cheklar/{id}/chiqar` | Chekni **o'sha stanok printeriga** qayta chiqaradi. QR MES nusxasiniki bo'lsa — rasmiy MES yorlig'i (`print_label`). Aks holda KDT cheki `kdt_ish/chek.py` da chiziladi (PNG 80×60 mm, 203 dpi) va agent navbatiga qo'yiladi (`_print_job`). Printer agenti yo'q — 422 (plagindan chiqarish tavsiya qilinadi). `log_action`. |

Stanok cheki (`kdt_ish/chek.py`, plagin `Chek.cs` `Chiz` bilan bir xil) — **MES cheki maketida**
(`render_label_png` koordinatalari): logo, `N<label>` va `nusxa/soni`, ID (QR matni), loyiha, `L x W`, detal nomi,
«Arrachi: …», holat qatori `MES SIZ · <stanok> · № <seq>` (MES chekida mahsulot nomi turgan joy), material, `TEKSTURA`,
sana (`SANA_JOYI`); o'ngda QR (40;1 mm, 16 mm) va eskiz (uzun tomon vertikal, o'lchamlar). MES buyurtmasi detali bo'lsa
(buyurtma + label) nom, loyiha, soni va tekstura MES dan olinadi. Kromka va teshiklar yo'q — ular faqat MES nusxasi
chekida (u holda rasmiy `print_label` chiqadi).

---

## 5. MES siz ish hisobi

**Ikki turi** (`messiz_ish.turi`):
- `kirmasdan` — arrachi MES ga kirmagan paytdagi **har** ish (`mes=false`).
  - Har stanokda bitta ochiq qator bo'ladi.
  - Keyingi `mes_kirish` uni o'sha arrachiga yozadi va yopadi.
- `begona` — arrachi kirgan, lekin MES ga tegishli bo'lmagan fayl kesilgan. Har stanok × arrachi × kun uchun bitta qator.

**Hajm** alohida sanaladi:
- `list_soni`, `detal_soni`, `m2` — begona;
- `mes_list_soni`, `mes_detal_soni`, `mes_m2` — MES buyurtmasidan.

Detal m² = `uzunlik × eni / 10⁶`. Fayl nomlari ham saqlanadi (50 tagacha).

**Stavka** (`messiz_stavka`): `turi × birlik × amal_boshi`, ixtiyoriy `employee_id`.
- Birliklar: `m2`, `detal`, `list`, `mes_m2`, `mes_detal`, `mes_list`.
- `summa = Σ hajm × stavka`; stavka ishning `kun`ida amal qilgani olinadi.
- **Hodimning o'z stavkasi umumiydan ustun** (`employee_id` — chora: qayta-qayta MES ga kirmay ishlagan arrachiga).
- `mes_*` stavkasi yozilmagan bo'lsa **0** (egasi: MES siz kesilgan MES detallari uchun ushlanmaydi). Stavka faqat
  chora uchun qo'yiladi.
- Boshqa birlikda stavka yo'q bo'lsa `stavkasiz=true` bo'ladi va vedomost yaratish xato beradi («stavkasi yo'q»).
- Tasdiqlangan vedomost davri ichiga stavka qo'yilmaydi (keyingi sanadan).

**Pul yo'li:**
1. **Kassaga to'lov.** `POST /{id}/tolov` kassa kirim orderini (`maqsad="messiz"`) yaratadi va `messiz_tolov`
   orqali bog'laydi.
   - To'langan summa = bog'langan orderlar + ularning stornolari. Saqlanmaydi, har safar kassa jurnalidan hisoblanadi.
   - Storno qilinsa qoldiq yana ochiladi.
2. **Ish haqidan ushlash.** `vedomost_yarat` `kdt_ish.ushlanmaga(gacha)` ni chaqiradi. **Buxgalter `messiz`
   schyotini tasdiqlamagan bo'lsa hech narsa ushlanmaydi** (§4.1). Ushlanadigan ish:
   - egasi bor, kechirilmagan, `kun <= gacha`;
   - `begona` yoki yopilgan `kirmasdan`;
   - hali bekor qilinmagan vedomostga kirmagan.

   Kassaga to'lanmagan **qoldiq** `ish_haqi_ushlanma` qatoriga yoziladi. Vedomostda `ushlanma_jami` va `sof` ko'rinadi.
3. **Tasdiq.** `vedomost_tasdiq` ushlanmalarni qayta hisoblaydi (skanlar qayta tekshiruvi bilan bir xil yo'l).
   Shu orada kassaga to'lov, kechirish, yangi ish yoki stavka o'zgarishi bo'lgan bo'lsa, tasdiq rad etiladi:
   vedomostni bekor qilib qaytadan hisoblash kerak. Tasdiqdan keyin `kdt_ish.qotir` ishlarni qotiradi: summasi endi
   o'zgarmaydi, yangi yozuvlar yangi qatorga tushadi.
4. **Buxgalteriya:**
   - ushlanma: **D 6710 — K `messiz`** (buxgalter tasdiqlagan schyot; yo'q bo'lsa yozuv ham yo'q);
   - 6710 nazorati endi `hisoblangan − ushlangan − to'langan`;
   - kassadagi `messiz` kirimi: **D kassa — K `messiz`** (qoida yo'q bo'lsa `kirim:boshqa`, lekin to'lov endpointi
     qoidasiz 422 beradi).

**MES siz kesilgan MES detallari → «kesildi» (haqsiz skan).** `belgila` shu paytda ishlaydi:
- arrachining aktiv smenasi bor bo'lsa;
- har `kdt-ish` so'rovidan keyin, bir martada 50 tagacha.

Qadamlar:
1. Buyurtma raqami va `label_num` bo'yicha detal topiladi. Yozuvda `chek` MES nusxasi QR'i bo'lsa — **aynan o'sha
   nusxa** olinadi (yorliqdagi QR keyingi postlarda skanlanadi) va uning `label_printed_at` qo'yiladi (MES uni
   qayta chiqarmaydi). Aks holda ARRA dan hali o'tmagan birinchi nusxa olinadi; chek `MXKDT:` bo'lsa natijada
   «MES chekini chiqarib yopishtiring» deyiladi.
2. `record_scan_at(client_event_id="kdt-<yozuv id>")` bilan skan qilinadi; `kdt_haqsiz_skan` ga yoziladi.
3. `skan_haqlari` bunday skanlarni **chiqarib tashlaydi**: bu ish haqiga kirmaydi, chunki u `messiz_ish` da baholangan.

Natija `kdt_ish_yozuv.natija` ga yoziladi: belgilandi / rad / topilmadi / xato. Bitta yozuvdagi xato keyingilarini
to'smaydi. Server chek chiqarmaydi — chekni stanokda plagin chiqaradi; qayta chiqarish `/kdt-cheklar` dan.

**Faollik va jonli holat:**
- Haqiqiy kesim yozuvi kelsa, brigadaning harakatsizlik soati yangilanadi (`touch_activity`), shunda smena
  tushlikdan keyin 90 daqiqada yopilib qolmaydi. Plaginning davriy `GET /crew` so'rovi ataylab faollik hisoblanmaydi.
- `holat` yozuvi andon jonli holatini yangilaydi (TTL 90 s) va `andon.state` WS yuboradi.

---

## 6. Ma'lumotlar bazasi (migratsiya `c4d9e7a3b521`, oldingi: `b7f1c3e85a20`)

| Jadval | Nima |
|---|---|
| `kdt_ish_yozuv` | Plagin jurnali yozuvlari, o'zgarmagan holda (`malumot` JSONB). Ichida `zanjir_ok`, `natija` va `chek` (chekdagi QR, indeksli) ham bor. `ux(machine_id, yozuv_id)`. |
| `kdt_zanjir` | Har stanokning oxirgi `seq` va xeshi, uzilishlar soni va sababi. |
| `messiz_ish` | MES siz ish: turi, egasi, kun, hajmlar, summa, qotirilgan va kechirilgan belgilari. |
| `messiz_stavka` | Stavkalar tarixi. `employee_id` (ixtiyoriy) — hodimga alohida stavka; ikki qisman unique indeks (umumiy / hodimniki). |
| `messiz_tolov` | Kassa orderi ↔ MES siz ish (`kassa_order_id` unique). |
| `kdt_haqsiz_skan` | MES siz kesilgan MES detali uchun qilingan skan (`scan_id` unique) — ish haqiga kirmaydi. |
| `ish_haqi_ushlanma` | Vedomost × hodim × MES siz ish ushlanmasi. Bitta vedomostda bitta MES siz ish bir marta (`ux_ish_haqi_ushlanma_messiz`). Bekor qilinmagan boshqa vedomostga qayta tushmasligini `ushlanmaga` ta'minlaydi. |

---

## 7. Mavjud fayllardagi o'zgarishlar (patchda)

| Fayl | O'zgarish |
|---|---|
| `api/router.py` | `messiz_router` (`_modul("moliya")`), `kdt_chek_router` (`_protected`) va `kdt_ish_bridge_router` (`bridge_agents_router` dan oldin) ulandi. |
| `models/__init__.py` | Yangi modellar import qilindi va `__all__` ga qo'shildi. |
| `modules/tannarx/models.py` | `IshHaqiUshlanma` qo'shildi. |
| `modules/tannarx/services.py` | Quyidagi uchta o'zgarish (jadval ostida). |
| `modules/tannarx/service.py` | `ushlanmalar(db)` — buxgalteriya uchun. |
| `modules/tannarx/routes.py` | `VedomostRead` ga `ushlanma_jami`, `sof`, `ushlanmalar` qo'shildi. |
| `modules/buxgalteriya/services.py` | Ushlanma yozuvi (D 6710 — K `messiz`, qoida bo'lsa) va kassa `messiz` kirimi (K `messiz`) qo'shildi; 6710 nazorati o'zgardi. |
| `modules/kassa/services.py` | `KIRIM_MAQSAD` ga `messiz` qo'shildi. `KirimIn` o'zgarmagan: umumiy kassa formasi uni bermaydi, faqat `/messiz-ish/{id}/tolov`. |
| `services/labels.py` | `SANA_JOYI = (52.0, 53.2, 2.5)` (sana joyi bitta joyda); `LabelData.printed_at: datetime \| None` — `None` bo'lsa sana chizilmaydi (§3.4). Boshqa chaqiruvlar o'zgarmagan (doim sana beradi), chek ko'rinishi o'sha. |

`modules/tannarx/services.py` dagi o'zgarishlar:
- `skan_haqlari` haqsiz skanlarni chiqarib tashlaydi;
- `vedomost_yarat` ushlanma qatorlarini qo'shadi;
- `vedomost_tasdiq` ushlanmani qayta tekshiradi va qotiradi.

---

## 8. Qanday qo'shish

```bash
git checkout feat/kdt-shift-handover          # yoki u merge bo'lgan dev
git apply --3way "KDT PILNIY SENTR UCHUN MES ga/ozgarishlar.patch"
cd backend
uv run ruff check --no-fix app && uv run ruff format --check app && uv run mypy app
uv run alembic upgrade head && uv run alembic check      # «No new upgrade operations detected»
# SINOV bazasida (jadvallarni TRUNCATE qiladi!):
POSTGRES_DB=mebelix_kdt_test UPLOAD_DIR=/tmp/kdt_uploads uv run python ../scripts/oracles/kdt_ish_oracle.py
```
Qo'shib bo'lingach bu papkani o'chirsa bo'ladi.

**Frontend qilinmagan** — dasturchilar qo'shadi:
1. **Moliya → «MES siz ish»:**
   - ro'yxat, holat va qoldiq;
   - kassaga to'lov;
   - kechirish va egasini belgilash (direktor).
2. **Moliya → «MES siz ish — hodimlar»:** `/messiz-ish/hodimlar` — har hodimning qarzi, necha marta kirmasdan
   ishlagani; `schyot = null` bo'lsa «Buxgalter schyotni tasdiqlamagan — summa hodim qarzi» ogohlantirishi.
3. **Moliya → «MES siz ish stavkalari»:** `turi × birlik`, sanadan amal qiladi; «faqat shu hodimga» tanlovi.
4. **Vedomost:** `ushlanmalar` ustuni, `ushlanma_jami` va `sof`.
5. **Stanoklar → «KDT jurnali»:** `/messiz-ish/zanjir`, uzilishlar va `jim`.
6. **Ishlab chiqarish → «KDT cheklari»:** qidiruv (skaner bilan QR, №, buyurtma, fayl) va «Qayta chiqarish».
7. **Buxgalteriya → Qoidalar:** `messiz` kaliti ro'yxatda ko'rinsin (izoh: «KDT: MES siz ish ushlanmasi»).

---

## 9. Tekshirilgan (2026-12-17; qoldiq — 2026-12-18)

- **Statik tekshiruv:** `ruff check --no-fix app`, `ruff format --check app` va `mypy app` (364 fayl) — xatosiz.
  OpenAPI: takror `operation_id` yo'q.
- **Patch:** 17 fayl (`git diff --cached --binary`), toza `HEAD` ga `git apply --check` o'tadi.
- **Migratsiya:** toza PostgreSQL 16 da `alembic upgrade head` noldan o'tdi, `alembic check` modellar bilan farq topmadi.
- **Oracle** `scripts/oracles/kdt_ish_oracle.py` — **73/73** o'tdi (18.12), haqiqiy Postgres'da va haqiqiy handlerlar orqali.
  - 16) omborga qoldiq:
    - oldindan ro'yxat — ATX + MX kodi, karta labellari;
    - ATX QR bilan va MXKDT (o'lcham burilgan) bilan omborga;
    - takror — «allaqachon omborda», boshqa karta tegilmadi;
    - begona fayl — «buyurtma topilmadi»;
    - omborga o'tgandan keyin oldindan ro'yxatdan chiqadi.
  - 14) dagi sinov sanaga bog'liq edi: fixture 17.12 sanali, 9) dagi vedomost kechagi davrni qotiradi, shuning uchun 18.12 da
    yiqilardi. Endi u qator bugungi kunga ko'chiriladi. Bu faqat sinov tuzatishi, servis kodi o'zgarmagan.
  Tekshirilgan narsalar:
  - plagin jurnali (C# xeshi), takror partiya, buzuq qator;
  - stat → tig' hisobi, holat → andon;
  - «kirmasdan» arrachiga yozilishi;
  - haqsiz skanlar ish haqiga kirmasligi;
  - begona fayl summasi;
  - zanjir uzilishi;
  - kassaga qisman to'lov va storno;
  - ushlanma qoldig'i, vedomost ushlanmasi, tasdiq va qotirish, buxgalteriya ushlanmasi, qayta ushlanmasligi;
  - ishlar navbati tartibi va mijoz nomi, faqat arra fayllari, faylni yuklab olish;
  - buxgalter tasdig'isiz: ushlanma yo'q, kassaga to'lov 422, hodim qarzi jadvali; tasdiqdan keyin kassa K `messiz`;
  - `mes_*` stavkasi yozilmagan = 0 (holat `ushlanmaydi`); hodimga alohida stavka faqat uning ishini qayta baholaydi;
  - chek: QR saqlanadi; MES nusxasi QR'i bo'lsa aynan o'sha nusxa «kesildi» va `label_printed_at`; QR / № / fayl
    bo'yicha qidiruv; qayta chiqarish (MES yorlig'i yoki KDT cheki PNG 640×480 → o'sha stanok navbati); printer
    agentisiz 422;
  - MES cheklari oldindan: faqat chek chiqmagan nusxalar, `sana` = `SANA_JOYI`, PNG 640×480 1-bit, sana joyi
    bo'sh (oddiy MES chekida esa sana bor), begona token — rad; stanok cheki MES maketida 640×480 1-bit.
- **Chek QR'i** OpenCV dekoderi bilan o'qib tekshirildi (MES nusxasi QR'i va `MXKDT:` — ikkalasi to'g'ri).
- **Plagin cheki** stendda: MES siz kesilgan MES detaliga oldindan olingan MES cheki (sana plagindan), keshdagi
  nusxaga MES maketi, tugaganda `MXKDT:` — 6/6 QR OpenCV bilan o'qildi; MES cheki va plagin maketi yonma-yon solishtirildi.
- **Plagin tomoni** stendda (soxta KDT + soxta MES) sinalgan:
  - kirmasdan jurnal yig'ilishi va kirgach yuborilishi;
  - navbat va fayllarni yuklash;
  - «KDT ga yuklash» → KDT «Открыть» oynasida fayl tanlanishi;
  - KDT UI 0 ms javob beradi (hech narsa to'silmaydi).

---

## 10. Dasturchilar ko'rib chiqishi kerak bo'lgan joylar

1. **2026-11-21 qarori bilan ziddiyat.** Bu qaror: «Pul avtomatik ushlanmaydi» (`tannarx/routes.py`); u
   uzrsiz to'xtashga tegishli edi. MES siz ish uchun egasi 2026-12-17 da **ushlash**ni so'radi va bu tartibni
   («qoralama vedomost qatori, direktor kechira oladi, ikki kalitli tasdiq») maqulladi. Ushlanma:
   - faqat buxgalter `messiz` schyotini tasdiqlagandan keyin;
   - faqat **qoralama vedomostda qator** bo'lib tushadi;
   - direktor uni kechira oladi;
   - tasdiq ikki kalitli.

   To'g'ridan-to'g'ri pul harakati yo'q.
2. **`messiz` qoidasi.** Avvalgi `ushlanma:messiz` (sukut 9390) o'rniga — sukutsiz `messiz`: buxgalter qo'ymaguncha
   hech narsa ushlanmaydi. Qoidalar sahifasida bu kalitni ko'rsatish kerak (frontend 7-band).
3. **KDT faylini aniqlash.** `meta.guruh="saw"` + kengaytma. MX Kroy paketidagi KDT `format_id` aniq bo'lsa,
   uni ham shartga qo'shish kerak (`routes._kdt_fayli`).
4. **«Bugungi ishlar».** MES da kunlik reja yo'q, shuning uchun shu arraning hamma ochiq ishi beriladi.
   Kunlik reja paydo bo'lsa `_navbat` o'shanga bog'lanadi.
5. **Takror kod.** `_navbat` terminalning `read_terminal_orders` so'rovini takrorlaydi. Umumiy funksiyaga chiqarish mumkin.
6. **`kdt_ish_yozuv` hajmi.** Har stanokdan kuniga taxminan 1 500–3 000 qator keladi (daqiqalik `stat` + detallar).
   Saqlash muddati yoki partitsiyalashni hal qilish kerak. Stanokda jurnal 31 kun turadi.
7. **Egasiz ish.** KDT kirilmasdan yopilib, keyin hech kim kirmagan bo'lsa ish «egasiz» qoladi. Direktor egasini
   belgilaydi yoki kechiradi. Bundan avtomatik ogohlantirish (bildirishnoma) yo'q — kerak bo'lsa qo'shiladi.
8. **Chek.** Chekni stanokda plagin chiqaradi (MES o'chiq bo'lsa ham, `ChekLokal=1`). KDT ning o'z yorliq chiqarishi
   («Динамич.печать») yoqiq bo'lsa ikki chek chiqadi — egasi qarori: MES cheki ishlagach operator KDT da «Не печатать»
   qiladi (KDT ning o'z sozlamasi, biz tegmaymiz). Oldindan olingan MES cheki eskirishi mumkin (MES da detal o'zgarsa —
   plagin 12 soatda yangilaydi). `MXKDT:` QR — MES ga
   tegishli bo'lmagan detal; uni postlarda skanlash ma'nosiz (MES nusxasi emas). Chekni qayta chiqarish rollari
   (`ChekUser`) — tekshiring.
9. **PR #35–#40.** Bu ish ularga tayanadi va ular hali merge qilinmagan. Merge tartibi o'zgarsa
   migratsiyaning `down_revision` ini yangilash kerak.
10. **Bir vaqtda ikki vedomost.** Ikki vedomost bir paytda yaratilsa, bitta MES siz ish ikkalasiga tushishi mumkin
    (DB indeksi faqat bitta vedomost ichida to'sadi). Mavjud vedomost yaratishda davr ustma-ustligi tekshiruvi
    bo'lsa yetarli, bo'lmasa qulf (masalan, `pg_advisory_xact_lock`) qo'shing.
11. **Lokal sinov bazasi.** U `pg_stat_statements` kengaytmasini talab qiladi (mavjud migratsiya). Docker'dagi Postgres'da bor.
12. **Hodimga alohida stavka.** Faqat `messiz_stavka.employee_id` bilan. Umumiy stavka keyinroq o'zgarsa ham
    hodimniki ustun qoladi (o'z sanasidan). Chorani olib tashlash uchun hodimga umumiy narxni qo'yish kerak
    (o'chirish endpointi yo'q — kerak bo'lsa qo'shiladi).
13. **`kdt_chek_chiqar`** KDT chekini `queue.pool.lpush` bilan to'g'ridan-to'g'ri qo'yadi (`tasks._enqueue` bilan
    bir xil kalit va format). Agar umumiy yordamchi kerak bo'lsa `tasks` ga ko'chirish mumkin.

---

## 11. Plagin tomoni

Plagin (C#, .NET 4.7.2, x86) KDT fayllarini **o'zgartirmaydi**: u faqat KDT ning `plugin\` papkasiga qo'shiladi.
Kodi bu repoda emas. Serverga tegishli qismlari:

| Fayl | Vazifa |
|---|---|
| `Hisob.cs` | Jurnal, zanjir, kunlik fayllar, 31 kun, yuborish |
| `Arra.cs` | Daqiqalik `stat` va `holat` yozuvlari |
| `IshNavbati.cs` | Navbat, fayllarni oldindan yuklash, «KDT ga yuklash» (faqat faylni tanlaydi, «Открыть» — operator) |
| `Chek.cs` | Har kesilgan detalga chek (MES cheki maketi yoki oldindan olingan MES cheki + sana), 80×60 mm, stanok printeri; `chek` maydoni; nusxalar va cheklar keshi |
| `Smena.cs` / `MesKlient.cs` | Kirish va `Faol` |

Server javobining shakli o'zgarsa plaginni ham yangilash kerak. Maydon **qo'shish** xavfsiz, **o'chirish yoki nomini
o'zgartirish** emas.
