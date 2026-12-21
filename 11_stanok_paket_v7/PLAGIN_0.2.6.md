# Plagin 0.2.6 — stanokdagi Claude uchun (2026-12-18, ofis «Papka mazmuni»)

> **DIQQAT: 0.2.6 O'RNATILMAYDI — o'rniga 0.2.7 (`PLAGIN_0.2.7.md`).** Bu fayldagi qoida 0.2.7 da ham bor. DLL/MD5 — `PLAGIN_0.2.7.md` dan.

**0.2.2–0.2.5 O'RNATILMAYDI — o'rniga 0.2.6.** 0.2.5 dan farqi bitta himoya qoidasi (egasi 18.12). Qolgan hammasi
`PLAGIN_0.2.5.md` → `PLAGIN_0.2.4.md` → `PLAGIN_0.2.3.md` bo'yicha. Ulardagi DLL/MD5 o'rniga quyidagi jadval.

## Egasining qoidasi (18.12) — «ombordan» nima
- «Ombordan» — omborga qo'yilgan **qoldiq bo'lak**. U MX bazasi ro'yxatidan (ombor reestri) olinadi va MX Kroy da belgilanadi
  (`mebelix_qoldiq_list="1"`).
- Butun (odatiy) list o'lchamida bo'lmaydi: odatiy listlar 2750×1830, 2800×2070, 2440×1220 va shunga o'xshash.
- Butun list, shuningdek mijozning o'z materiali (qoldig'i) — **KDT rangida**.
- Ombordan olingan qoldiq: kesishgacha jigarrang «OMBORDAN», kesish jarayonida kesish ranglari (sariq → yashil).
- Omborga qoladigan qoldiq: firuza «OMBORGA №…» — kesishgacha ham, kesilgandan keyin ham (0.2.5).

## 0.2.6 da yangi — himoya
- «Ombordan» belgisi butun list o'lchamidagi listga tushib qolsa ham, list **KDT rangida** qoladi.
- Butun list o'lchamlari:
  - sozlamadagi `StandartListlar` (sukut: `2750x1830;2800x2070;2440x1220`). Sozlamalar → «Kesish xaritasi» → «Butun list o'lchamlari»;
  - shu ish faylidagi «ombordan» belgisiz oddiy listlarning o'lchamlari (avtomatik).
- Har ikki yo'nalishda, ±1 mm.
- Jurnalda: `DIQQAT: <fayl> panelN «ombordan» … deb belgilangan, lekin LxW (sozlama | shu ishdagi oddiy list panelK) — butun list o'lchami; list KDT rangida qoladi`.
  **Bunday qator chiqsa, ofisga yubor** — bu MX Kroy belgisini tekshirish kerakligini bildiradi.

## MX Kroy tekshiruvi (ofis, 18.12)
- `saw_kdt_xml.py` belgini faqat ombordagi qoldiq listiga qo'yadi (`is_remnant` / `source_remnant_id`).
- MX Kroy da `is_remnant` faqat ombor reestridan qoldiq qo'shilganda qo'yiladi (`source_remnant_id` bilan birga).
- «omborga» / «mijozga» — MES bilan bir xil qoida (`warehouse.offcut_fate`). Nusxalari aralash bo'lsa belgi yo'q, KDT rangi.
- Ofis stendidagi «1343 Sarvar test» faylida «ombordan» belgisi butun 2750×1830 listga SINOV uchun qo'lda qo'yilgan.
  Haqiqiy MX Kroy fayli bunday qilmaydi.

## Stend
- A. «1343 Sarvar test» (butun 2750×1830 list «ombordan» deb belgilangan) → KDT rangi, `DIQQAT … (sozlama)`.
  Rasm: `chek_namunalari\12_stend_butun_list_ombordan_emas.png`.
- B. `StandartListlar=1000x500`, shu ishda belgisiz 2750×1830 list bor → KDT rangi, `DIQQAT … (shu ishdagi oddiy list panel2)`.
- C. `StandartListlar=1000x500`, ishdagi hamma list «ombordan» → jigarrang «OMBORDAN» (himoya ortiqcha ishlamaydi).
  Rasm: `chek_namunalari\13_stend_ombordan_qoldiq.png`.
- V7 regressiyasi (birlashgan, boot, MES, UI) — hammasi ✓: ULANDI, `0.2.6 yuklandi`, MES cheklari QR=B-1_01_114_2 va B-1_01_115_1,
  jurnal zanjiri 15/15, sozlamalar oynasida «Butun list o'lchamlari» maydoni.

## Faqat BITTA fayl almashadi
| Fayl | Hajm | MD5 |
|---|---|---|
| `plugin\MebeliX\Mebelix.KdtQoshimcha.dll` (0.2.6) | 230912 | 5C3A88852CE3AE1A280EF3FFBA4D4DD8 |

`0_MebelixBoot.dll`, `Mebelix.Yuklovchi.dll` (0.3, A0E564E9…) va `mebelix_kdt.ini` o'zgarmaydi.
Yangi `StandartListlar` kaliti ini da bo'lmasa sukut ishlatiladi. Jurnalda: `MebeliX qo'shimcha 0.2.6 yuklandi`.
